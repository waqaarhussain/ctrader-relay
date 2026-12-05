#!/usr/bin/env python3
"""Private TLS WebSocket relay for Waqaar Cloud Relay v1.024.
No order execution occurs here. Only one authenticated cBot connection is allowed.
"""
import asyncio
import contextlib
import hashlib
import hmac
import json
import logging
import os
import re
import signal
import sqlite3
import ssl
import time
import urllib.error
import urllib.parse
import urllib.request
from pathlib import Path
from websockets.asyncio.server import serve

LOG = logging.getLogger('waqaar-relay')
MAX_MESSAGE = 4 * 1024 * 1024
ENDPOINTS = {'/api/heartbeat', '/api/positions', '/api/signal', '/api/trade'}
TRANSIENT = {'/api/heartbeat', '/api/positions'}

class NoRedirect(urllib.request.HTTPRedirectHandler):
    def redirect_request(self, req, fp, code, msg, headers, newurl):
        return None

class Relay:
    def __init__(self, config, database, requester=None):
        self.config = config
        self.requester = requester or self.http
        self.owner = None
        self.db = sqlite3.connect(database)
        self.db.execute('PRAGMA journal_mode=WAL')
        self.db.execute('PRAGMA synchronous=FULL')
        self.db.executescript('''
        CREATE TABLE IF NOT EXISTS state(scope TEXT PRIMARY KEY, data TEXT NOT NULL);
        CREATE TABLE IF NOT EXISTS claims(scope TEXT NOT NULL, update_id INTEGER NOT NULL,
          claimed_at REAL NOT NULL, PRIMARY KEY(scope,update_id));
        CREATE TABLE IF NOT EXISTS outbox(id TEXT PRIMARY KEY,scope TEXT NOT NULL,
          kind TEXT NOT NULL, endpoint TEXT NOT NULL,payload TEXT NOT NULL,
          created REAL NOT NULL,next_try REAL NOT NULL DEFAULT 0,attempts INTEGER NOT NULL DEFAULT 0,
          done INTEGER NOT NULL DEFAULT 0,last_status INTEGER NOT NULL DEFAULT 0);
        ''')
        self.db.commit()

    @staticmethod
    def http(url, body=None, headers=None):
        # URLs are constructed only by Relay, never accepted from a peer.
        data = body.encode('utf-8') if body is not None else None
        req = urllib.request.Request(url, data=data, headers=headers or {}, method='POST' if data is not None else 'GET')
        if data is not None:
            req.add_header('Content-Type', 'application/json; charset=utf-8')
        try:
            with urllib.request.build_opener(NoRedirect).open(req, timeout=8) as response:
                return response.status, response.read(MAX_MESSAGE).decode('utf-8', errors='replace')
        except urllib.error.HTTPError as error:
            return error.code, error.read(65536).decode('utf-8', errors='replace')
        except (OSError, urllib.error.URLError, TimeoutError):
            return 0, ''

    def telegram_url(self, method, query=''):
        if method not in {'getUpdates', 'getMe', 'sendMessage'}:
            raise ValueError('Unsupported Telegram method')
        return 'https://api.telegram.org/bot' + self.config['telegram_token'] + '/' + method + query

    def enqueue(self, scope, kind, endpoint, payload, stable=None):
        encoded = json.dumps(payload, separators=(',', ':'), ensure_ascii=False, sort_keys=True)
        if len(encoded.encode()) > 1024 * 1024:
            raise ValueError('Payload too large')
        seed = stable if stable is not None else encoded
        item_id = hashlib.sha256((scope + '\n' + kind + '\n' + endpoint + '\n' + seed).encode()).hexdigest()
        now = time.time()
        with self.db:
            if endpoint in TRANSIENT:
                self.db.execute('DELETE FROM outbox WHERE scope=? AND endpoint=? AND done=0', (scope, endpoint))
            if self.db.execute('SELECT COUNT(*) FROM outbox WHERE done=0').fetchone()[0] >= 50000:
                raise ValueError('Outbox is full; delivery must recover before accepting more events')
            self.db.execute('INSERT INTO outbox(id,scope,kind,endpoint,payload,created) VALUES(?,?,?,?,?,?) ON CONFLICT(id) DO UPDATE SET payload=excluded.payload WHERE outbox.done=0',
                            (item_id, scope, kind, endpoint, encoded, now))
        return item_id

    async def rpc(self, scope, op, p):
        if op == 'ping':
            return {'ok': True, 'pending': self.db.execute('SELECT COUNT(*) FROM outbox WHERE done=0').fetchone()[0]}
        if op == 'state_get':
            row = self.db.execute('SELECT data FROM state WHERE scope=?', (scope,)).fetchone()
            return {'ok': True, 'state': row[0] if row else ''}
        if op == 'state_put':
            state = p.get('state')
            if not isinstance(state, str) or len(state.encode()) > 3 * 1024 * 1024:
                raise ValueError('Invalid state size')
            parsed = json.loads(state)
            if not isinstance(parsed, dict) or parsed.get('Version') != 1:
                raise ValueError('Invalid state format')
            with self.db:
                self.db.execute('INSERT INTO state VALUES(?,?) ON CONFLICT(scope) DO UPDATE SET data=excluded.data', (scope, state))
            return {'ok': True}
        if op == 'claim':
            update_id = p.get('update_id')
            if type(update_id) is not int or not 0 < update_id < 2**63:
                raise ValueError('Invalid update ID')
            with self.db:
                cursor = self.db.execute('INSERT OR IGNORE INTO claims VALUES(?,?,?)', (scope, update_id, time.time()))
            return {'ok': True, 'claimed': cursor.rowcount == 1}
        if op == 'updates':
            offset = p.get('offset', 0)
            if type(offset) is not int or not -1 <= offset < 2**63:
                raise ValueError('Invalid Telegram offset')
            query = '?' + urllib.parse.urlencode({'timeout': 0, 'limit': 100, 'offset': offset,
                        'allowed_updates': '["message","channel_post"]'})
            status, body = await asyncio.to_thread(self.requester, self.telegram_url('getUpdates', query))
            if status != 200:
                LOG.warning('Telegram getUpdates failed, HTTP %s. 409: another reader/webhook; 401/404: token.', status)
            return {'ok': status == 200, 'status': status, 'body': body}
        if op == 'dashboard':
            endpoint, body, token = p.get('endpoint'), p.get('body'), self.config.get('dashboard_token') or p.get('access_token')
            if endpoint not in ENDPOINTS or not isinstance(body, str) or not isinstance(token, str) or not token or '\n' in token or '\r' in token:
                raise ValueError('Invalid dashboard request')
            if not isinstance(json.loads(body), dict):
                raise ValueError('Dashboard payload must be an object')
            legacy = p.get('legacy_secret', '')
            if not isinstance(legacy, str):
                raise ValueError('Invalid legacy secret')
            # Idempotency is derived on the server. Credentials are not part of event identity.
            stable = str(time.time_ns()) if endpoint in TRANSIENT else body
            item_id = self.enqueue(scope, 'dashboard', endpoint, {'body': body, 'token': token, 'legacy': legacy}, stable)
            return {'ok': True, 'queued': item_id}
        if op == 'notify':
            chat_id, text = p.get('chat_id'), p.get('text')
            if not isinstance(chat_id, str) or not re.fullmatch(r'-?\d+', chat_id) or not isinstance(text, str) or len(text) > 4096:
                raise ValueError('Invalid failure notification')
            item_id = self.enqueue(scope, 'telegram', 'sendMessage', {'chat_id': chat_id, 'text': text}, stable=str(time.time_ns()))
            return {'ok': True, 'queued': item_id}
        if op == 'probe':
            status, body = await asyncio.to_thread(self.requester, self.telegram_url('getMe'))
            try:
                valid = status == 200 and json.loads(body).get('ok') is True
            except (ValueError, AttributeError):
                valid = False
            if not valid:
                return {'ok': False, 'error': 'Telegram getMe failed (HTTP %s). Check the relay bot token.' % status}
            token = self.config.get('dashboard_token') or p.get('access_token', '')
            if not isinstance(token, str) or '\n' in token or '\r' in token:
                raise ValueError('Invalid dashboard token')
            status, _ = await asyncio.to_thread(self.requester, self.config['dashboard_base'].rstrip('/') + '/', None,
                    {'OAI-Sites-Authorization': 'Bearer ' + token})
            return {'ok': 200 <= status < 300, 'error': '' if 200 <= status < 300 else 'Dashboard reachability/authentication failed (HTTP %s).' % status}
        raise ValueError('Unsupported operation')

    async def handle(self, ws):
        scope = None
        try:
            raw = await asyncio.wait_for(ws.recv(), timeout=10)
            hello = json.loads(raw)
            p = hello.get('payload', {})
            scope = p.get('scope', '')
            supplied_key = p.get('key', '')
            valid = (hello.get('op') == 'hello' and isinstance(supplied_key, str) and
                     hmac.compare_digest(supplied_key.encode(), self.config['relay_key'].encode()) and
                     isinstance(scope, str) and re.fullmatch(r'[A-Za-z0-9_.-]{1,160}', scope))
            if not valid or self.owner is not None:
                await ws.send(json.dumps({'id': hello.get('id'), 'ok': False, 'error': 'Authentication failed or relay already in use'}))
                await ws.close(1008, 'Not available')
                return
            self.owner = ws
            await ws.send(json.dumps({'id': hello.get('id'), 'ok': True, 'protocol': 1, 'dashboard_base': self.config['dashboard_base']}))
            LOG.info('Authenticated cBot connected; exclusive reader lease acquired.')
            async for raw in ws:
                request = None
                try:
                    request = json.loads(raw)
                    if not isinstance(request, dict) or not isinstance(request.get('id'), str) or len(request['id']) > 80:
                        raise ValueError('Invalid request')
                    payload = request.get('payload', {})
                    if not isinstance(payload, dict):
                        raise ValueError('Invalid payload')
                    result = await self.rpc(scope, request.get('op'), payload)
                    await ws.send(json.dumps({'id': request['id'], **result}, ensure_ascii=False))
                except (ValueError, TypeError, sqlite3.Error):
                    # Never log packet bodies: they can contain bearer credentials.
                    await ws.send(json.dumps({'id': request.get('id') if isinstance(request, dict) else None,
                                              'ok': False, 'error': 'Invalid request or persistent storage unavailable'}))
        except Exception as error:
            LOG.info('Connection ended (%s).', type(error).__name__)
        finally:
            if self.owner is ws:
                self.owner = None
                LOG.info('Reader lease released. No Telegram polling while no cBot is connected.')

    async def deliver_one(self):
        row = self.db.execute('SELECT id,kind,endpoint,payload,attempts FROM outbox WHERE done=0 AND next_try<=? ORDER BY created LIMIT 1', (time.time(),)).fetchone()
        if row is None:
            return False
        item_id, kind, endpoint, encoded, attempts = row
        payload = json.loads(encoded)
        if kind == 'dashboard':
            url = self.config['dashboard_base'].rstrip('/') + endpoint
            if payload['legacy']:
                url += '?' + urllib.parse.urlencode({'secret': payload['legacy']})
            headers = {'OAI-Sites-Authorization': 'Bearer ' + payload['token']}
            status, body = await asyncio.to_thread(self.requester, url, payload['body'], headers)
        else:
            status, body = await asyncio.to_thread(self.requester, self.telegram_url('sendMessage'), json.dumps(payload))
        success = 200 <= status < 300
        if kind == 'telegram':
            try:
                success = success and json.loads(body).get('ok') is True
            except (ValueError, AttributeError):
                success = False
        with self.db:
            self.db.execute('UPDATE outbox SET done=?,attempts=attempts+1,last_status=?,next_try=? WHERE id=?',
                (int(success), status, time.time() + min(300, 2 ** min(attempts + 1, 8)), item_id))
        if not success:
            LOG.warning('Outbox delivery %s %s failed, HTTP %s; saved for retry.', kind, endpoint, status)
        return True

    async def worker(self):
        while True:
            try:
                if not await self.deliver_one():
                    await asyncio.sleep(1)
                # Keep dedupe receipts for 90 days. Pending items are never pruned.
                with self.db:
                    self.db.execute('DELETE FROM outbox WHERE done=1 AND created<?', (time.time() - 90 * 86400,))
            except asyncio.CancelledError:
                raise
            except Exception as error:
                LOG.error('Outbox worker error: %s. Retrying.', type(error).__name__)
                await asyncio.sleep(5)

def load_config(path):
    config = json.loads(Path(path).read_text())
    if not re.fullmatch(r'\d+:[A-Za-z0-9_-]+', config.get('telegram_token', '')):
        raise ValueError('Invalid Telegram token in relay config')
    if not isinstance(config.get('dashboard_token'), str) or not config['dashboard_token'] or any(c.isspace() for c in config['dashboard_token']):
        raise ValueError('Dashboard token missing or invalid in relay config')
    if len(config.get('relay_key', '')) < 32:
        raise ValueError('Relay key must be at least 32 characters')
    base = urllib.parse.urlsplit(config['dashboard_base'])
    if base.scheme != 'https' or not base.hostname or base.username or base.password or base.query or base.fragment or base.path not in ('', '/') or base.port not in (None, 443):
        raise ValueError('Invalid dashboard origin')
    return config

async def main():
    config = load_config(os.environ.get('WAQAAR_RELAY_CONFIG', '/etc/waqaar-cloud-relay/config.json'))
    relay = Relay(config, config['database'])
    tls = ssl.SSLContext(ssl.PROTOCOL_TLS_SERVER)
    tls.minimum_version = ssl.TLSVersion.TLSv1_2
    def reload_tls():
        try:
            tls.load_cert_chain(config['cert_file'], config['key_file'])
            LOG.info('TLS certificate loaded.')
        except Exception as error:
            LOG.error('Certificate reload failed: %s', type(error).__name__)
    tls.load_cert_chain(config['cert_file'], config['key_file'])
    loop = asyncio.get_running_loop()
    loop.add_signal_handler(signal.SIGHUP, reload_tls)
    task = asyncio.create_task(relay.worker())
    try:
        async with serve(relay.handle, '0.0.0.0', 25345, ssl=tls, max_size=MAX_MESSAGE,
                         max_queue=8, ping_interval=20, ping_timeout=20, close_timeout=5, compression=None):
            LOG.info('TLS relay listening on port 25345. No polling until an authenticated cBot requests it.')
            await asyncio.Future()
    finally:
        task.cancel()
        with contextlib.suppress(asyncio.CancelledError):
            await task
        relay.db.close()

if __name__ == '__main__':
    logging.basicConfig(level=logging.INFO, format='%(asctime)s %(levelname)s %(message)s')
    # websockets logs only connection metadata, not application packets.
    asyncio.run(main())
