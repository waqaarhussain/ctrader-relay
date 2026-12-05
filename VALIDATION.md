# Validation, 5 December 2026

Release 1.025 changes installation and credential handling from the private 1.024 transport build. The Telegram and dashboard tokens are configured privately on Ubuntu. No credentials are embedded in the published cBot.

- Release build against cTrader.Automate 1.0.21, targeting .NET 6, with .NET SDK 8.0.428: zero warnings/errors.
- 641 automated C# checks against the saved local v1.023 implementation: message parsing and fields, pip/risk/money-per-pip helpers, original input groups/defaults, safe test-mode default, per-update IDs and Unicode channel-post envelopes. The dashboard-token default is intentionally blank in this public build; other original defaults are retained.
- 15 relay tests passed with websockets 14.2, including TLS authentication/reconnect, exclusive lease, malformed frames, durable state/claims, dashboard outbox/retry/dedupe, Telegram polling, non-consuming probes and server-side dashboard credentials overriding stale/blank client values.
- Installer Bash syntax and Python syntax checked. Publication files scanned to exclude the prior saved dashboard token.

The relay's HTTP responses in tests are fixtures. TLS tests use a local test certificate and a Python WebSocket client. No live trades, actual Telegram signals/notifications, public certificate issuance or installation on the user's VPS were performed. cTrader's native WebSocket client and its actual cloud runtime still need the connection test described in README.md.
