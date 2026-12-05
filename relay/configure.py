#!/usr/bin/env python3
import getpass
import ipaddress
import json
import os
import re
import secrets
import sys
from pathlib import Path

ip = str(ipaddress.IPv4Address(sys.argv[1]))
token = getpass.getpass('Telegram READER bot token (hidden): ').strip()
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
