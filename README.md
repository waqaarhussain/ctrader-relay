# ctrader-relay

Ubuntu relay for Waqaar's Telegram copier running in cTrader Cloud. The cBot executes on cTrader Cloud; the small relay stays running on your VPS. No cTrader installation on Ubuntu is needed.

Experimental cloud build **1.027**. Keep your previous cBot as a fallback. Trading is disabled by default in the cloud build.

## Install on Ubuntu

Paste this single command into your Ubuntu SSH terminal:

```bash
curl -fsSL https://raw.githubusercontent.com/waqaarhussain/ctrader-relay/main/install.sh | sudo bash
```

It downloads the project, checks its file checksums, installs the relay and its dedicated system service, requests a trusted IP certificate, and schedules certificate renewal. No ZIP upload or domain purchase is needed.

Have these ready:

- Your VPS's public IPv4 address.
- An email address for certificate notices.
- Your Telegram **reader bot token**.
- Your dashboard **service-access token**, available under Manage Dashboard on your stats website.

The reader-token prompt shows its first four and last four characters while you type or paste, with the middle masked and a character count. Check the preview before pressing Enter. Backspace edits it; Ctrl+U clears it. Very short input stays fully masked. The dashboard token remains fully hidden. Both tokens stay in a private config on the VPS. The public source and downloadable cBot contain no saved tokens.

If UFW is already active, the installer permits TCP 80 and 25345 without enabling/resetting the firewall. Also allow those two ports in your VPS provider's firewall if it has one. Port 80 must remain available for automatic certificate renewal.

If another service already uses port 80, the installer keeps it running and asks for its existing HTTP webroot. If you do not know that path, stop there and send the message shown, with secrets removed. Do not stop n8n or replace its proxy to continue.

## Connect cTrader Cloud

1. Download [Waqaar_cTrader_CLOUD_VPS_RELAY_v1_027.algo](cbot/Waqaar_cTrader_CLOUD_VPS_RELAY_v1_027.algo?raw=true) and open it in cTrader.
2. Choose **In the cloud**.
3. Copy the **Relay URL** and **Relay access key** printed by the installer into the cBot inputs.
4. Leave **Connection test only = Yes**, then start the bot.
5. Look for `CLOUD CONNECTION TEST PASSED` in its log. The test does not consume signals or place trades.

The Telegram and dashboard token inputs in the cBot are retained for compatibility, but can stay blank. The relay uses the privately configured tokens. The dashboard URL input must match the relay's configured dashboard origin.

**The actual connection must pass on your broker's cloud infrastructure. Compilation is not proof that cTrader Cloud accepts the WebSocket connection.**

## Enable execution after the test

Try execution on a demo hedging account first. Stop the connection-test instance, then restart with **Connection test only = No** and **InpPersistTrackedTrades = true**.

Before enabling execution:

- Stop every local cBot or MT5 EA using the same Telegram reader bot token. Two readers can compete for updates.
- Switch while bot-owned positions and pending orders are flat. The old local state is not automatically migrated.
- Wait for the safe-start message before forwarding a fresh signal if skip-old is enabled.

Original trade settings are retained: pip sizes, money per pip, risk/commission sizing, TP handling, emergency SL buffer, symbol mapping, opposite positions, add-ons and TV SL moves. MARKET BUY, MARKET SELL, BUY LIMIT, SELL LIMIT and the original key-value/JSON/legacy message formats remain supported. The confirmation date/time line remains ignored.

### Market execution in version 1.027

Both cBots now submit ordinary `ExecuteMarketOrder` requests instead of market-range requests. Market entries have no slippage cap. `InpSlippagePoints` remains visible for preset compatibility but is ignored. Initial SL/TP, absolute protection adjustment and failure handling, position sizing, duplicate checks and BUY/SELL LIMIT behaviour are unchanged. Entries already beyond the signal SL/TP remain rejected. Actual fills can differ from sizing quotes and change realized risk. This is not yet a verified fix for the broker TechnicalError. MT5 remains v1.026. No Ubuntu relay update is required.

### SL buffers introduced in version 1.026

- `InpEmergencySlBufferPipsFxJpy`: **1 pip** by default.
- `InpEmergencySlBufferPipsXau`: **5 pips** by default, including XAUJPY.
- `InpUseEmergencySlBuffer` remains the master switch for both.

XAUJPY is selected as gold before any normal JPY rule. Its price distance uses the separate `InpXauJpyPipSize`, not `InpJpyPipSize`. Buffer conversion uses broker asset metadata, including symbols such as `XAUJPYm`. Other non-XAU symbols use the FX/JPY buffer input with their own configured pip size.

With the retained pip defaults: EURUSD buffer = 1 × 0.0001 = 0.0001; USDJPY = 1 × 0.01 = 0.01; XAUUSD = 5 × 0.10 = 0.50; XAUJPY = 5 × 10.0 = 50.0. Changing a pip-size input changes the corresponding price distance.

Buy stops are buffered downward and sell stops upward. The selection is shared by entry, pending-order and TV SL-move paths. TP and sizing routes are preserved. Broker price normalization still applies.

The old single `InpEmergencySlBufferPips` input has been replaced. Check both new inputs after importing an old preset. Existing stops are not automatically rewritten just by loading the new version; the buffer applies when the bot places an order or processes a subsequent SL move.

This update only requires replacing the cloud cBot. The running VPS relay service does not need reinstalling for the split-buffer change. Protocol and persistent-state schema are unchanged. The public cBot still contains no saved dashboard or Telegram tokens.

## Logs and connection details

```bash
sudo journalctl -u waqaar-cloud-relay -n 60 --no-pager
sudo systemctl status waqaar-cloud-relay --no-pager
sudo systemctl list-timers waqaar-relay-cert-renew.timer
```

Re-running the one-line installer on an already-configured server shows its connection details without overwriting its credentials or database. Keep the relay access key private.

Telegram HTTP 409 usually indicates another reader or a webhook. HTTP 401/404 usually indicates an incorrect bot token. The relay does not change webhook settings automatically.

## Persistence and limitations

State is saved in SQLite on the VPS. New signals pause during disconnection or while state checkpoints are unconfirmed. Existing broker SL/TP protections remain active independently. Unknown bot-owned positions/orders at startup block execution for manual review.

Telegram updates are claimed durably before execution. This provides **at-most-once handling**, not exactly-once broker execution: a crash after a claim but before placing an order can leave that signal unexecuted. It is not replayed automatically. Review the account and logs before forwarding it again. Original duplicate-ID checks are also extended to broker history.

Generated IDs are stable per Telegram update. Forwarding the same message as a fresh update generates a new ID. Retries retain that update context.

Dashboard reports are durably queued on the relay and retried if delivery fails. A queue acknowledgement does not mean the dashboard has already displayed the report. There remains a crash window between broker execution and the first confirmed state checkpoint, so interruptions during placement require review. A graceful stop can also leave a checkpoint in flight.

`InpSkipOldUpdatesOnStart` retains the original safe-start behaviour. When enabled, restarting skips unprocessed Telegram backlog.

Credentials: `/etc/waqaar-cloud-relay/config.json`. State and queued reports: `/var/lib/waqaar-cloud-relay/relay.sqlite3`. Keep backups private. Do not delete the database to clean dashboard stats. Do not commit config files, keys, certificates, databases or logs.

To fall back, stop the cloud instance first and switch when bot-owned positions/orders are flat. Restart the saved local cBot with its real reader token. Do not run both readers together.

## Development and checks

```bash
python3 -m venv .venv
.venv/bin/pip install -r relay/requirements.txt
.venv/bin/python -m unittest discover -s tests -v
bash -n install.sh relay/install-ubuntu.sh
```

Build the C# bot with .NET SDK 8 and the pinned cTrader.Automate package:

```bash
dotnet build cbot/WaqaarCloudRelay.csproj --configuration Release
```

No actual trades or live Telegram messages are sent by the automated tests. TLS integration tests use a local test certificate and a Python WebSocket client. The native cTrader Cloud runtime, live broker operations, public ACME issuance and your VPS installation still require actual testing. See [VALIDATION.md](VALIDATION.md).

Technical sources:

- [cTrader Cloud requirements](https://help.ctrader.com/ctrader-algo/documentation/cbots/cloud-requirements/)
- [cTrader WebSocket connection](https://help.ctrader.com/ctrader-algo/references/WebSocket/WebSocketClient/Connect/)
- [Let's Encrypt IP certificates and automatic renewal](https://letsencrypt.org/2026/03/11/shorter-certs-certbot)
