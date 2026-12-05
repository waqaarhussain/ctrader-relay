#!/usr/bin/env bash
set -euo pipefail
if [[ ${EUID} -ne 0 ]]; then
  echo 'Run with: sudo bash relay/install-ubuntu.sh'
  exit 1
fi
SCRIPT_DIR=$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)
if [[ -e /etc/waqaar-cloud-relay/config.json ]]; then
  echo 'An installation already exists. It has not been changed. See README for updates.'
  exit 1
fi
read -r -p 'Public IPv4 address of THIS Ubuntu VPS: ' RELAY_IP </dev/tty
python3 - "$RELAY_IP" <<'PY'
import ipaddress,sys
ip=ipaddress.IPv4Address(sys.argv[1])
if not ip.is_global: raise SystemExit('Use a public IPv4 address.')
PY
read -r -p 'Email address for certificate renewal notices: ' RELAY_EMAIL </dev/tty
if [[ ! $RELAY_EMAIL =~ ^[^[:space:]@]+@[^[:space:]@]+\.[^[:space:]@]+$ ]]; then
  echo 'Enter a valid email address.'; exit 1
fi
# Do not displace an existing web server. Certbot can use its webroot instead.
WEBROOT=''
if [[ -n $(ss -H -ltn 'sport = :80') ]]; then
  echo 'Port 80 is already in use. Its service will remain running.'
  read -r -p 'Existing HTTP webroot serving THIS IP (blank to stop setup): ' WEBROOT </dev/tty
  if [[ -z $WEBROOT || ! -d $WEBROOT || $WEBROOT != /* ]]; then
    echo 'Stopped. Supply the existing webroot or configure an ACME challenge route first.'; exit 1
  fi
fi
if [[ -n $(ss -H -ltn 'sport = :25345') ]]; then
  echo 'Port 25345 is already in use. Nothing has been stopped.'; exit 1
fi
# Configure an already-enabled host firewall without enabling or resetting it.
if command -v ufw >/dev/null && LC_ALL=C ufw status | grep -q '^Status: active'; then
  ufw allow 80/tcp
  ufw allow 25345/tcp
fi
echo 'TCP ports 80 and 25345 must also be allowed in your VPS provider firewall.' 
echo "This setup requests a public IP certificate from Let's Encrypt and accepts its subscriber agreement."
apt-get update
apt-get install -y python3-venv python3-pip ca-certificates
python3 -m venv /opt/waqaar-relay-certbot
/opt/waqaar-relay-certbot/bin/pip install --disable-pip-version-check 'certbot==5.4.0'
CERTBOT_ARGS=(certonly --non-interactive --agree-tos --email "$RELAY_EMAIL" --preferred-profile shortlived --ip-address "$RELAY_IP" --cert-name waqaar-relay-ip)
if [[ -n $WEBROOT ]]; then
  CERTBOT_ARGS+=(--webroot --webroot-path "$WEBROOT")
else
  CERTBOT_ARGS+=(--standalone)
fi
/opt/waqaar-relay-certbot/bin/certbot "${CERTBOT_ARGS[@]}"
if ! id waqaar-relay >/dev/null 2>&1; then
  useradd --system --user-group --home-dir /var/lib/waqaar-cloud-relay --shell /usr/sbin/nologin waqaar-relay
fi
install -d -m 750 -o root -g waqaar-relay /etc/waqaar-cloud-relay /etc/waqaar-cloud-relay/tls
install -d -m 750 -o waqaar-relay -g waqaar-relay /var/lib/waqaar-cloud-relay
install -d -m 755 /opt/waqaar-cloud-relay
install -m 644 "$SCRIPT_DIR/relay.py" /opt/waqaar-cloud-relay/relay.py
python3 -m venv /opt/waqaar-cloud-relay/venv
/opt/waqaar-cloud-relay/venv/bin/pip install --disable-pip-version-check -r "$SCRIPT_DIR/requirements.txt"
python3 "$SCRIPT_DIR/configure.py" "$RELAY_IP"
chown root:waqaar-relay /etc/waqaar-cloud-relay/config.json
install -m 640 -o root -g waqaar-relay /etc/letsencrypt/live/waqaar-relay-ip/fullchain.pem /etc/waqaar-cloud-relay/tls/fullchain.pem
install -m 640 -o root -g waqaar-relay /etc/letsencrypt/live/waqaar-relay-ip/privkey.pem /etc/waqaar-cloud-relay/tls/privkey.pem
cat > /etc/systemd/system/waqaar-cloud-relay.service <<'EOF'
[Unit]
Description=Waqaar cTrader Cloud Relay
After=network-online.target
Wants=network-online.target
[Service]
Type=simple
User=waqaar-relay
Group=waqaar-relay
WorkingDirectory=/var/lib/waqaar-cloud-relay
Environment=WAQAAR_RELAY_CONFIG=/etc/waqaar-cloud-relay/config.json
ExecStart=/opt/waqaar-cloud-relay/venv/bin/python /opt/waqaar-cloud-relay/relay.py
ExecReload=/bin/kill -HUP $MAINPID
Restart=on-failure
RestartSec=5
UMask=0077
NoNewPrivileges=true
PrivateTmp=true
ProtectSystem=strict
ProtectHome=true
ReadWritePaths=/var/lib/waqaar-cloud-relay
[Install]
WantedBy=multi-user.target
EOF
install -d -m 755 /etc/letsencrypt/renewal-hooks/deploy
cat > /etc/letsencrypt/renewal-hooks/deploy/waqaar-cloud-relay <<'EOF'
#!/usr/bin/env bash
set -euo pipefail
[[ ${RENEWED_LINEAGE:-} == /etc/letsencrypt/live/waqaar-relay-ip ]] || exit 0
install -m 640 -o root -g waqaar-relay "$RENEWED_LINEAGE/fullchain.pem" /etc/waqaar-cloud-relay/tls/fullchain.pem
install -m 640 -o root -g waqaar-relay "$RENEWED_LINEAGE/privkey.pem" /etc/waqaar-cloud-relay/tls/privkey.pem
systemctl reload waqaar-cloud-relay.service
EOF
chmod 755 /etc/letsencrypt/renewal-hooks/deploy/waqaar-cloud-relay
cat > /etc/systemd/system/waqaar-relay-cert-renew.service <<'EOF'
[Unit]
Description=Renew Waqaar relay IP certificate
[Service]
Type=oneshot
ExecStart=/opt/waqaar-relay-certbot/bin/certbot renew --cert-name waqaar-relay-ip --quiet
EOF
cat > /etc/systemd/system/waqaar-relay-cert-renew.timer <<'EOF'
[Unit]
Description=Check Waqaar relay certificate renewal twice daily
[Timer]
OnBootSec=5min
OnUnitActiveSec=12h
RandomizedDelaySec=20min
Persistent=true
[Install]
WantedBy=timers.target
EOF
systemctl daemon-reload
systemctl enable --now waqaar-cloud-relay.service waqaar-relay-cert-renew.timer
systemctl --no-pager --full status waqaar-cloud-relay.service
echo 'Relay installed. View logs: sudo journalctl -u waqaar-cloud-relay -n 40 --no-pager'
echo 'Run the cBot with Connection test only = Yes first. Keep the local trading version stopped during the trading switchover.'
