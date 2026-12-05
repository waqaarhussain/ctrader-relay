#!/usr/bin/env python3
import getpass
import ipaddress
import json
import os
import re
import secrets
import sys
import termios
import tty
from pathlib import Path

def masked_token_preview(value):
    # Never display a whole short token or the middle of a complete one.
    masked = '*' * len(value) if len(value) <= 8 else value[:4] + '*' * 12 + value[-4:]
    return masked + ' (' + str(len(value)) + ' chars)'


def read_reader_token(prompt='Telegram reader token: ', *, terminal_fd=None):
    """Read from the controlling terminal with a live, partially masked preview."""
    owned = terminal_fd is None
    if owned:
        try:
            terminal_fd = os.open('/dev/tty', os.O_RDWR | os.O_NOCTTY)
        except OSError as error:
            raise RuntimeError('Run the installer from an interactive SSH terminal.') from error
    if not os.isatty(terminal_fd):
        if owned:
            os.close(terminal_fd)
        raise RuntimeError('Reader-token entry needs an interactive terminal.')
    original = termios.tcgetattr(terminal_fd)
    value, escape, pasting = '', '', False

    def draw():
        os.write(terminal_fd, ('\r\x1b[2K' + prompt + masked_token_preview(value)).encode())

    try:
        tty.setcbreak(terminal_fd)
        # Recognise pasted newlines without submitting before the user presses Enter.
        os.write(terminal_fd, b'\x1b[?2004h')
        draw()
        while True:
            raw = os.read(terminal_fd, 1)
            if not raw:
                raise EOFError('Token entry cancelled.')
            char = chr(raw[0])
            if escape:
                escape += char
                if escape == '\x1b[200~':
                    pasting, escape = True, ''
                elif escape == '\x1b[201~':
                    pasting, escape = False, ''
                elif len(escape) > 32 or (len(escape) > 2 and ('@' <= char <= '~')) or (len(escape) == 2 and char != '['):
                    escape = ''
                continue
            if char == '\x1b':
                escape = char
                continue
            if char in '\r\n':
                if pasting:
                    continue
                return value
            if char in ('\x03', '\x04'):
                raise KeyboardInterrupt() if char == '\x03' else EOFError('Token entry cancelled.')
            if char in ('\x7f', '\b'):
                value = value[:-1]
            elif char in ('\x15', '\x17'):
                value = ''
            elif char in '0123456789abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ:_-':
                if len(value) >= 512:
                    raise ValueError('Token entry too long. Check what was pasted.')
                value += char
            else:
                continue
            draw()
    finally:
        termios.tcsetattr(terminal_fd, termios.TCSADRAIN, original)
        os.write(terminal_fd, b'\x1b[?2004l\n')
        if owned:
            os.close(terminal_fd)


def main():
    ip = str(ipaddress.IPv4Address(sys.argv[1]))
    token = read_reader_token().strip()
    if not re.fullmatch(r'\d+:[A-Za-z0-9_-]+', token):
        raise SystemExit('That is not a valid-looking bot token. No config written.')
    dashboard_token = getpass.getpass('Dashboard service-access token (hidden; from Manage Dashboard): ').strip()
    if not dashboard_token or any(c.isspace() for c in dashboard_token):
        raise SystemExit('Enter the dashboard service-access token. No config written.')
    key = secrets.token_urlsafe(48)
    config = {'public_ip': ip, 'dashboard_token': dashboard_token, 'telegram_token': token, 'relay_key': key,
              'dashboard_base': 'https://waqaar-trading-stats.waqaar06.chatgpt.site',
              'database': '/var/lib/waqaar-cloud-relay/relay.sqlite3',
              'cert_file': '/etc/waqaar-cloud-relay/tls/fullchain.pem',
              'key_file': '/etc/waqaar-cloud-relay/tls/privkey.pem'}
    path = Path('/etc/waqaar-cloud-relay/config.json')
    if path.exists():
        raise SystemExit('Config already exists. Existing credentials have not been overwritten.')
    fd = os.open(path, os.O_WRONLY | os.O_CREAT | os.O_EXCL, 0o640)
    with os.fdopen(fd, 'w') as stream:
        json.dump(config, stream, indent=2)
    print('\nCopy these into the separate cloud cBot:')
    print('Relay URL: wss://' + ip + ':25345')
    print('Relay access key: ' + key)
    print('Connection test only: Yes')
    print('Telegram and dashboard tokens stay on this VPS. Do not paste the relay key into chat.')


if __name__ == '__main__':
    main()
