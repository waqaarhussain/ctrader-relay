#!/usr/bin/env bash
# Run: curl -fsSL https://raw.githubusercontent.com/waqaarhussain/ctrader-relay/main/install.sh | sudo bash
set -euo pipefail
main() {
  local check_only=0
  if [[ ${1:-} == --check-download ]]; then check_only=1; fi
  if [[ $check_only -eq 0 ]]; then
  if [[ ${EUID} -ne 0 ]]; then
    echo 'Run this installer with sudo (see the command in README.md).'; return 1
  fi
  if [[ ! -r /etc/os-release ]]; then echo 'Ubuntu is required.'; return 1; fi
  . /etc/os-release
  if [[ ${ID:-} != ubuntu ]]; then echo 'This installer is for Ubuntu.'; return 1; fi
  if ! ( : </dev/tty ) 2>/dev/null; then echo 'Run this command in an interactive SSH terminal.'; return 1; fi
  if [[ -f /etc/waqaar-cloud-relay/config.json ]]; then
    echo 'The relay is already configured. Your credentials and state have been kept.'
    python3 - <<'PY'
import json
from pathlib import Path
c=json.loads(Path('/etc/waqaar-cloud-relay/config.json').read_text())
if c.get('public_ip'): print('Relay URL: wss://'+c['public_ip']+':25345')
print('Relay access key: '+c['relay_key'])
print('Connection test only: Yes')
print('cBot: https://raw.githubusercontent.com/waqaarhussain/ctrader-relay/main/cbot/Waqaar_cTrader_CLOUD_VPS_RELAY_v1_026.algo')
PY
    systemctl --no-pager --full status waqaar-cloud-relay.service || true
    return 0
  fi
  fi
  local missing=0 program
  for program in curl tar python3 sha256sum; do command -v "$program" >/dev/null || missing=1; done
  if [[ $missing -eq 1 ]]; then
    if [[ $check_only -eq 1 ]]; then echo 'Install curl, tar, python3 and sha256sum to check the download.'; return 1; fi
    apt-get update
    apt-get install -y curl tar python3 ca-certificates
  fi
  local stage
  stage=$(mktemp -d /tmp/ctrader-relay-install.XXXXXXXX)
  CTRADER_RELAY_INSTALL_STAGE=$stage
  trap 'rm -rf -- "$CTRADER_RELAY_INSTALL_STAGE"' EXIT
  echo 'Downloading ctrader-relay from GitHub...'
  curl --proto '=https' --tlsv1.2 --fail --silent --show-error --location --retry 2 \
    https://codeload.github.com/waqaarhussain/ctrader-relay/tar.gz/refs/heads/main -o "$stage/source.tar.gz"
  mkdir "$stage/source"
  tar -xzf "$stage/source.tar.gz" --strip-components=1 -C "$stage/source"
  (cd "$stage/source" && sha256sum --check --status SHA256SUMS)
  if [[ $check_only -eq 1 ]]; then echo 'Download/checksums passed. No installation performed.'; return 0; fi
  echo 'Download checks passed. Starting Ubuntu setup...'
  bash "$stage/source/relay/install-ubuntu.sh" </dev/tty
  echo
  echo 'Install this cBot on your PC, then choose In the cloud:'
  echo 'https://raw.githubusercontent.com/waqaarhussain/ctrader-relay/main/cbot/Waqaar_cTrader_CLOUD_VPS_RELAY_v1_026.algo'
}
main "$@"
