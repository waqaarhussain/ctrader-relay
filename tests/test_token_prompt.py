import importlib.util
import os
from pathlib import Path
import pty
import select
import termios
import threading
import unittest

spec = importlib.util.spec_from_file_location('relay_configure', Path(__file__).resolve().parents[1] / 'relay/configure.py')
config = importlib.util.module_from_spec(spec)
spec.loader.exec_module(config)

class PromptTests(unittest.TestCase):
    def drain(self, fd, timeout=.1):
        data = b''
        while select.select([fd], [], [], timeout)[0]:
            data += os.read(fd, 65536)
            timeout = .03
        return data

    def start_prompt(self):
        master, slave = pty.openpty()
        original = termios.tcgetattr(slave)
        result = {}
        done = threading.Event()
        def run():
            try:
                result['value'] = config.read_reader_token(terminal_fd=slave)
            except BaseException as error:
                result['error'] = error
            finally:
                done.set()
        worker = threading.Thread(target=run, daemon=True)
        worker.start()
        output = self.drain(master)
        self.assertIn(b'Telegram reader token:', output)
        self.addCleanup(os.close, master)
        self.addCleanup(os.close, slave)
        return master, slave, original, result, done, worker, output

    def test_live_paste_preview_is_visible_before_enter_without_full_token(self):
        master, slave, original, result, done, worker, output = self.start_prompt()
        token = b'123456789:ABCDEFGHIJKLMNOPQRSTUVWXYZ_fixture'
        os.write(master, token)
        output += self.drain(master)
        self.assertFalse(done.is_set(), 'Pasting alone must not submit')
        self.assertIn(config.masked_token_preview(token.decode()).encode(), output)
        self.assertNotIn(token, output)
        self.assertNotIn(b'ABCDEFGHIJKLMNOPQRSTUVWXYZ', output)
        os.write(master, b'\r')
        self.assertTrue(done.wait(2))
        worker.join()
        self.assertEqual(result['value'], token.decode())
        self.assertEqual(termios.tcgetattr(slave), original)

    def test_short_values_are_fully_masked(self):
        self.assertEqual(config.masked_token_preview('1234'), '**** (4 chars)')
        self.assertEqual(config.masked_token_preview('12345678'), '******** (8 chars)')
        self.assertEqual(config.masked_token_preview('123456789'), '1234************6789 (9 chars)')

    def test_bracketed_paste_newline_does_not_submit_and_backspace_edits(self):
        master, slave, original, result, done, worker, _ = self.start_prompt()
        token = b'123456789:FAKE_TEST_VALUE'
        os.write(master, b'\x1b[200~' + token + b'\n\x1b[201~')
        output = self.drain(master)
        self.assertFalse(done.is_set())
        self.assertNotIn(token, output)
        os.write(master, b'\x7fZ\r')
        self.assertTrue(done.wait(2))
        worker.join()
        self.assertEqual(result['value'], token[:-1].decode() + 'Z')
        self.assertEqual(termios.tcgetattr(slave), original)

    def test_clear_and_arrow_keys_do_not_pollute_token(self):
        master, slave, original, result, done, worker, _ = self.start_prompt()
        os.write(master, b'old-value\x15\x1b[D12345:replacement\r')
        self.assertTrue(done.wait(2))
        worker.join()
        self.assertEqual(result['value'], '12345:replacement')
        self.assertEqual(termios.tcgetattr(slave), original)

    def test_cancel_restores_terminal(self):
        master, slave, original, result, done, worker, _ = self.start_prompt()
        os.write(master, b'fixture\x04')
        self.assertTrue(done.wait(2))
        worker.join()
        self.assertIsInstance(result.get('error'), EOFError)
        self.assertNotIn('value', result)
        self.assertEqual(termios.tcgetattr(slave), original)

    def test_pipe_input_has_no_plaintext_fallback(self):
        read_fd, write_fd = os.pipe()
        try:
            with self.assertRaisesRegex(RuntimeError, 'interactive terminal'):
                config.read_reader_token(terminal_fd=read_fd)
        finally:
            os.close(read_fd)
            os.close(write_fd)

if __name__ == '__main__':
    unittest.main()
