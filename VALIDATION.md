# Validation, 5 December 2026, cBot release 1.027

Both local and relay cBots compiled using .NET SDK 8.0.428 and cTrader.Automate 1.0.21 with zero warnings/errors. A source comparison verified only the market request, version strings and explanatory startup log changed in each cBot. Initial relative protections, absolute SL/TP adjustment and emergency-close handling are unchanged. MT5 v1.026 was not modified.

All 21 relay/token-prompt tests and 60 buffer checks passed. Broker execution has not been verified for this release. Ordinary market execution is requested by the user; removal of the market range is not yet proven to resolve the observed TechnicalError. InpSlippagePoints is ignored by these cBots.

## Previous split-buffer validation

# Validation, 5 December 2026, release 1.026

This release splits the emergency SL buffer into FX/JPY (default 1 configured pip) and XAU (default 5 configured pips), with XAUJPY using the XAU amount and its separate configured pip size. Broker metadata resolves the price unit before ordinary JPY rules. Other order, TP and sizing methods are unchanged.

- Both local and cloud cBots compiled in Release with zero warnings/errors, using cTrader.Automate 1.0.21 and .NET SDK 8.0.428 targeting .NET 6.
- 85 numeric/default checks exercised the actual buffer, asset-aware unit resolver and price normalizer methods from the local and cloud sources, with deterministic symbol metadata. Cases include FX, JPY, XAUUSD, XAUJPY, broker suffixes, a gold alias, buy/sell directions, custom XAUJPY pip size, zero buffers and the disabled master switch.
- The repository's cloud-only test project independently runs 60 checks against the current production methods, extracted at test time. This includes input defaults and removal of the old single buffer field.
- 57 numeric checks exercised the MT5 buffer functions in a portable harness. This is not full MetaEditor compilation; MetaEditor is unavailable in the workspace.
- Source comparisons verified unchanged sizing, TP, entry/limit execution, SL-move, add-on, close and alert-parser bodies, and unchanged persistent-state keys.
- Relay transport tests and Bash/Python syntax checks remain part of CI. No real orders are sent by tests.

The relay predecessor was also checked for TLS authentication/reconnect, exclusive reader lease, durable state/claims, dashboard queuing/retry and private server-side credentials. Those transport and credential routes are unchanged by this release.

No live trades, actual Telegram signals/notifications, public certificate issuance or installation on the user's VPS were performed. cTrader Cloud connectivity and live broker execution still require testing on the actual account. The running relay service does not need reinstalling for this cBot-only buffer change.

## Installer reader-token preview

The installer shows the first four and last four reader-token characters with the middle masked, while typing or pasting and before Enter. The cBots and their release numbers are unchanged.

Six pseudo-terminal tests passed: live preview without exposing the whole token; short-input masking; bracketed paste without premature newline submission; Backspace/Ctrl+U and ignored arrow keys; cancellation with terminal restoration; and refusal to fall back to plaintext pipe input. No real credentials or network requests were used.
