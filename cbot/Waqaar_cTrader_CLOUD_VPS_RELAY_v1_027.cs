// Waqaar cTrader CLOUD / VPS RELAY v1.027. Separate FX/JPY and XAU SL buffers.
// Cloud trading is OFF by default. See README before enabling execution.
// Original trade defaults retained. Credentials are configured privately on the Ubuntu relay.
using System;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using cAlgo.API;
using cAlgo.API.Internals;
namespace cAlgo.Robots {
public enum SignalSourceMode { TvAlerts = 0, Mt5ScannerReserved = 1 }
public enum LotSourceMode { FromCBot = 0, FromTv = 1 }
public enum EaLotMode { RiskMoney = 0, MoneyPerPip = 1, Fixed = 2 }
public enum CommissionRiskModel { IcMarketsUsdPer100k = 0, FixedPerLot = 1 }

[Robot(TimeZone = TimeZones.UTC, AccessRights = AccessRights.None)]
public class WaqaarTvTelegramExecutorCloud : Robot {
[Parameter("InpReaderBotToken", Group = "0. Telegram Group Reader", DefaultValue = "", IsValueVisibleInTitle = false)]
public string InpReaderBotToken { get; set; }
[Parameter("InpChatId", Group = "0. Telegram Group Reader", DefaultValue = "0")]
public string InpChatId { get; set; }
[Parameter("InpPollSeconds", Group = "0. Telegram Group Reader", DefaultValue = 1)]
public int InpPollSeconds { get; set; }
[Parameter("InpSkipOldUpdatesOnStart", Group = "0. Telegram Group Reader", DefaultValue = true)]
public bool InpSkipOldUpdatesOnStart { get; set; }
[Parameter("InpPrintDebug", Group = "0. Telegram Group Reader", DefaultValue = false)]
public bool InpPrintDebug { get; set; }
[Parameter("InpFailedOrderNotifyChatId", Group = "0. Telegram Group Reader", DefaultValue = "")]
public string InpFailedOrderNotifyChatId { get; set; }
[Parameter("InpRetryClosedMarketAlerts", Group = "0. Telegram Group Reader", DefaultValue = true)]
public bool InpRetryClosedMarketAlerts { get; set; }
[Parameter("InpRetryClosedMarketEverySeconds", Group = "0. Telegram Group Reader", DefaultValue = 600)]
public int InpRetryClosedMarketEverySeconds { get; set; }
[Parameter("InpRetryClosedMarketMaxMinutes", Group = "0. Telegram Group Reader", DefaultValue = 90)]
public int InpRetryClosedMarketMaxMinutes { get; set; }
[Parameter("InpRetryClosedMarketMaxItems", Group = "0. Telegram Group Reader", DefaultValue = 50)]
public int InpRetryClosedMarketMaxItems { get; set; }
[Parameter("InpSignalSourceMode", Group = "0A. Signal Source", DefaultValue = SignalSourceMode.TvAlerts)]
public SignalSourceMode InpSignalSourceMode { get; set; }
[Parameter("InpMagicNumber", Group = "1. Execution", DefaultValue = 260511)]
public int InpMagicNumber { get; set; }
[Parameter("InpSlippagePoints", Group = "1. Execution", DefaultValue = 20)]
public int InpSlippagePoints { get; set; }
[Parameter("InpCloseExistingSymbolOnNewSignal", Group = "1. Execution", DefaultValue = false)]
public bool InpCloseExistingSymbolOnNewSignal { get; set; }
[Parameter("InpSkipNewSignalIfSymbolAlreadyOpen", Group = "1. Execution", DefaultValue = false)]
public bool InpSkipNewSignalIfSymbolAlreadyOpen { get; set; }
[Parameter("InpRejectDuplicateId", Group = "1. Execution", DefaultValue = true)]
public bool InpRejectDuplicateId { get; set; }
[Parameter("InpAutoGenerateMissingTradeId", Group = "1. Execution", DefaultValue = true)]
public bool InpAutoGenerateMissingTradeId { get; set; }
[Parameter("InpUseEmergencySlBuffer", Group = "1A. TV Prices / Emergency SL", DefaultValue = true)]
public bool InpUseEmergencySlBuffer { get; set; }
[Parameter("FX/JPY SL buffer (pips)", Group = "1A. TV Prices / Emergency SL", DefaultValue = 1.0)]
public double InpEmergencySlBufferPipsFxJpy { get; set; }
[Parameter("XAU SL buffer (pips)", Group = "1A. TV Prices / Emergency SL", DefaultValue = 5.0)]
public double InpEmergencySlBufferPipsXau { get; set; }
[Parameter("InpBrokerSymbolPrefix", Group = "1B. Symbol Mapping", DefaultValue = "")]
public string InpBrokerSymbolPrefix { get; set; }
[Parameter("InpBrokerSymbolSuffix", Group = "1B. Symbol Mapping", DefaultValue = "")]
public string InpBrokerSymbolSuffix { get; set; }
[Parameter("InpLotSource", Group = "2. Lot Size / Risk", DefaultValue = LotSourceMode.FromCBot)]
public LotSourceMode InpLotSource { get; set; }
[Parameter("InpLotMode", Group = "2. Lot Size / Risk", DefaultValue = EaLotMode.MoneyPerPip)]
public EaLotMode InpLotMode { get; set; }
[Parameter("InpRiskMoney", Group = "2. Lot Size / Risk", DefaultValue = 50.0)]
public double InpRiskMoney { get; set; }
[Parameter("InpMoneyPerPip", Group = "2. Lot Size / Risk", DefaultValue = 1.0)]
public double InpMoneyPerPip { get; set; }
[Parameter("InpFixedLot", Group = "2. Lot Size / Risk", DefaultValue = 0.10)]
public double InpFixedLot { get; set; }
[Parameter("InpRiskHeadroomVolumeSteps", Group = "2. Lot Size / Risk", DefaultValue = 0)]
public int InpRiskHeadroomVolumeSteps { get; set; }
[Parameter("InpRiskCapToleranceMoney", Group = "2. Lot Size / Risk", DefaultValue = 0.0)]
public double InpRiskCapToleranceMoney { get; set; }
[Parameter("InpIncludeCommission", Group = "2B. Commission In Risk", DefaultValue = true)]
public bool InpIncludeCommission { get; set; }
[Parameter("InpCommissionRiskModel", Group = "2B. Commission In Risk", DefaultValue = CommissionRiskModel.IcMarketsUsdPer100k)]
public CommissionRiskModel InpCommissionRiskModel { get; set; }
[Parameter("InpCommissionUsdPer100kPerSide", Group = "2B. Commission In Risk", DefaultValue = 3.0)]
public double InpCommissionUsdPer100kPerSide { get; set; }
[Parameter("InpCommissionPerLotPerSide", Group = "2B. Commission In Risk", DefaultValue = 3.50)]
public double InpCommissionPerLotPerSide { get; set; }
[Parameter("InpCommissionCurrency", Group = "2B. Commission In Risk", DefaultValue = "USD")]
public string InpCommissionCurrency { get; set; }
[Parameter("InpCommissionAssumeRoundTurn", Group = "2B. Commission In Risk", DefaultValue = true)]
public bool InpCommissionAssumeRoundTurn { get; set; }
[Parameter("InpFxPipSize", Group = "2C. Pip Sizes", DefaultValue = 0.0001)]
public double InpFxPipSize { get; set; }
[Parameter("InpJpyPipSize", Group = "2C. Pip Sizes", DefaultValue = 0.01)]
public double InpJpyPipSize { get; set; }
[Parameter("InpXauJpyPipSize", Group = "2C. Pip Sizes", DefaultValue = 10.0)]
public double InpXauJpyPipSize { get; set; }
[Parameter("InpXauPipSize", Group = "2C. Pip Sizes", DefaultValue = 0.10)]
public double InpXauPipSize { get; set; }
[Parameter("InpXagPipSize", Group = "2C. Pip Sizes", DefaultValue = 0.01)]
public double InpXagPipSize { get; set; }
[Parameter("InpExoticPipSize", Group = "2C. Pip Sizes", DefaultValue = 0.0001)]
public double InpExoticPipSize { get; set; }
[Parameter("InpDashboardEnabled", Group = "3. Stats Dashboard", DefaultValue = true)]
public bool InpDashboardEnabled { get; set; }
[Parameter("InpDashboardBaseUrl", Group = "3. Stats Dashboard", DefaultValue = "https://waqaar-trading-stats.waqaar06.chatgpt.site")]
public string InpDashboardBaseUrl { get; set; }
[Parameter("InpDashboardSecret", Group = "3. Stats Dashboard", DefaultValue = "", IsValueVisibleInTitle = false)]
public string InpDashboardSecret { get; set; }
[Parameter("InpDashboardAccessToken", Group = "3. Stats Dashboard", DefaultValue = "", IsValueVisibleInTitle = false)]
public string InpDashboardAccessToken { get; set; }
[Parameter("InpDashboardHeartbeatSeconds", Group = "3. Stats Dashboard", DefaultValue = 20)]
public int InpDashboardHeartbeatSeconds { get; set; }
[Parameter("InpDashboardTimeoutMs", Group = "3. Stats Dashboard", DefaultValue = 2500)]
public int InpDashboardTimeoutMs { get; set; }
[Parameter("InpPersistTrackedTrades", Group = "3A. Persistent Trade State", DefaultValue = true)]
public bool InpPersistTrackedTrades { get; set; }
// Cloud transport is asynchronous. No HTTP or LocalStorage API is used here.
[Parameter("Relay URL (wss, port 25345)", Group = "Cloud Relay", DefaultValue = "")]
public string InpRelayUrl { get; set; }
[Parameter("Relay access key", Group = "Cloud Relay", DefaultValue = "", IsValueVisibleInTitle = false)]
public string InpRelayAccessKey { get; set; }
[Parameter("Connection test only", Group = "Cloud Relay", DefaultValue = true)]
public bool InpCloudTestOnly { get; set; }
public sealed class CloudPostSnapshot { public string Id; public Dictionary<string, object> Payload; }
public sealed class CloudSnapshot {
    public int Version = 1;
    public List<Track> Tracks = new List<Track>();
    public List<Retry> Retries = new List<Retry>();
    public List<string> Processed = new List<string>(), Reported = new List<string>();
    public List<CloudPostSnapshot> Posts = new List<CloudPostSnapshot>();
    public long Offset;
}
sealed class CloudCall { public DateTime Deadline; public Action<JsonElement?> Reply; }
sealed class CloudPost { public Dictionary<string, object> Payload; public bool InFlight, Accepted; public DateTime Next; }
readonly System.Collections.Concurrent.ConcurrentQueue<string> _cloudReceived = new System.Collections.Concurrent.ConcurrentQueue<string>();
readonly Dictionary<string, CloudCall> _cloudCalls = new Dictionary<string, CloudCall>();
readonly Dictionary<string, CloudPost> _cloudPosts = new Dictionary<string, CloudPost>();
readonly Queue<TelegramUpdate> _cloudInbox = new Queue<TelegramUpdate>();
WebSocketClient _cloudSocket;
readonly string _cloudSession = Guid.NewGuid().ToString("N");
volatile int _cloudGeneration;
bool _cloudConnecting, _cloudAuthenticated, _cloudStateLoaded, _cloudLoading, _cloudDirty, _cloudSaving, _cloudPolling, _cloudClaiming;
long _cloudRevision;
DateTime _cloudConnectDeadline, _cloudNextConnect, _cloudNextPing;
string _cloudContext = "", _cloudSerializedState = "";
protected override void OnStart() {
    if (!Uri.TryCreate(InpRelayUrl, UriKind.Absolute, out var uri) || uri.Scheme != "wss" || uri.Port != 25345 || uri.UserInfo != "" || uri.Query != "" || uri.Fragment != "") {
        Log("CLOUD SETUP: enter wss://YOUR_PUBLIC_IP:25345 in Relay URL. Only trusted TLS connections on port 25345 are accepted."); Stop(); return;
    }
    if (string.IsNullOrWhiteSpace(InpRelayAccessKey)) { Log("CLOUD SETUP: enter the relay access key printed by the Ubuntu installer."); Stop(); return; }
    if (!InpPersistTrackedTrades) { Log("CLOUD SETUP: InpPersistTrackedTrades must be true. Cloud state is stored on the relay."); Stop(); return; }
    // Telegram credentials live on the relay. Preserve the original input for compatibility.
    InpReaderBotToken = "RELAY";
    Log("Waqaar Cloud Relay v1.027 EXPERIMENTAL. Connection test only=" + InpCloudTestOnly + ". No native HTTP; persistent state uses the relay.");
    Timer.Start(TimeSpan.FromSeconds(1)); CloudConnect();
}
void CloudConnect() {
    if (_stopping || _cloudConnecting || _cloudAuthenticated || DateTime.UtcNow < _cloudNextConnect) return;
    int generation = ++_cloudGeneration;
    try {
        _cloudSocket?.Dispose();
        _cloudSocket = new WebSocketClient(new WebSocketClientOptions { KeepAliveInterval = TimeSpan.FromSeconds(20) });
        _cloudSocket.Connected += e => { if (generation == _cloudGeneration) _cloudReceived.Enqueue("@CONNECTED"); };
        _cloudSocket.Disconnected += e => { if (generation == _cloudGeneration) _cloudReceived.Enqueue("@DISCONNECTED"); };
        _cloudSocket.TextReceived += e => { if (generation == _cloudGeneration) _cloudReceived.Enqueue(e.Text); };
        _cloudConnecting = true; _cloudConnectDeadline = DateTime.UtcNow.AddSeconds(20);
        Log("CLOUD: connecting to the relay...");
        _cloudSocket.Connect(new Uri(InpRelayUrl));
    } catch (Exception e) { CloudDisconnected("connect failed: " + e.GetType().Name); }
}
void CloudDisconnected(string reason) {
    _cloudAuthenticated = _cloudConnecting = false; _cloudNextConnect = DateTime.UtcNow.AddSeconds(10);
    var pending = _cloudCalls.Values.ToArray(); _cloudCalls.Clear();
    foreach (var call in pending) call.Reply(null);
    Log("CLOUD: " + reason + ". Signal execution is paused until the relay reconnects. Existing broker protections remain active.");
}
void CloudRpc(string op, Dictionary<string, object> payload, Action<JsonElement?> reply) {
    if (_cloudSocket == null || (!_cloudAuthenticated && op != "hello")) { reply(null); return; }
    string id = Guid.NewGuid().ToString("N");
    _cloudCalls[id] = new CloudCall { Deadline = DateTime.UtcNow.AddSeconds(20), Reply = reply };
    try { _cloudSocket.Send(JsonSerializer.Serialize(new { id, op, payload })); }
    catch { _cloudCalls.Remove(id); reply(null); }
}
static bool CloudOk(JsonElement? r) => r.HasValue && r.Value.TryGetProperty("ok", out var ok) && ok.ValueKind == JsonValueKind.True;
static string CloudString(JsonElement? r, string key) => r.HasValue && r.Value.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";
void CloudPump() {
    int drained = 0;
    while (drained++ < 200 && _cloudReceived.TryDequeue(out var text)) {
        if (text == "@DISCONNECTED") { CloudDisconnected("connection lost"); continue; }
        if (text == "@CONNECTED") {
            CloudRpc("hello", new Dictionary<string, object> { ["key"] = InpRelayAccessKey.Trim(), ["session"] = _cloudSession, ["scope"] = StateKey }, r => {
                _cloudConnecting = false;
                if (!CloudOk(r)) { CloudDisconnected("authentication failed or another cloud instance owns the relay"); return; }
                if (InpDashboardEnabled && CloudString(r, "dashboard_base").TrimEnd('/') != (InpDashboardBaseUrl ?? "").Trim().TrimEnd('/')) {
                    Log("CLOUD STOPPED: dashboard URL differs from the relay configuration. Align the two URLs before starting."); Stop(); return;
                }
                _cloudAuthenticated = true; _cloudNextPing = DateTime.UtcNow.AddSeconds(10);
                Log("CLOUD RELAY CONNECTED: authenticated encrypted connection established.");
                if (InpCloudTestOnly) CloudRpc("probe", new Dictionary<string, object> { ["access_token"] = "" }, p => {
                    if (CloudOk(p)) Log("CLOUD CONNECTION TEST PASSED: Telegram credentials valid; dashboard reachable. Trading remains DISABLED. Stop this test before starting the trading instance.");
                    else Log("CLOUD CONNECTION TEST FAILED: " + CloudString(p, "error") + ". Trading remains DISABLED.");
                });
            });
            continue;
        }
        try {
            using (var doc = JsonDocument.Parse(text)) {
                var root = doc.RootElement;
                if (root.TryGetProperty("id", out var id) && _cloudCalls.TryGetValue(id.GetString() ?? "", out var call)) {
                    _cloudCalls.Remove(id.GetString()); call.Reply(root.Clone());
                }
            }
        } catch (Exception e) { Log("CLOUD: invalid relay reply: " + e.GetType().Name); }
    }
    foreach (var item in _cloudCalls.Where(x => x.Value.Deadline < DateTime.UtcNow).ToArray()) { _cloudCalls.Remove(item.Key); item.Value.Reply(null); }
    if (_cloudConnecting && DateTime.UtcNow > _cloudConnectDeadline) CloudDisconnected("connection timed out; verify port 25345, the certificate, and your cTrader cloud server's WebSocket support");
    if (!_cloudAuthenticated) { CloudConnect(); return; }
    if (DateTime.UtcNow >= _cloudNextPing) {
        _cloudNextPing = DateTime.UtcNow.AddSeconds(10);
        CloudRpc("ping", new Dictionary<string, object>(), r => { if (!CloudOk(r)) CloudDisconnected("relay health check failed"); });
    }
    if (InpCloudTestOnly) return;
    if (!_cloudStateLoaded) { if (!_cloudLoading) LoadState(); return; }
    if (_cloudDirty && !_cloudSaving) CloudFlushState();
    foreach (var post in _cloudPosts.Values.Where(p => !p.Accepted && !p.InFlight && p.Next <= DateTime.UtcNow).Take(10).ToArray()) {
        post.InFlight = true;
        CloudRpc("dashboard", post.Payload, r => { post.InFlight = false; post.Accepted = CloudOk(r); if (post.Accepted) SaveState(); post.Next = DateTime.UtcNow.AddSeconds(10); });
    }
}
void SaveState() {
    if (!_stateLoaded) return;
    var snapshot = new CloudSnapshot { Tracks = _tracks.Where(t => t.Active).ToList(), Retries = _retries.ToList(), Processed = _processed.ToList(), Reported = _reported.ToList(), Offset = _offset,
        Posts = _cloudPosts.Where(p => !p.Value.Accepted).Select(p => new CloudPostSnapshot { Id = p.Key, Payload = p.Value.Payload }).ToList() };
    string state = JsonSerializer.Serialize(snapshot, _json);
    if (state == _cloudSerializedState) return;
    _cloudSerializedState = state; _cloudDirty = true; _cloudRevision++;
}
void CloudFlushState() {
    if (!_cloudAuthenticated || !_cloudStateLoaded || _cloudSaving) return;
    long revision = _cloudRevision;
    string state = _cloudSerializedState; _cloudSaving = true;
    CloudRpc("state_put", new Dictionary<string, object> { ["state"] = state }, r => {
        _cloudSaving = false;
        if (CloudOk(r)) { if (_cloudRevision == revision) _cloudDirty = false; }
        else ReaderDiagnostic("CLOUD: state checkpoint not confirmed. New signals are paused; reconnect/retry is automatic.");
    });
}
void LoadState() {
    _cloudLoading = true;
    CloudRpc("state_get", new Dictionary<string, object>(), r => {
        _cloudLoading = false;
        if (!CloudOk(r)) { ReaderDiagnostic("CLOUD: waiting for persistent state. No signal execution yet."); return; }
        try {
            string saved = CloudString(r, "state");
            var snap = saved == "" ? new CloudSnapshot() : JsonSerializer.Deserialize<CloudSnapshot>(saved, _json);
            if (snap == null || snap.Version != 1) throw new InvalidOperationException("Unsupported state format");
            foreach (var t in snap.Tracks) if (t.Active && t.Symbol != "" && Pos(t.RiskSl) && Math.Abs(t.Direction) == 1) _tracks.Add(t);
            foreach (var id in snap.Processed) _processed.Add(id);
            foreach (var id in snap.Reported) _reported.Add(id);
            _retries.AddRange(snap.Retries); _offset = snap.Offset;
            foreach (var p in snap.Posts) if (!string.IsNullOrWhiteSpace(p.Id) && p.Payload != null) {
                p.Payload["access_token"] = ""; p.Payload["legacy_secret"] = InpDashboardSecret ?? "";
                _cloudPosts[p.Id] = new CloudPost { Payload = p.Payload };
            }
            // A fresh cloud instance must not take over unknown local positions or invent their original risk.
            if (Positions.Any(p => Own(p) && !_tracks.Any(t => t.PositionId == p.Id || t.Label == p.Label)) || PendingOrders.Any(o => Own(o) && !_tracks.Any(t => t.OrderId == o.Id || t.Label == o.Label))) {
                Log("CLOUD STOPPED: existing WQ positions/orders have no relay state. Finish migrating with a flat account, or use the saved local cBot to manage them. No positions have been changed."); Stop(); return;
            }
            _stateLoaded = _cloudStateLoaded = true;
            Log("CLOUD: restored " + _tracks.Count + " tracked positions/orders from the relay.");
            SaveState(); StartExecutor();
        } catch (Exception e) { Log("CLOUD STOPPED: persistent state could not be restored: " + e.GetType().Name + ". No signal execution."); Stop(); }
    });
}
void SkipOldUpdates() {
    _skipPending = true;
    if (_cloudPolling || !_cloudAuthenticated) return;
    _cloudPolling = true;
    CloudRpc("updates", new Dictionary<string, object> { ["offset"] = -1L }, r => {
        _cloudPolling = false;
        if (!CloudOk(r) || !TelegramCodec.Decode(CloudString(r, "body"), out var updates, out var failure)) { ReaderDiagnostic("CLOUD: Telegram safe start pending; check relay logs and bot token."); return; }
        foreach (var u in updates) _offset = Math.Max(_offset, u.Id + 1);
        _skipPending = false; SaveState(); Log("Telegram safe start complete: old updates skipped. Forward a signal after this line.");
    });
}
bool _skipPending;
void PollTelegram() {
    if (InpSignalSourceMode != SignalSourceMode.TvAlerts) { ReaderDiagnostic("Telegram reader inactive: InpSignalSourceMode must be TvAlerts."); return; }
    if (_skipPending) { SkipOldUpdates(); return; }
    if (_cloudPolling || _cloudInbox.Count > 0 || _cloudClaiming || _cloudDirty || _cloudSaving) return;
    _cloudPolling = true;
    CloudRpc("updates", new Dictionary<string, object> { ["offset"] = _offset }, r => {
        _cloudPolling = false;
        if (!CloudOk(r)) { ReaderDiagnostic("CLOUD: Telegram polling failed. Check the relay log for a token/webhook/reader conflict."); return; }
        if (!TelegramCodec.Decode(CloudString(r, "body"), out var updates, out var failure)) { ReaderDiagnostic(failure); return; }
        foreach (var u in updates) if (u.Id > 0 && u.Id >= _offset) _cloudInbox.Enqueue(u);
    });
}
void CloudAdvanceInbox() {
    if (_cloudClaiming || _cloudDirty || _cloudSaving || _cloudInbox.Count == 0 || !_cloudAuthenticated) return;
    var u = _cloudInbox.Peek(); _cloudClaiming = true;
    CloudRpc("claim", new Dictionary<string, object> { ["update_id"] = u.Id }, r => {
        _cloudClaiming = false;
        if (!CloudOk(r)) { ReaderDiagnostic("CLOUD: could not confirm the signal claim. Execution paused for this update."); return; }
        _cloudInbox.Dequeue(); _offset = Math.Max(_offset, u.Id + 1);
        bool claimed = r.Value.TryGetProperty("claimed", out var c) && c.ValueKind == JsonValueKind.True;
        if (!claimed) Log("Telegram SKIPPED: update=" + u.Id + " was already claimed. No automatic replay.");
        else {
            long.TryParse((InpChatId ?? "0").Trim(), NumberStyles.Integer, Inv, out long wanted);
            if (u.Supported && u.Text != "" && (wanted == 0 || wanted == u.ChatId)) {
                string text = TelegramCodec.Normalize(u.Text); _cloudContext = "TG_" + u.Id.ToString(Inv); SignalCodec.CloudContext = _cloudContext;
                Log("Telegram RECEIVED " + u.Kind + " update=" + u.Id + " chat=" + u.ChatId + " header=" + text.Split('\n')[0]);
                _busy = true;
                try { ProcessMessage(text, true, true); }
                finally { _busy = false; _cloudContext = SignalCodec.CloudContext = ""; }
            } else if (u.Supported && wanted != 0 && wanted != u.ChatId) Log("Telegram SKIPPED: chat filter mismatch update=" + u.Id + " received_chat=" + u.ChatId);
            else Log("Telegram SKIPPED non-text or unsupported update=" + u.Id);
        }
        SaveState();
    });
}
static string CloudDigest(string value) { using (var sha = System.Security.Cryptography.SHA256.Create()) return Convert.ToHexString(sha.ComputeHash(Encoding.UTF8.GetBytes(value))); }
bool CloudDashboard(string endpoint, string body) {
    bool transient = endpoint == "/api/heartbeat" || endpoint == "/api/positions";
    string id = transient ? endpoint : CloudDigest(endpoint + "\n" + body);
    if (_cloudPosts.TryGetValue(id, out var old)) {
        if (old.Accepted) { if (!transient) return true; _cloudPosts.Remove(id); }
        else return false;
    }
    var payload = new Dictionary<string, object> { ["endpoint"] = endpoint, ["body"] = body, ["access_token"] = "", ["legacy_secret"] = InpDashboardSecret ?? "", ["dedupe"] = transient ? Guid.NewGuid().ToString("N") : id };
    _cloudPosts[id] = new CloudPost { Payload = payload }; SaveState(); return false;
}
void NotifyFailure(string symbol, string reason) {
    if (string.IsNullOrWhiteSpace(InpFailedOrderNotifyChatId) || InpFailedOrderNotifyChatId.Trim() == "0") return;
    var msg = new Dictionary<string, object> { ["chat_id"] = InpFailedOrderNotifyChatId.Trim(), ["text"] = (symbol == "" ? "UNKNOWN" : symbol.ToUpperInvariant()) + "\nTrade Failed\n\"" + reason + "\"" };
    CloudRpc("notify", msg, r => { if (!CloudOk(r)) Log("CLOUD: trade-failure notification could not be queued."); });
}

// A configured pip is a PRICE distance. Native cTrader pips are used only at API boundaries.
public sealed class Alert {
    public bool valid, isClose, isCancel, isMoveSl, isLimit, applyToAllSymbolSide, enterAnotherPosition;
    public bool tpRequired = true;
    public int direction;
    public string symbol = "", id = "", reason = "", model = "", newTradeId = "";
    public double entry, originalEntry, sl, tp, tpR, tvLot, newPositionEntry, newPositionSl, newPositionTp;
}
public static class SignalCodec {
    static long _serial;
    public static string CloudContext = "";
    public static string Upper(string s) => (s ?? "").Trim().ToUpperInvariant();
    public static bool Positive(double v) => !double.IsNaN(v) && !double.IsInfinity(v) && v > 0;
    public static double Number(string s) { double x; return double.TryParse((s ?? "").Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out x) && !double.IsNaN(x) && !double.IsInfinity(x) ? x : 0; }
    public static string Core(string s) { var x = Upper(s); x = x.Substring(x.LastIndexOf(':') + 1); return x.Replace(".RAW", "").Replace(".R", ""); }
    static string Key(string s) => Upper(s).Replace(' ', '_').Replace('-', '_');
    static bool Boolean(string s) => new[] { "TRUE", "YES", "Y", "1" }.Contains(Upper(s));
    static int Direction(string s) => Upper(s) == "BUY" || Upper(s) == "LONG" ? 1 : Upper(s) == "SELL" || Upper(s) == "SHORT" ? -1 : 0;
    public static string AutoId(string symbol, int dir) => CloudContext != "" ? "TV_" + CloudContext + "_" + Core(symbol) + "_" + dir.ToString(CultureInfo.InvariantCulture) : "TV_" + Core(symbol) + "_" + (dir == 1 ? "B" : dir == -1 ? "S" : "X") + "_" + DateTimeOffset.UtcNow.ToUnixTimeSeconds() + "_" + System.Threading.Interlocked.Increment(ref _serial);
    static void Ensure(Alert m, bool auto) { if (auto && m.id == "" && !m.isClose && !m.isCancel && !m.isMoveSl) m.id = AutoId(m.symbol, m.direction); }
    static string AddId(string symbol, string id) { if (string.IsNullOrWhiteSpace(id) || new[] { "0", "NULL", "NA" }.Contains(Upper(id))) return ""; return Upper(id).StartsWith("TVADD_") ? id.Trim() : "TVADD_" + Core(symbol) + "_" + id.Trim(); }
    public static Dictionary<string, string> Fields(string text) {
        var d = new Dictionary<string, string>(); text = (text ?? "").Trim();
        if (text.StartsWith("{")) {
            using (var doc = JsonDocument.Parse(text)) foreach (var p in doc.RootElement.EnumerateObject())
                d[Key(p.Name)] = p.Value.ValueKind == JsonValueKind.String ? p.Value.GetString() ?? "" : p.Value.ToString();
        } else {
            text = text.Replace("\\n", "\n").Replace("\\r", "\r").Replace("\\\"", "\"").Replace("\\/", "/").Replace("\\\\", "\\");
            foreach (var line in text.Split('\n')) { int p = line.IndexOf('='); if (p < 0) p = line.IndexOf(':'); if (p > 0 && !d.ContainsKey(Key(line.Substring(0, p)))) d[Key(line.Substring(0, p))] = line.Substring(p + 1).Trim(); }
        }
        return d;
    }
    public static string Value(Dictionary<string, string> d, params string[] keys) { foreach (var k in keys) if (d.TryGetValue(Key(k), out var v)) return v; return ""; }
    public static bool ResolveTp(Alert m, out string failure) {
        failure = "";
        if (!m.tpRequired) { m.tp = 0; return true; }
        if (Positive(m.tp)) return true;
        double risk = (m.entry - m.sl) * m.direction;
        if (Positive(m.tpR) && Positive(m.entry) && Positive(m.sl) && risk > 0) { m.tp = m.entry + m.direction * risk * m.tpR; if (Positive(m.tp)) return true; }
        failure = "TP enabled/missing flag: supply positive tp, or tp_enabled=true with entry_price, sl and positive tp_r. Use tp_enabled=false for no TP."; return false;
    }
    // Human-readable entries: the confirmation line is intentionally not read.
    public static double DisplayNumber(string value) {
        string v = (value ?? "").Trim(); int end = 0, dots = 0, digits = 0;
        while (end < v.Length) { char c = v[end]; if (c >= '0' && c <= '9') digits++; else if (c == '.' && dots == 0) dots++; else break; end++; }
        if (digits == 0 || end < v.Length && v[end] != ' ' && v[end] != '\t' && v[end] != '(') return 0;
        return Number(v.Substring(0, end));
    }
    public static bool ParseDisplay(string text, bool auto, out Alert m, out string failure, out bool recognized) {
        m = new Alert(); failure = ""; recognized = false;
        string header = (text ?? "").Replace("\r", "").Split('\n').Select(x => x.Trim()).FirstOrDefault(x => x != "") ?? "";
        var parts = header.Replace("·", "|").Replace("•", "|").Replace(" - ", "|").Split('|');
        if (parts.Length != 3) return false;
        recognized = true; string action = Upper(parts[2]); while (action.Contains("  ")) action = action.Replace("  ", " ");
        if (new[] { "MARKET BUY", "BUY MARKET", "BUY LIMIT" }.Contains(action)) m.direction = 1;
        else if (new[] { "MARKET SELL", "SELL MARKET", "SELL LIMIT" }.Contains(action)) m.direction = -1;
        else { failure = "Unsupported formatted entry order type. Use MARKET BUY, MARKET SELL, BUY LIMIT or SELL LIMIT."; return false; }
        var d = Fields(text); m.isLimit = action == "BUY LIMIT" || action == "SELL LIMIT";
        m.symbol = parts[0].Trim(); m.model = "DISPLAY " + parts[1].Trim() + " " + action; m.reason = "FORMATTED_ENTRY";
        m.entry = DisplayNumber(Value(d, "entry", "entry_price")); m.originalEntry = m.entry;
        m.sl = DisplayNumber(Value(d, "sl", "stop_loss", "stoploss")); m.tp = DisplayNumber(Value(d, "tp", "take_profit", "takeprofit", "target"));
        m.id = Value(d, "id", "trade_id", "tradeid"); Ensure(m, auto);
        bool prices = Positive(m.entry) && Positive(m.sl) && Positive(m.tp);
        bool sides = prices && (m.direction == 1 ? m.sl < m.entry && m.tp > m.entry : m.sl > m.entry && m.tp < m.entry);
        m.valid = m.symbol != "" && parts[1].Trim() != "" && m.id != "" && sides;
        if (!m.valid) failure = "Formatted entry requires symbol, timeframe, positive Entry/SL/TP on correct sides, and ID (or automatic IDs enabled).";
        return m.valid;
    }

    public static bool Parse(string text, bool auto, out Alert m, out string failure) {
        m = new Alert(); failure = "";
        text = TelegramCodec.Normalize(text);
        Dictionary<string, string> d;
        try { d = Fields(text); } catch (JsonException) { failure = "Invalid JSON alert."; return false; }
        string ev = Upper(Value(d, "event")).Replace('-', '_');
        if (ev != "") {
            m.symbol = Value(d, "symbol", "pair", "ticker", "market");
            m.direction = Direction(Value(d, "side", "direction", "action")); m.id = Value(d, "id", "trade_id");
            m.model = Value(d, "model"); m.reason = Value(d, "reason", "hit_type", "status");
            m.entry = Number(Value(d, "entry_price", "entry", "price", "new_position_entry_price"));
            m.originalEntry = Number(Value(d, "original_entry", "original_entry_price"));
            m.sl = Number(Value(d, "sl", "stop_loss", "stoploss", "new_sl", "new_position_sl"));
            m.tp = Number(Value(d, "tp", "target", "take_profit", "takeprofit"));
            m.applyToAllSymbolSide = true; m.enterAnotherPosition = Boolean(Value(d, "enter_another_position", "add_position", "add_on"));
            m.newTradeId = AddId(m.symbol, Value(d, "new_trade_id", "new_position_trade_id"));
            m.newPositionEntry = Number(Value(d, "new_position_entry_price", "add_position_entry_price"));
            m.newPositionSl = Number(Value(d, "new_position_sl", "add_position_sl"));
            m.newPositionTp = Number(Value(d, "new_position_tp", "add_position_tp"));
            string flag = Upper(Value(d, "tp_enabled"));
            if (flag != "" && !new[] { "TRUE", "FALSE", "1", "0" }.Contains(flag)) { failure = "Invalid tp_enabled. Expected true or false."; return false; }
            m.tpRequired = flag != "FALSE" && flag != "0"; m.tpR = flag == "TRUE" || flag == "1" ? Number(Value(d, "tp_r")) : 0;
            if (m.originalEntry <= 0) m.originalEntry = m.entry;
            if (ev == "ENTRY") {
                Ensure(m, auto);
                if (m.symbol == "" || m.direction == 0 || !Positive(m.sl) || m.id == "") { failure = "ENTRY requires symbol, long/short side, positive SL and ID (or automatic IDs enabled)."; return false; }
                return m.valid = ResolveTp(m, out failure);
            }
            if (ev == "MOVE_SL" || ev == "SL_MOVED") { m.isMoveSl = true; if (m.sl <= 0) m.sl = m.newPositionSl; return m.valid = m.symbol != "" && m.direction != 0 && m.sl > 0; }
            if (ev == "SL_HIT") { m.isClose = true; if (m.reason == "") m.reason = "SL HIT"; else if (!Upper(m.reason).Contains("SL")) m.reason = "SL HIT " + m.reason; return m.valid = m.symbol != "" && (m.direction != 0 || m.id != ""); }
            if (new[] { "TP_HIT", "CLOSE", "CLOSE_FULL", "FULL_CLOSE" }.Contains(ev)) { m.isClose = true; if (m.reason == "") m.reason = ev.Replace('_', ' '); return m.valid = m.symbol != "" && (m.direction != 0 || m.id != ""); }
            failure = "Unsupported event: " + ev; return false;
        }
        bool displayOk = ParseDisplay(text, auto, out var display, out var displayFailure, out var displayRecognized);
        if (displayRecognized) { m = display; failure = displayFailure; return displayOk; }
        var lines = (text ?? "").Replace("\\n", "\n").Split('\n').Select(x => x.Trim()).Where(x => x != "").ToArray();
        if (lines.Length >= 4) {
            string[] prefixes = { "BUY ", "SELL ", "TP HIT ", "SL HIT ", "SL MOVED ", "SL ", "CLOSE FULL " };
            string prefix = prefixes.FirstOrDefault(x => Upper(lines[0]).StartsWith(x));
            if (prefix != null) {
                m.symbol = lines[0].Substring(prefix.Length).Trim(); m.direction = prefix == "BUY " ? 1 : prefix == "SELL " ? -1 : 0;
                m.isMoveSl = prefix == "SL MOVED "; m.isClose = m.direction == 0 && !m.isMoveSl;
                m.reason = prefix == "SL " ? "SL HIT" : prefix == "CLOSE FULL " ? "FULL CLOSE" : m.direction == 0 ? prefix.Trim() : "";
                foreach (var part in lines[1].Split('|')) {
                    var match = Regex.Match(part.Trim(), @"^(TP|SL)[ :=](.*)$", RegexOptions.IgnoreCase);
                    if (match.Success) { double v = Number(match.Groups[2].Value); if (v > 0) { if (Upper(match.Groups[1].Value) == "TP") m.tp = v; else m.sl = v; } }
                }
                m.model = lines[2];
                foreach (var l in lines.Skip(3)) { int p = l.IndexOf('='); if (p < 0) p = l.IndexOf(':'); if (p < 0) continue; if (Upper(l).StartsWith("ID")) m.id = l.Substring(p + 1).Trim(); else if (Upper(l).StartsWith("REASON")) m.reason = l.Substring(p + 1).Trim(); }
                Ensure(m, auto);
                return m.valid = m.symbol != "" && m.id != "" && (m.isClose || m.isMoveSl && m.sl > 0 || m.direction != 0 && m.sl > 0 && m.tp > 0);
            }
        }
        string side = Value(d, "side", "direction", "action", "type"); m.symbol = Value(d, "symbol", "pair", "ticker", "market");
        if (m.symbol == "" || side == "") return false;
        m.direction = Direction(side); m.id = Value(d, "id", "trade_id", "tradeid");
        m.entry = Number(Value(d, "entry", "entry_price", "price")); m.originalEntry = Number(Value(d, "original_entry", "original_entry_price"));
        m.sl = Number(Value(d, "sl", "stop_loss", "stoploss")); m.tp = Number(Value(d, "tp", "target", "take_profit", "takeprofit")); m.tvLot = Number(Value(d, "lot", "lots", "volume"));
        if (m.originalEntry <= 0) m.originalEntry = m.entry;
        m.isClose = new[] { "CLOSE", "EXIT", "CLOSE_FULL", "FULL_CLOSE" }.Contains(Upper(side)); m.isMoveSl = new[] { "MOVE_SL", "SL_MOVED" }.Contains(Upper(side)); Ensure(m, auto);
        return m.valid = m.symbol != "" && (m.isClose || m.id != "" && m.sl > 0 && (m.isMoveSl || m.direction != 0 && m.tp > 0));
    }
}
public static class PortMath {
    public static double RoundPrice(double price, double tick, int digits) => price <= 0 ? price : Math.Round(Math.Round(price / tick, MidpointRounding.AwayFromZero) * tick, digits, MidpointRounding.AwayFromZero);
    public static double Pip(string name, double fx, double jpy, double xaujpy, double xau, double xag, double exotic) {
        var s = SignalCodec.Core(name); if (s == "XAUJPY") return xaujpy; if (s.EndsWith("JPY")) return jpy; if (s.Contains("XAU")) return xau; if (s.Contains("XAG")) return xag; return s.Length == 6 ? fx : exotic;
    }
    // XAUJPY is gold for buffer selection; its own configured pip unit is resolved separately.
    public static double SlBufferPips(string name, string baseAsset, double fxJpy, double xau) => SignalCodec.Upper(baseAsset) == "XAU" || SignalCodec.Core(name).Contains("XAU") ? xau : fxJpy;
    public static double BufferedSl(double sl, int dir, double pip, bool enabled, double amount) => sl - dir * (enabled ? Math.Max(0, amount) * pip : 0);
    public static double NormalizeDown(double lots, double min, double max, double step) {
        if (!SignalCodec.Positive(lots) || lots < min) return 0; if (max > 0) lots = Math.Min(lots, max);
        return Math.Round(min + Math.Floor((lots - min + 1e-10) / step) * step, 8);
    }
    public static double Size(EaLotMode mode, bool fromTv, double tvLot, double targetPip, double fixedLots, double riskMoney,
        double priceRiskPerLot, double commissionPerLot, double pipValuePerLot, double min, double max, double step, int headroom, double tolerance) {
        bool pipMode = mode == EaLotMode.MoneyPerPip && !(fromTv && tvLot > 0);
        double requested;
        if (!pipMode && riskMoney <= 0) return 0;
        if (fromTv && tvLot > 0) requested = tvLot;
        else if (mode == EaLotMode.Fixed) requested = Math.Max(0, fixedLots);
        else if (pipMode) { if (!SignalCodec.Positive(targetPip) || !SignalCodec.Positive(pipValuePerLot)) return 0; requested = targetPip / pipValuePerLot; }
        else { if (!SignalCodec.Positive(priceRiskPerLot) || commissionPerLot < 0) return 0; requested = riskMoney / (priceRiskPerLot + commissionPerLot); }
        double lots = NormalizeDown(requested, min, max, step);
        if (pipMode) return lots;
        for (int i = 0; i < Math.Max(0, headroom); i++) lots = NormalizeDown(lots - step, min, max, step);
        if (commissionPerLot < 0) return 0;
        while (lots >= min) {
            if ((priceRiskPerLot + commissionPerLot) * lots <= riskMoney + Math.Max(0, tolerance)) return lots;
            lots = NormalizeDown(lots - step, min, max, step);
        }
        return 0;
    }
    public static double PriceR(int direction, double entry, double riskSl, double exit) => Math.Abs(entry - riskSl) > 0 ? direction * (exit - entry) / Math.Abs(entry - riskSl) : 0;
}
public sealed class Track {
    public string Id = "", Label = "", Symbol = "", CloseReason = "", Dedupe = "";
    public int PositionId, Direction, OrderId;
    public bool Pending;
    public double Entry, OriginalEntry, TvSl, RiskSl, Tp, RiskBudget, OriginalUnits;
    public DateTime OpenedAt, LastReportAttempt;
    public bool Active = true;
}
public sealed class Retry {
    public string Text = "", Symbol = "", Action = "", Reason = "";
    public DateTime QueuedAt, NextTry;
    public int Attempts;
    public string CloudContext = "";
}
readonly List<Track> _tracks = new List<Track>();
readonly List<Retry> _retries = new List<Retry>();
readonly HashSet<string> _processed = new HashSet<string>();
readonly HashSet<string> _reported = new HashSet<string>();
readonly JsonSerializerOptions _json = new JsonSerializerOptions { IncludeFields = true };
bool _ready;
long _offset;
DateTime _lastHeartbeat, _lastPositions, _nextPoll;
string _failure = "";
bool _busy, _stopping, _stateLoaded;
static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
string OwnPrefix => "WQ" + InpMagicNumber.ToString(Inv) + "_";
string StateKey => "WaqaarTV.v1.021." + Account.Number.ToString(Inv) + "." + InpMagicNumber.ToString(Inv);
DateTime Now => Server.TimeInUtc;
bool Own(Position p) => p.Label != null && p.Label.StartsWith(OwnPrefix, StringComparison.Ordinal);
static bool Pos(double x) => SignalCodec.Positive(x);
static string F(double x, int digits = 4) => x.ToString("F" + digits, Inv);
static string Iso(DateTime dt) => DateTime.SpecifyKind(dt, DateTimeKind.Utc).ToString("yyyy-MM-ddTHH:mm:ssZ", Inv);
static uint Hash(string text) { uint h = 2166136261; unchecked { foreach (char c in text ?? "") { h ^= c; h *= 16777619; } } return h; }
string Label(string id) => OwnPrefix + "TV" + Hash(id).ToString(Inv);
void Log(string text) => Print(text);
bool Fail(string text) { _failure = text; return false; }
string SanitizedSymbol(string name) {
    string s = SignalCodec.Core(name), pre = SignalCodec.Upper(InpBrokerSymbolPrefix), suf = SignalCodec.Upper(InpBrokerSymbolSuffix);
    if (pre != "" && s.StartsWith(pre)) s = s.Substring(pre.Length);
    if (suf != "" && s.EndsWith(suf)) s = s.Substring(0, s.Length - suf.Length);
    return s;
}
Symbol ResolveSymbol(string name) {
    string core = SignalCodec.Core(name); if (core == "") return null;
    string[] names = { core, InpBrokerSymbolPrefix + core + InpBrokerSymbolSuffix, core + InpBrokerSymbolSuffix, InpBrokerSymbolPrefix + core, core + ".r", core + ".raw", core + ".RAW" };
    foreach (string n in names) if (Symbols.Exists(n)) return Symbols.GetSymbol(n);
    foreach (string n in Symbols) if (SignalCodec.Core(n) == core) return Symbols.GetSymbol(n);
    return null;
}
double Pip(Symbol s) => PortMath.Pip(SanitizedSymbol(s.Name), InpFxPipSize, InpJpyPipSize, InpXauJpyPipSize, InpXauPipSize, InpXagPipSize, InpExoticPipSize);
double ReportPip(Symbol s) {
    string b = s.BaseAsset.Name.ToUpperInvariant(), q = s.QuoteAsset.Name.ToUpperInvariant(), n = SignalCodec.Core(s.Name);
    if (b == "XAU" && q == "JPY" || n.Contains("XAUJPY")) return InpXauJpyPipSize;
    if (b == "XAU" || n.Contains("XAU")) return InpXauPipSize;
    if (b == "XAG" || n.Contains("XAG")) return InpXagPipSize;
    if (q == "JPY") return InpJpyPipSize;
    if (b.Length == 3 && q.Length == 3) return InpFxPipSize;
    return Pip(s);
}
double Price(Symbol s, double price) => PortMath.RoundPrice(price, s.TickSize > 0 ? s.TickSize : Math.Pow(10, -s.Digits), s.Digits);
double EmergencySlBufferPipsForSymbol(Symbol s) => PortMath.SlBufferPips(SanitizedSymbol(s.Name), s.BaseAsset.Name, InpEmergencySlBufferPipsFxJpy, InpEmergencySlBufferPipsXau);
// The metadata-aware pip resolver handles XAUJPY and broker suffixes before ordinary JPY.
double BrokerSl(Symbol s, int dir, double sl) => Price(s, PortMath.BufferedSl(sl, dir, ReportPip(s), InpUseEmergencySlBuffer, EmergencySlBufferPipsForSymbol(s)));
double ConvertMoney(double amount, string from, string to) {
    if (amount == 0 || SignalCodec.Upper(from) == SignalCodec.Upper(to)) return amount;
    double result = AssetConverter.Convert(amount, from, to);
    if (!double.IsFinite(result) || amount > 0 && result <= 0) throw new InvalidOperationException("Currency conversion failed: " + from + " to " + to);
    return result;
}
double RiskPerLot(Symbol s, double entry, double sl) => Math.Abs(ConvertMoney(Math.Abs(entry - sl) * s.LotSize, s.QuoteAsset.Name, Account.Asset.Name));
double PipValuePerLot(Symbol s) => Math.Abs(ConvertMoney(Pip(s) * s.LotSize, s.QuoteAsset.Name, Account.Asset.Name));
double CommissionPerLot(Symbol s, double entry) {
    if (!InpIncludeCommission) return 0;
    double sides = InpCommissionAssumeRoundTurn ? 2 : 1;
    if (InpCommissionRiskModel == CommissionRiskModel.FixedPerLot) return ConvertMoney(Math.Max(0, InpCommissionPerLotPerSide) * sides, InpCommissionCurrency, Account.Asset.Name);
    double notional;
    try { notional = ConvertMoney(s.LotSize, s.BaseAsset.Name, "USD"); }
    catch { notional = ConvertMoney(s.LotSize * entry, s.QuoteAsset.Name, "USD"); }
    return ConvertMoney(notional / 100000 * Math.Max(0, InpCommissionUsdPer100kPerSide) * sides, "USD", Account.Asset.Name);
}
double Size(Symbol s, Alert m, double entry, double sl) {
    bool pipMode = InpLotMode == EaLotMode.MoneyPerPip && !(InpLotSource == LotSourceMode.FromTv && m.tvLot > 0);
    double perLot = RiskPerLot(s, entry, sl), pipValue = pipMode ? PipValuePerLot(s) : 0, commission = pipMode ? 0 : CommissionPerLot(s, entry);
    double min = s.VolumeInUnitsToQuantity(s.VolumeInUnitsMin), max = s.VolumeInUnitsToQuantity(s.VolumeInUnitsMax), step = s.VolumeInUnitsToQuantity(s.VolumeInUnitsStep);
    double lots = PortMath.Size(InpLotMode, InpLotSource == LotSourceMode.FromTv, m.tvLot, InpMoneyPerPip, InpFixedLot, InpRiskMoney, perLot, commission, pipValue, min, max, step, InpRiskHeadroomVolumeSteps, InpRiskCapToleranceMoney);
    if (!Pos(lots)) { Fail(pipMode ? "Money-per-pip amount invalid or below broker minimum volume." : "Lot sizing failed: Risk Money invalid or broker minimum exceeds risk cap (including commission)."); return 0; }
    if (pipMode) Log("cTrader pip sizing " + s.Name + " target=" + F(InpMoneyPerPip) + " " + Account.Asset.Name + "/pip achieved=" + F(pipValue * lots) + " lots=" + F(lots) + " SLpips=" + F(Math.Abs(entry - sl) / Pip(s), 2) + " estimatedSLBeforeCosts=" + F(perLot * lots, 2) + " (Risk Money cap does not apply)");
    if (InpPrintDebug) Log("Sizing " + s.Name + " lots=" + F(lots) + " estimated risk with configured commission=" + F((perLot + commission) * lots, 2));
    return s.NormalizeVolumeInUnits(s.QuantityToVolumeInUnits(lots), RoundingMode.Down);
}
public sealed class TelegramUpdate {
    public long Id, ChatId;
    public string Kind = "", Text = "";
    public bool Supported;
}
public static class TelegramCodec {
    public static string Normalize(string text) => (text ?? "").Replace('\u2219', '\u00B7').Replace('\u22C5', '\u00B7').Replace('\u2027', '\u00B7').Replace('\u00A0', ' ').Replace('\u2007', ' ').Replace('\u2009', ' ').Replace('\u202F', ' ').Replace("\uFEFF", "");
    public static bool Decode(string body, out List<TelegramUpdate> updates, out string failure) {
        updates = new List<TelegramUpdate>(); failure = "";
        try {
            using (var doc = JsonDocument.Parse(body)) {
                var root = doc.RootElement;
                if (!root.TryGetProperty("ok", out var ok) || ok.ValueKind != JsonValueKind.True) {
                    string reason = root.TryGetProperty("description", out var d) && d.ValueKind == JsonValueKind.String ? d.GetString() : "Invalid API response";
                    failure = "Telegram API: " + reason; return false;
                }
                if (!root.TryGetProperty("result", out var result) || result.ValueKind != JsonValueKind.Array) { failure = "Telegram returned malformed update list."; return false; }
                foreach (var u in result.EnumerateArray()) {
                    if (!u.TryGetProperty("update_id", out var id) || !id.TryGetInt64(out long updateId)) continue;
                    var item = new TelegramUpdate { Id = updateId };
                    JsonElement message;
                    if (u.TryGetProperty("message", out message)) item.Kind = "message";
                    else if (u.TryGetProperty("channel_post", out message)) item.Kind = "channel_post";
                    if (item.Kind != "" && message.ValueKind == JsonValueKind.Object && message.TryGetProperty("chat", out var chat) && chat.TryGetProperty("id", out var chatId) && chatId.TryGetInt64(out var numericChat)) {
                        item.ChatId = numericChat; item.Supported = true;
                        if (message.TryGetProperty("text", out var text) && text.ValueKind == JsonValueKind.String) item.Text = text.GetString() ?? "";
                    }
                    updates.Add(item);
                }
                return true;
            }
        } catch (Exception e) when (e is JsonException || e is InvalidOperationException) { failure = "Telegram returned malformed JSON."; return false; }
    }
}
string _readerLastDiagnostic = "";
DateTime _readerLastDiagnosticAt;
void ReaderDiagnostic(string message) {
    string token = (InpReaderBotToken ?? "").Trim(); if (token != "") message = message.Replace(token, "[redacted]");
    if (_readerLastDiagnostic != message || (DateTime.UtcNow - _readerLastDiagnosticAt).TotalSeconds >= 60) { Log(message); _readerLastDiagnostic = message; _readerLastDiagnosticAt = DateTime.UtcNow; }
}

Dictionary<string, object> Common(bool weekly = false) => new Dictionary<string, object> {
    // The weekly source string is deliberately retained for the existing dashboard contract.
    ["source"] = weekly ? "Liquidity Grab PRL MT5 EA" : "TV Copier V1 Telegram cTrader cBot",
    ["account"] = Account.Number.ToString(Inv), ["broker"] = "cTrader", ["lot_mode"] = InpLotMode == EaLotMode.MoneyPerPip ? "pip" : InpLotMode == EaLotMode.Fixed ? "fixed" : "risk"
};
bool Dashboard(string endpoint, Dictionary<string, object> data) {
    if (!InpDashboardEnabled || string.IsNullOrWhiteSpace(InpDashboardBaseUrl)) return true;
    return CloudDashboard(endpoint, JsonSerializer.Serialize(data));
}

void Heartbeat() {
    var d = Common(); d["terminal_status"] = "connected"; d["trading_allowed"] = !_stopping; d["balance"] = Account.Balance; d["equity"] = Account.Equity; d["margin"] = Account.Margin; d["free_margin"] = Account.FreeMargin;
    Dashboard("/api/heartbeat", d);
}
void SendPositions() { var d = Common(); d["open_count"] = Positions.Count(Own); d["pending_count"] = PendingOrders.Count(o => Own(o)); Dashboard("/api/positions", d); }
void Audit(string eventType, Alert m, string symbol, string status, string message) {
    var d = Common(); d["event_type"] = eventType; d["trade_id"] = m.id; d["symbol"] = SignalCodec.Core(symbol); d["action"] = m.direction == 1 ? "BUY" : m.direction == -1 ? "SELL" : "CLOSE " + m.reason;
    d["status"] = status; d["retcode"] = "0"; d["message"] = message; Dashboard("/api/trade", d);
}
void SendEntry(Track t, Position p, string raw) {
    var d = Common(); var s = Symbols.GetSymbol(t.Symbol);
    d["trade_id"] = t.Id; d["symbol"] = SignalCodec.Core(t.Symbol); d["action"] = t.Direction == 1 ? "BUY" : "SELL";
    d["lot"] = F(s.VolumeInUnitsToQuantity(p.VolumeInUnits)); d["entry"] = F(t.Entry, s.Digits); d["sl"] = F(t.RiskSl, s.Digits); d["tp"] = t.Tp > 0 ? F(t.Tp, s.Digits) : "0"; d["raw"] = raw;
    Dashboard("/api/signal", d); Heartbeat(); SendPositions();
}
string ResultText(string message, double profit) {
    string u = SignalCodec.Upper(message);
    if (u.Contains("SL HIT")) return "SL"; if (u.Contains("TP HIT")) return "TP";
    if (u.Contains("BLOCK")) return "BLOCK"; if (u.Contains("MANUAL")) return "MANUAL";
    if (u.Contains("BROKER CLOSED")) return profit >= 0 ? "BROKER +" : "BROKER -";
    return string.IsNullOrWhiteSpace(message) ? "CLOSE" : message;
}
bool ReportClose(Track t) {
    if (!t.Active || t.Pending || Positions.Any(p => Own(p) && p.Id == t.PositionId)) return false;
    var closed = History.FindByPositionId(t.PositionId).GroupBy(h => h.ClosingDealId).Select(g => g.First()).ToArray();
    if (closed.Length == 0) return false;
    double volume = closed.Sum(h => h.VolumeInUnits); var s = Symbols.GetSymbol(t.Symbol);
    if (!Pos(volume) || volume + s.VolumeInUnitsStep * .001 < t.OriginalUnits) return false;
    double entry = closed.Sum(h => h.EntryPrice * h.VolumeInUnits) / volume, exit = closed.Sum(h => h.ClosingPrice * h.VolumeInUnits) / volume;
    double profit = closed.Sum(h => h.NetProfit); DateTime end = closed.Max(h => h.ClosingTime), start = t.OpenedAt != default ? t.OpenedAt : closed.Min(h => h.EntryTime);
    string result = ResultText(t.CloseReason == "" ? "BROKER CLOSED" : t.CloseReason, profit);
    string key = t.Id + "|" + result + "|" + Iso(end);
    if (_reported.Contains(key)) { t.Active = false; SaveState(); return true; }
    double r = Pos(t.RiskSl) && Math.Abs(t.Entry - t.RiskSl) > 0 ? PortMath.PriceR(t.Direction, t.Entry, t.RiskSl, exit) : profit / (t.RiskBudget > 0 ? t.RiskBudget : Math.Max(1e-12, InpRiskMoney));
    double pip = ReportPip(s); bool pipAvailable = Pos(pip) && Pos(entry) && Pos(exit) && Math.Abs(volume - t.OriginalUnits) < s.VolumeInUnitsStep * .001 && closed.All(h => (h.TradeType == TradeType.Buy ? 1 : -1) == t.Direction);
    var d = Common(true);
    d["event_type"] = "close"; d["trade_id"] = t.Id; d["symbol"] = SignalCodec.Core(t.Symbol); d["action"] = "LIVE " + result; d["status"] = "closed"; d["retcode"] = "0"; d["message"] = "LIVE " + result + " " + F(r, 2) + "R";
    d["r"] = r; d["profit"] = profit; d["pip_result_available"] = pipAvailable;
    if (pipAvailable) { d["entry_fill_price"] = entry; d["close_fill_price"] = exit; d["pip_size"] = pip; d["pips"] = (exit - entry) * t.Direction / pip; d["pip_side"] = t.Direction == 1 ? "BUY" : "SELL"; }
    d["opened_at"] = Iso(start); d["closed_at"] = Iso(end); d["dedupe_key"] = key; d["full_report"] = true; d["report_mode"] = "LIVE";
    d["week_start"] = start.Date.AddDays(-(int)start.DayOfWeek).ToString("yyyy-MM-dd", Inv); d["entry_time"] = start.ToString("yyyy.MM.dd HH:mm", Inv); d["exit_time"] = end.ToString("yyyy.MM.dd HH:mm", Inv);
    d["side"] = t.Direction == 1 ? "BUY" : "SELL"; d["entry"] = F(t.Entry, s.Digits); d["sl"] = F(t.RiskSl, s.Digits); d["tp"] = t.Tp > 0 ? F(t.Tp, s.Digits) : "0";
    d["sl_pips"] = Math.Abs(t.Entry - t.RiskSl) / Pip(s); d["result"] = result; d["broker_position_id"] = t.PositionId;
    Log("WEEKLY FULL REPORT POST -> id=" + t.Id + " result=" + result + " R=" + F(r));
    bool posted = Dashboard("/api/trade", d); Log("WEEKLY FULL REPORT RELAY QUEUE <- " + (posted ? "DURABLY QUEUED" : "WAITING FOR ACK") + " id=" + t.Id);
    if (posted) { _reported.Add(key); t.Dedupe = key; t.Active = false; SaveState(); Heartbeat(); SendPositions(); }
    return posted;
}
void ScanCloses(bool force = false) {
    ReconcileLimits();
    foreach (var t in _tracks.Where(x => x.Active && !x.Pending).ToArray()) {
        if (Positions.Any(p => Own(p) && p.Id == t.PositionId)) { t.LastReportAttempt = default; continue; }
        if (!force && t.LastReportAttempt != default && (Now - t.LastReportAttempt).TotalSeconds < 60) continue;
        t.LastReportAttempt = Now;
        if (!ReportClose(t)) SaveState();
    }
}
bool Own(PendingOrder p) => p.Label != null && p.Label.StartsWith(OwnPrefix, StringComparison.Ordinal);
void PromoteLimit(Track t, Position p) {
    bool first = t.Pending;
    t.Pending = false; t.PositionId = p.Id; t.Entry = t.OriginalEntry = p.EntryPrice; t.OpenedAt = p.EntryTime; t.OriginalUnits = p.VolumeInUnits + History.FindByPositionId(p.Id).Sum(h => h.VolumeInUnits);
    if (!PendingOrders.Any(o => Own(o) && o.Id == t.OrderId)) t.OrderId = 0;
    SaveState();
    if (first) { Log("LIMIT FILLED -> id=" + t.Id + " symbol=" + t.Symbol); SendEntry(t, p, "Pending limit filled at broker"); }
}
void ReconcileLimits() {
    foreach (var t in _tracks.Where(t => t.Active && (t.Pending || t.OrderId > 0)).ToArray()) {
        var live = Positions.LastOrDefault(p => Own(p) && p.Label == t.Label && p.SymbolName == t.Symbol);
        if (live != null) { PromoteLimit(t, live); continue; }
        if (PendingOrders.Any(o => Own(o) && o.Id == t.OrderId)) continue;
        var order = HistoricalOrders.FirstOrDefault(o => o.Id == t.OrderId && o.Label == t.Label && o.SymbolName == t.Symbol);
        if (order != null && !order.PositionId.HasValue && (order.Status == HistoricalOrderStatus.Cancelled || order.Status == HistoricalOrderStatus.Expired || order.Status == HistoricalOrderStatus.Error)) {
            t.Active = false; t.OrderId = 0; SaveState(); continue;
        }
        var latest = order != null && order.PositionId.HasValue ? History.FindByPositionId(order.PositionId.Value).OrderByDescending(h => h.ClosingTime).FirstOrDefault()
            : History.Where(h => h.Label == t.Label && h.SymbolName == t.Symbol).OrderByDescending(h => h.ClosingTime).FirstOrDefault();
        if (latest == null) continue; // No invented close while broker history is unavailable.
        var fills = History.FindByPositionId(latest.PositionId);
        double volume = fills.Sum(h => h.VolumeInUnits); if (!Pos(volume)) continue;
        bool first = t.Pending;
        t.Pending = false; t.OrderId = 0; t.PositionId = latest.PositionId;
        t.Entry = t.OriginalEntry = fills.Sum(h => h.EntryPrice * h.VolumeInUnits) / volume;
        t.OpenedAt = fills.Min(h => h.EntryTime); t.OriginalUnits = volume; SaveState();
        if (first) {
            var s = Symbols.GetSymbol(t.Symbol); var d = Common();
            d["trade_id"] = t.Id; d["symbol"] = SignalCodec.Core(t.Symbol); d["action"] = t.Direction == 1 ? "BUY" : "SELL";
            d["lot"] = F(s.VolumeInUnitsToQuantity(volume)); d["entry"] = F(t.Entry, s.Digits); d["sl"] = F(t.RiskSl, s.Digits); d["tp"] = t.Tp > 0 ? F(t.Tp, s.Digits) : "0"; d["raw"] = "Pending limit filled at broker";
            Dashboard("/api/signal", d);
        }
    }
}
void OnPendingFilled(PendingOrderFilledEventArgs e) {
    if (!Own(e.PendingOrder)) return;
    var t = _tracks.LastOrDefault(t => t.Active && t.OrderId == e.PendingOrder.Id);
    if (t != null) PromoteLimit(t, e.Position);
}
void OnPendingCancelled(PendingOrderCancelledEventArgs e) {
    if (!Own(e.PendingOrder)) return;
    foreach (var t in _tracks.Where(t => t.Active && t.OrderId == e.PendingOrder.Id)) { t.OrderId = 0; if (t.Pending) t.Active = false; }
    SaveState();
}
bool CancelPending(string id, string symbol, int direction, out int cancelled) {
    cancelled = 0; bool ok = true;
    foreach (var o in PendingOrders.Where(o => Own(o)).ToArray()) {
        int dir = o.TradeType == TradeType.Buy ? 1 : -1;
        if (id != "" ? o.Label != Label(id) : o.SymbolName != symbol || direction != 0 && direction != dir) continue;
        var result = CancelPendingOrder(o);
        if (!result.IsSuccessful) { Fail("Pending order cancellation failed: " + result.Error); ok = false; continue; }
        cancelled++;
        foreach (var t in _tracks.Where(t => t.Active && t.OrderId == o.Id)) { t.OrderId = 0; if (t.Pending) t.Active = false; }
    }
    if (cancelled > 0) SaveState();
    return ok;
}
bool ExecuteLimit(Alert m, string raw) {
    var s = ResolveSymbol(m.symbol); if (s == null) return Fail("Cannot find cTrader symbol for " + m.symbol);
    if (m.direction != 1 && m.direction != -1) return Fail("Invalid limit direction.");
    string label = Label(m.id);
    if (InpRejectDuplicateId && (_processed.Contains(m.id) || History.Any(h => h.Label == label) || HistoricalOrders.Any(o => o.Label == label) || Positions.Any(p => Own(p) && p.Label == label) || PendingOrders.Any(o => Own(o) && o.Label == label))) return Fail("Duplicate trade ID already processed: " + m.id);
    var positions = Positions.Where(p => Own(p) && p.SymbolName == s.Name).ToArray();
    bool pending = PendingOrders.Any(o => Own(o) && o.SymbolName == s.Name);
    if (InpSkipNewSignalIfSymbolAlreadyOpen && (positions.Length > 0 || pending)) return Fail("Skipped new signal because symbol has open/pending cBot trades.");
    if (InpCloseExistingSymbolOnNewSignal) {
        if (!CancelPending("", s.Name, 0, out _)) return false;
        foreach (var p in positions) { var close = ClosePosition(p); if (!close.IsSuccessful) return Fail("Existing position close failed: " + close.Error); }
    }
    double entry = Price(s, m.entry), tvSl = Price(s, m.sl), sl = BrokerSl(s, m.direction, tvSl);
    if (!Pos(entry) || !Pos(tvSl) || !Pos(sl)) return Fail("Limit entry/SL must be positive.");
    if (!SignalCodec.ResolveTp(m, out var failure)) return Fail(failure);
    double tp = m.tp > 0 ? Price(s, m.tp) : 0;
    double market = m.direction == 1 ? s.Ask : s.Bid;
    if (!Pos(market)) return Fail("No live tick for " + s.Name);
    if (!(m.direction == 1 ? entry < market : entry > market)) return Fail("Limit entry is already at/past market. Limit is rejected; never converted to market.");
    if (!(m.direction == 1 ? tvSl < entry && (tp == 0 || tp > entry) : tvSl > entry && (tp == 0 || tp < entry))) return Fail("Limit SL/TP is not on correct side of entry.");
    double units = Size(s, m, entry, sl); if (!Pos(units)) return false;
    // Absolute protections, no expiry. The London confirmation time is never consulted.
    var result = PlaceLimitOrder(m.direction == 1 ? TradeType.Buy : TradeType.Sell, s.Name, units, entry, label, sl, tp > 0 ? tp : (double?)null, ProtectionType.Absolute, null, "TV " + m.id, false);
    if (!result.IsSuccessful || result.PendingOrder == null) return Fail("cTrader limit order failed: " + result.Error);
    _processed.Add(m.id);
    _tracks.Add(new Track { Id = m.id, Label = label, Symbol = s.Name, Pending = true, OrderId = result.PendingOrder.Id, Direction = m.direction, Entry = entry, OriginalEntry = entry, TvSl = m.sl, RiskSl = sl, Tp = tp, RiskBudget = InpRiskMoney, OriginalUnits = units, OpenedAt = Now });
    SaveState(); Audit("order", m, s.Name, "pending", "cTrader limit order placed"); ReconcileLimits(); SendPositions();
    return true;
}

bool ExecuteEntry(Alert m, string raw) {
    var s = ResolveSymbol(m.symbol); if (s == null) return Fail("Cannot find cTrader symbol for " + m.symbol);
    if (m.direction != 1 && m.direction != -1) return Fail("Invalid trade direction.");
    string label = Label(m.id);
    if (InpRejectDuplicateId && (_processed.Contains(m.id) || History.Any(h => h.Label == label) || HistoricalOrders.Any(o => o.Label == label) || Positions.Any(p => Own(p) && p.SymbolName == s.Name && p.Label == label) || PendingOrders.Any(o => Own(o) && o.SymbolName == s.Name && o.Label == label))) return Fail("Duplicate trade ID already processed: " + m.id);
    var existing = Positions.Where(p => Own(p) && p.SymbolName == s.Name).ToArray();
    if ((existing.Length > 0 || PendingOrders.Any(o => Own(o) && o.SymbolName == s.Name)) && InpSkipNewSignalIfSymbolAlreadyOpen) return Fail("Skipped new signal because symbol already has an open cBot position: " + s.Name);
    if (InpCloseExistingSymbolOnNewSignal && !CancelPending("", s.Name, 0, out _)) return false;
    if (InpCloseExistingSymbolOnNewSignal) foreach (var p in existing) { var close = ClosePosition(p); if (!close.IsSuccessful) return Fail("Existing position close failed: " + close.Error); }
    double live = m.direction == 1 ? s.Ask : s.Bid; if (!Pos(live)) live = m.entry;
    if (!Pos(live)) return Fail("No live tick for " + s.Name);
    if (m.entry <= 0) m.entry = live; if (m.originalEntry <= 0) m.originalEntry = live;
    if (!Pos(m.sl)) return Fail("Positive SL required.");
    if (!SignalCodec.ResolveTp(m, out var tpFailure)) return Fail(tpFailure);
    double tvSl = Price(s, m.sl), sl = BrokerSl(s, m.direction, tvSl), tp = m.tp > 0 ? Price(s, m.tp) : 0;
    if (!(m.direction == 1 ? tvSl < live : tvSl > live) || !Pos(sl)) return Fail("TV SL is already at/past live entry, or buffered SL is invalid. symbol=" + s.Name);
    if (tp != 0 && !(m.direction == 1 ? tp > live : tp < live)) return Fail("Live market entry is already at/beyond the signal TP. symbol=" + s.Name);
    double units;
    try { units = Size(s, m, live, sl); } catch (Exception e) { return Fail("Sizing/currency conversion failed: " + e.Message); }
    if (!Pos(units)) return false;
    // Protect the order at placement. Then pin protections to the signal's absolute prices.
    // cTrader API distances use native Symbol.PipSize, NOT our configured XAU/FX pip unit.
    double slNativePips = Math.Abs(live - sl) / s.PipSize;
    double? tpNativePips = tp > 0 ? Math.Abs(live - tp) / s.PipSize : (double?)null;
    // Ordinary market execution: no requested-price range or slippage cap.
    var result = ExecuteMarketOrder(m.direction == 1 ? TradeType.Buy : TradeType.Sell, s.Name, units, label, slNativePips, tpNativePips, "TV " + m.id, false);
    if (!result.IsSuccessful) { Fail("cTrader market order failed: " + result.Error); Audit("order", m, s.Name, "failed", _failure); return false; }
    var pnew = result.Position;
    var t = new Track { Id = m.id, Label = label, Symbol = s.Name, PositionId = pnew.Id, Direction = m.direction, Entry = pnew.EntryPrice, OriginalEntry = pnew.EntryPrice, TvSl = m.sl, RiskSl = sl, Tp = tp, RiskBudget = InpRiskMoney, OriginalUnits = pnew.VolumeInUnits, OpenedAt = pnew.EntryTime };
    _processed.Add(m.id); _tracks.Add(t); SaveState();
    var protection = ModifyPosition(pnew, sl, tp > 0 ? tp : (double?)null, ProtectionType.Absolute);
    SendEntry(t, pnew, raw);
    if (!protection.IsSuccessful) {
        // A filled order must never be replayed just because protection adjustment failed.
        t.CloseReason = "Protection adjustment failed"; SaveState();
        var close = ClosePosition(pnew);
        Fail("Order filled but exact absolute SL/TP adjustment failed: " + protection.Error + (close.IsSuccessful ? ". Position closed immediately." : ". Emergency close also failed: " + close.Error + ". Check the still-open protected position."));
        Log(_failure); Audit("order", m, s.Name, "failed", _failure); return false;
    }
    Audit("order", m, s.Name, "placed", "cTrader market order placed");
    if (InpPrintDebug) Log("Opened " + s.Name + " id=" + m.id + " units=" + F(units) + " SL=" + F(sl, s.Digits) + " TP=" + F(tp, s.Digits));
    return true;
}
bool MoveSl(Alert m) {
    if (!Pos(m.sl)) return Fail("MOVE_SL requires positive SL price.");
    var s = ResolveSymbol(m.symbol); bool bySide = m.applyToAllSymbolSide || m.id == "";
    if (bySide && (s == null || m.direction == 0)) return Fail("MOVE_SL by symbol+side requires valid symbol and side.");
    bool moved = false;
    foreach (var p in Positions.Where(Own).ToArray()) {
        int dir = p.TradeType == TradeType.Buy ? 1 : -1;
        bool match = bySide ? s != null && p.SymbolName == s.Name && dir == m.direction : p.Label == Label(m.id);
        if (!match) continue;
        var ps = Symbols.GetSymbol(p.SymbolName); double sl = BrokerSl(ps, dir, Price(ps, m.sl));
        if (p.StopLoss.HasValue && Math.Abs(p.StopLoss.Value - sl) <= Math.Max(Math.Pow(10, -ps.Digits), ps.TickSize) * .5) { moved = true; continue; }
        if (!(dir == 1 ? sl < ps.Bid : sl > ps.Ask)) { Fail("MOVE_SL price is no longer on valid side of market."); continue; }
        var result = ModifyPosition(p, sl, p.TakeProfit, ProtectionType.Absolute);
        if (!result.IsSuccessful) { Fail("Position SL/TP modify failed: " + result.Error); continue; }
        var t = _tracks.LastOrDefault(x => x.Active && x.PositionId == p.Id); if (t != null) { t.TvSl = Price(ps, m.sl); SaveState(); }
        moved = true;
    }
    if (!moved && _failure == "") Fail("No matching open cTrader position found for MOVE_SL id=" + m.id + " symbol=" + m.symbol);
    // No trade-event dashboard posts for an SL change.
    return moved;
}
bool AddOn(Alert m, string raw) {
    var a = new Alert { symbol = m.symbol, direction = m.direction, entry = m.newPositionEntry, originalEntry = m.newPositionEntry, sl = m.newPositionSl > 0 ? m.newPositionSl : m.sl,
        tp = m.newPositionTp > 0 ? m.newPositionTp : m.tp, tpRequired = m.tpRequired, tpR = m.tpR, id = m.newTradeId, reason = "MOVE_SL_ADD_ON", model = m.model };
    if (!Pos(a.sl)) return Fail("MOVE_SL add-on requires valid new position SL.");
    if (!SignalCodec.ResolveTp(a, out var failure)) return Fail(failure);
    if (a.id == "" && InpAutoGenerateMissingTradeId) a.id = SignalCodec.AutoId(a.symbol, a.direction);
    return ExecuteEntry(a, raw);
}
bool CloseMatching(Alert m) {
    var s = ResolveSymbol(m.symbol); string label = m.id == "" ? "" : Label(m.id);
    if (!CancelPending(m.id, s?.Name ?? "", m.direction, out int cancelled)) return false;
    var tracks = _tracks.Where(t => t.Active && (m.id != "" ? t.Id == m.id : (s != null && t.Symbol == s.Name || SignalCodec.Core(t.Symbol) == SignalCodec.Core(m.symbol)) && (m.direction == 0 || t.Direction == m.direction))).ToArray();
    foreach (var t in tracks) { t.CloseReason = m.reason; t.LastReportAttempt = default; } SaveState();
    bool any = cancelled > 0;
    foreach (var p in Positions.Where(Own).ToArray()) {
        int dir = p.TradeType == TradeType.Buy ? 1 : -1;
        bool match = label != "" ? p.Label == label : s != null && p.SymbolName == s.Name && (m.direction == 0 || dir == m.direction);
        if (!match) continue;
        var result = ClosePosition(p);
        if (!result.IsSuccessful) { Fail("cTrader position close failed: " + result.Error); Audit("close", m, p.SymbolName, "failed", _failure); continue; }
        any = true;
        if (!_tracks.Any(t => t.PositionId == p.Id)) {
            var d = Common(); d["event_type"] = "close"; d["trade_id"] = m.id; d["symbol"] = SignalCodec.Core(p.SymbolName); d["action"] = "CLOSE " + m.reason; d["status"] = "closed"; d["message"] = m.reason;
            d["profit"] = History.FindByPositionId(p.Id).Sum(h => h.NetProfit); Dashboard("/api/trade", d);
        }
    }
    foreach (var t in tracks.Where(x => x.Active)) { t.LastReportAttempt = Now; ReportClose(t); }
    if (!any && _failure == "" && (tracks.Length > 0 || SignalCodec.Upper(m.reason).Contains("SL HIT") || SignalCodec.Upper(m.reason).Contains("TP HIT"))) return true;
    if (!any && _failure == "") return Fail("No matching open cTrader position found for close id=" + m.id + " symbol=" + m.symbol);
    return any;
}
static bool Retryable(string reason) {
    string u = SignalCodec.Upper(reason);
    return new[] { "MARKET CLOSED", "MARKETCLOSED", "MARKET IS CLOSED", "TRADE DISABLED", "TRADING DISABLED", "TRADINGDISABLED", "SESSION", "OFF QUOTES", "NO PRICES", "NO PRICE", "NO LIVE TICK", "POSITION SL/TP MODIFY FAILED" }.Any(u.Contains);
}
void QueueRetry(string text, string symbol, string action) {
    if (!InpRetryClosedMarketAlerts || !Retryable(_failure) || _retries.Any(r => r.Text == text)) return;
    while (_retries.Count >= Math.Max(1, InpRetryClosedMarketMaxItems)) _retries.RemoveAt(0);
    _retries.Add(new Retry { Text = text, CloudContext = _cloudContext, Symbol = symbol, Action = action, Reason = _failure, QueuedAt = Now, NextTry = Now.AddSeconds(Math.Max(1, InpRetryClosedMarketEverySeconds)) });
    Log("Queued closed-market retry: " + symbol + " " + action);
}
void ProcessRetries() {
    if (!InpRetryClosedMarketAlerts) return;
    foreach (var r in _retries.ToArray()) {
        if (Now < r.NextTry) continue;
        if ((Now - r.QueuedAt).TotalSeconds > Math.Max(Math.Max(1, InpRetryClosedMarketEverySeconds), InpRetryClosedMarketMaxMinutes * 60)) {
            NotifyFailure(r.Symbol, "Closed-market retry expired. Last reason: " + r.Reason); _retries.Remove(r); continue;
        }
        r.Attempts++; SignalCodec.CloudContext = r.CloudContext; bool ok; try { ok = ProcessMessage(r.Text, false, false); } finally { SignalCodec.CloudContext = ""; }
        if (ok) { Log("Queued retry succeeded: " + r.Symbol); _retries.Remove(r); }
        else if (!Retryable(_failure)) { NotifyFailure(r.Symbol, "Queued retry failed permanently: " + _failure); _retries.Remove(r); }
        else { r.Reason = _failure; r.NextTry = Now.AddSeconds(Math.Max(1, InpRetryClosedMarketEverySeconds)); }
    }
}
bool ProcessMessage(string text, bool allowRetry, bool notify) {
    _failure = "";
    if (!SignalCodec.Parse(text, InpAutoGenerateMissingTradeId, out var m, out var failure)) { if (failure != "" || text.IndexOf("entry", StringComparison.OrdinalIgnoreCase) >= 0) Log("cBot REJECTED - entry: " + (failure == "" ? "Invalid payload." : failure) + "\n" + text); else Log("cBot IGNORED - received message did not match a supported alert format. Enable InpPrintDebug for details."); if (InpPrintDebug) Log("Unparsed text: " + text); return false; }
    string action = m.isMoveSl ? m.enterAnotherPosition ? "SL move + add-on" : "SL move" : m.isClose ? "close" : m.isCancel ? "cancel ignored" : m.isLimit ? "limit pending" : "entry";
    bool ok;
    try { ok = m.isMoveSl ? MoveSl(m) && (!m.enterAnotherPosition || AddOn(m, text)) : m.isClose ? CloseMatching(m) : m.isCancel || (m.isLimit ? ExecuteLimit(m, text) : ExecuteEntry(m, text)); }
    catch (Exception e) { ok = Fail("cTrader operation failed: " + e.GetType().Name + ": " + e.Message); }
    Log(text + "\ncBot " + (ok ? "OK - " : "FAILED - ") + action);
    if (!ok) { Log("Failure reason: " + _failure); if (allowRetry) QueueRetry(text, m.symbol, action); if (notify) NotifyFailure(m.symbol, _failure); }
    return ok;
}
void StartExecutor() {
    // A netted account cannot reproduce independent opposite-side positions.
    if (Account.AccountType.ToString().IndexOf("Nett", StringComparison.OrdinalIgnoreCase) >= 0) { Log("Use a hedging account to preserve opposite positions and independent add-ons. This netted account has not been enabled for trading."); Stop(); return; }
    if (new[] { InpEmergencySlBufferPipsFxJpy, InpEmergencySlBufferPipsXau }.Any(x => x < 0 || double.IsNaN(x) || double.IsInfinity(x)) || new[] { InpFxPipSize, InpJpyPipSize, InpXauJpyPipSize, InpXauPipSize, InpXagPipSize, InpExoticPipSize }.Any(x => !Pos(x))) { Log("Invalid configured pip size or emergency SL buffer."); Stop(); return; }
    _ready = true;
    Positions.Closed += OnPositionClosed;
    PendingOrders.Filled += OnPendingFilled;
    PendingOrders.Cancelled += OnPendingCancelled;
    ScanCloses();
    Log("Telegram reader: mode=" + InpSignalSourceMode + " token=" + (string.IsNullOrWhiteSpace(InpReaderBotToken) ? "MISSING" : "configured") + " chat_filter=" + InpChatId + " skip_old=" + InpSkipOldUpdatesOnStart + " poll_seconds=" + InpPollSeconds + " updates=message+channel_post");
    if (InpSkipOldUpdatesOnStart && InpSignalSourceMode == SignalSourceMode.TvAlerts) SkipOldUpdates();
    Timer.Start(TimeSpan.FromSeconds(1));
    Log("Waqaar TV Telegram Cloud Relay cBot v1.027 started. Account currency=" + Account.Asset.Name + "; mode=" + InpLotMode + "; SL buffer FX/JPY=" + F(InpEmergencySlBufferPipsFxJpy, 2) + " pips; XAU (including XAUJPY)=" + F(InpEmergencySlBufferPipsXau, 2) + " pips, using each symbol's configured pip size.");
    Log("Market entries use ordinary market execution. InpSlippagePoints is retained for preset compatibility and is not applied. SL/TP protections remain enabled.");
    Log("Magic number is represented by cTrader label prefix " + OwnPrefix + ". No local rollover timer; exits follow TV and broker protections as in MT5 v1.026.");
    if (string.IsNullOrWhiteSpace(InpReaderBotToken)) Log("Set InpReaderBotToken before starting live Telegram execution.");
    Heartbeat(); SendPositions(); _lastHeartbeat = _lastPositions = Now;
}
void OnPositionClosed(PositionClosedEventArgs e) {
    if (!Own(e.Position)) return;
    var t = _tracks.LastOrDefault(x => x.Active && x.PositionId == e.Position.Id);
    if (t != null) { t.LastReportAttempt = default; SaveState(); }
    // History may not yet be populated in this callback. Report from the normal scanner.
}
protected override void OnTimer() {
    if (_stopping) return;
    CloudPump();
    if (!_cloudAuthenticated || !_cloudStateLoaded || InpCloudTestOnly || _stopping) return;
    CloudAdvanceInbox();
    if (_busy || _stopping || !_ready) return; _busy = true;
    try {
        ScanCloses(); double hb = Math.Max(10, InpDashboardHeartbeatSeconds);
        if ((Now - _lastHeartbeat).TotalSeconds >= hb) { _lastHeartbeat = Now; Heartbeat(); }
        if ((Now - _lastPositions).TotalSeconds >= hb) { _lastPositions = Now; SendPositions(); }
        if (!_cloudDirty && !_cloudSaving && !_cloudClaiming && _cloudInbox.Count == 0) ProcessRetries();
        if (Now >= _nextPoll) { _nextPoll = Now.AddSeconds(Math.Max(1, InpPollSeconds)); PollTelegram(); }
    } catch (Exception e) { Log("Timer task failed: " + e.GetType().Name + ": " + e.Message); }
    finally { _busy = false; }
}
protected override void OnTick() { if (_cloudAuthenticated && _cloudStateLoaded && !InpCloudTestOnly && !_busy && !_stopping && _ready) { _busy = true; try { ScanCloses(); } catch (Exception e) { if (InpPrintDebug) Log("Close scan failed: " + e.GetType().Name); } finally { _busy = false; } } }
protected override void OnStop() {
    if (_cloudDirty && !_cloudSaving) CloudFlushState();
    if (_cloudDirty) Log("CLOUD: final state checkpoint may still be in flight. On restart, unknown broker positions/orders will block execution for manual review.");
    _stopping = true; Timer.Stop(); Positions.Closed -= OnPositionClosed; PendingOrders.Filled -= OnPendingFilled; PendingOrders.Cancelled -= OnPendingCancelled; SaveState(); _ready = false; ++_cloudGeneration; _cloudSocket?.Dispose(); }
} // Robot
} // namespace
