import asyncio
import importlib.util
import json
import pathlib
import sqlite3
import ssl
import subprocess
import tempfile
import unittest
from websockets.asyncio.client import connect
from websockets.asyncio.server import serve

ROOT = pathlib.Path(__file__).resolve().parents[1]
spec = importlib.util.spec_from_file_location('relay_under_test', ROOT / 'relay' / 'relay.py')
module = importlib.util.module_from_spec(spec)
spec.loader.exec_module(module)

class RelayTests(unittest.IsolatedAsyncioTestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.path = str(pathlib.Path(self.tmp.name) / 'state.db')
        self.calls = []
        self.status = 200
        self.config = {'telegram_token': '123:TEST_TOKEN', 'relay_key': 'k' * 48,
                       'dashboard_base': 'https://dashboard.example'}
        def request(url, body=None, headers=None):
            self.calls.append((url, body, headers))
            return self.status, json.dumps({'ok': self.status == 200, 'result': []})
        self.request = request
        self.relay = module.Relay(self.config, self.path, request)
    def tearDown(self):
        self.relay.db.close()
        self.tmp.cleanup()
    async def test_state_survives_process_restart(self):
        data = json.dumps({'Version': 1, 'Offset': 42, 'Tracks': [{'Id': 'trade-1'}]})
        self.assertTrue((await self.relay.rpc('account1', 'state_put', {'state': data}))['ok'])
        self.relay.db.close()
        self.relay = module.Relay(self.config, self.path, self.request)
        self.assertEqual((await self.relay.rpc('account1', 'state_get', {}))['state'], data)
        self.assertEqual((await self.relay.rpc('account2', 'state_get', {}))['state'], '')
    async def test_claim_is_durable_and_scope_isolated(self):
        self.assertTrue((await self.relay.rpc('a', 'claim', {'update_id': 15}))['claimed'])
        self.relay.db.close()
        self.relay = module.Relay(self.config, self.path, self.request)
        self.assertFalse((await self.relay.rpc('a', 'claim', {'update_id': 15}))['claimed'])
        self.assertTrue((await self.relay.rpc('b', 'claim', {'update_id': 15}))['claimed'])
    async def test_bad_claim_offsets_and_state_are_rejected(self):
        for op, p in [('claim', {'update_id': -1}), ('claim', {'update_id': True}),
                      ('updates', {'offset': -2}), ('updates', {'offset': 'x'}),
                      ('state_put', {'state': '{"Version":2}'}), ('state_put', {'state': 'bad'})]:
            with self.subTest(op=op,p=p), self.assertRaises((ValueError, TypeError)):
                await self.relay.rpc('a', op, p)
    async def test_poll_is_explicit_and_no_dashboard_token_sent_to_telegram(self):
        self.assertEqual(self.calls, [])
        result = await self.relay.rpc('a', 'updates', {'offset': 300})
        self.assertTrue(result['ok'])
        url, body, headers = self.calls[-1]
        self.assertIn('getUpdates?', url)
        self.assertIn('offset=300', url)
        self.assertIn('allowed_updates=', url)
        self.assertIsNone(body)
        self.assertIsNone(headers)
    async def test_telegram_errors_are_not_success(self):
        self.status = 409
        result = await self.relay.rpc('a', 'updates', {'offset': 0})
        self.assertFalse(result['ok'])
        self.assertEqual(result['status'], 409)
    async def test_probe_does_not_consume_updates_or_send_orders(self):
        result = await self.relay.rpc('a', 'probe', {'access_token': 'test-dashboard-token'})
        self.assertTrue(result['ok'])
        self.assertEqual(len(self.calls), 2)
        self.assertIn('/getMe', self.calls[0][0])
        self.assertEqual(self.calls[1][0], 'https://dashboard.example/')
        self.assertTrue(all(body is None for _, body, _ in self.calls))
        self.assertTrue(all('getUpdates' not in u for u, _, _ in self.calls))
    def dashboard(self, endpoint='/api/trade', body='{"profit":12}'):
        return {'endpoint': endpoint, 'body': body, 'access_token': 'test-token', 'legacy_secret': ''}
    async def test_dashboard_ack_is_durable_before_network(self):
        p = self.dashboard()
        first = await self.relay.rpc('a', 'dashboard', p)
        second = await self.relay.rpc('a', 'dashboard', {**p, 'dedupe': 'different-untrusted-value'})
        self.assertEqual(first['queued'], second['queued'])
        self.assertEqual(self.calls, [])
        self.assertEqual(self.relay.db.execute('SELECT COUNT(*) FROM outbox').fetchone()[0], 1)
        self.relay.db.close()
        self.relay = module.Relay(self.config, self.path, self.request)
        await self.relay.deliver_one()
        self.assertEqual(self.calls[-1][2], {'OAI-Sites-Authorization': 'Bearer test-token'})
        self.assertEqual(self.relay.db.execute('SELECT done FROM outbox').fetchone()[0], 1)
    async def test_outbox_failure_is_retried_and_survives_restart(self):
        await self.relay.rpc('a', 'dashboard', self.dashboard())
        self.status = 503
        await self.relay.deliver_one()
        row = self.relay.db.execute('SELECT done,attempts,last_status FROM outbox').fetchone()
        self.assertEqual(row, (0, 1, 503))
        self.relay.db.close()
        self.relay = module.Relay(self.config, self.path, self.request)
        self.relay.db.execute('UPDATE outbox SET next_try=0')
        self.relay.db.commit()
        self.status = 200
        await self.relay.deliver_one()
        self.assertEqual(self.relay.db.execute('SELECT done,attempts FROM outbox').fetchone(), (1, 2))
    async def test_recent_heartbeat_replaces_stale_pending_heartbeat(self):
        await self.relay.rpc('a', 'dashboard', self.dashboard('/api/heartbeat', '{"balance":1}'))
        await self.relay.rpc('a', 'dashboard', self.dashboard('/api/heartbeat', '{"balance":2}'))
        rows = self.relay.db.execute('SELECT payload FROM outbox WHERE done=0').fetchall()
        self.assertEqual(len(rows), 1)
        self.assertEqual(json.loads(rows[0][0])['body'], '{"balance":2}')
    async def test_redirects_fail_closed(self):
        self.status = 302
        await self.relay.rpc('a', 'dashboard', self.dashboard())
        await self.relay.deliver_one()
        self.assertEqual(self.relay.db.execute('SELECT done FROM outbox').fetchone()[0], 0)
    async def test_no_arbitrary_proxy_or_header_injection(self):
        for p in [self.dashboard('http://127.0.0.1/'), self.dashboard('/api/unknown'),
                  {**self.dashboard(), 'access_token': 'bad\r\nHeader: injected'},
                  {**self.dashboard(), 'body': '[]'}]:
            with self.subTest(p=p), self.assertRaises(ValueError):
                await self.relay.rpc('a', 'dashboard', p)
        with self.assertRaises(ValueError):
            await self.relay.rpc('a', 'http', {'url': 'http://169.254.169.254/'})
        self.assertEqual(self.calls, [])
    async def test_notification_is_queued_without_token_headers(self):
        await self.relay.rpc('a', 'notify', {'chat_id': '-100123', 'text': 'Trade failed'})
        self.assertEqual(self.calls, [])
        await self.relay.deliver_one()
        await self.relay.rpc('a', 'notify', {'chat_id': '-100123', 'text': 'Trade failed'})
        self.assertEqual(self.relay.db.execute("SELECT COUNT(*) FROM outbox WHERE kind='telegram'").fetchone()[0], 2)
        self.assertIn('/sendMessage', self.calls[-1][0])
        self.assertIsNone(self.calls[-1][2])
    async def test_private_relay_dashboard_token_overrides_blank_or_stale_client_value(self):
        self.config['dashboard_token'] = 'server-private-fixture-token'
        for incoming in ['', 'stale-client-token']:
            p = self.dashboard(body=json.dumps({'case': incoming}))
            p['access_token'] = incoming
            self.assertTrue((await self.relay.rpc('a', 'dashboard', p))['ok'])
            await self.relay.deliver_one()
            self.assertEqual(self.calls[-1][2]['OAI-Sites-Authorization'], 'Bearer server-private-fixture-token')
        self.assertTrue((await self.relay.rpc('a', 'probe', {'access_token': ''}))['ok'])
        self.assertEqual(self.calls[-1][2]['OAI-Sites-Authorization'], 'Bearer server-private-fixture-token')
    async def test_pending_event_credentials_can_be_corrected(self):
        p = self.dashboard()
        await self.relay.rpc('a', 'dashboard', p)
        await self.relay.rpc('a', 'dashboard', {**p, 'access_token': 'replacement-token'})
        self.assertEqual(self.relay.db.execute('SELECT COUNT(*) FROM outbox').fetchone()[0], 1)
        await self.relay.deliver_one()
        self.assertIn('replacement-token', self.calls[-1][2]['OAI-Sites-Authorization'])
    async def test_authenticated_tls_protocol_and_exclusive_lease(self):
        cert = pathlib.Path(self.tmp.name) / 'cert.pem'
        key = pathlib.Path(self.tmp.name) / 'key.pem'
        subprocess.run(['openssl', 'req', '-x509', '-newkey', 'rsa:2048', '-nodes', '-days', '1',
                        '-subj', '/CN=localhost', '-addext', 'subjectAltName=DNS:localhost',
                        '-keyout', str(key), '-out', str(cert)], check=True, capture_output=True)
        server_ctx = ssl.SSLContext(ssl.PROTOCOL_TLS_SERVER)
        server_ctx.load_cert_chain(cert, key)
        client_ctx = ssl.create_default_context(cafile=str(cert))
        async with serve(self.relay.handle, '127.0.0.1', 0, ssl=server_ctx) as server:
            port = server.sockets[0].getsockname()[1]
            url = 'wss://localhost:' + str(port)
            def hello(secret):
                return json.dumps({'id': 'hello', 'op': 'hello', 'payload': {'key': secret, 'scope': 'WaqaarTV.1.2'}})
            async with connect(url, ssl=client_ctx) as invalid:
                await invalid.send(hello('wrong'))
                self.assertFalse(json.loads(await invalid.recv())['ok'])
            async with connect(url, ssl=client_ctx) as good:
                await good.send(hello(self.config['relay_key']))
                self.assertTrue(json.loads(await good.recv())['ok'])
                async with connect(url, ssl=client_ctx) as duplicate:
                    await duplicate.send(hello(self.config['relay_key']))
                    self.assertFalse(json.loads(await duplicate.recv())['ok'])
                # Malformed input must return an error without dropping the authenticated session.
                await good.send('bad json')
                self.assertFalse(json.loads(await good.recv())['ok'])
                await good.send(json.dumps({'id': 'ping', 'op': 'ping', 'payload': {}}))
                self.assertTrue(json.loads(await good.recv())['ok'])
            for _ in range(20):
                if self.relay.owner is None: break
                await asyncio.sleep(.01)
            async with connect(url, ssl=client_ctx) as reconnect:
                await reconnect.send(hello(self.config['relay_key']))
                self.assertTrue(json.loads(await reconnect.recv())['ok'])

if __name__ == '__main__':
    unittest.main(verbosity=2)
