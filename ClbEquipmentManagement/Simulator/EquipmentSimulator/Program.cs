// 機器シミュレーター: 架空の設備 4 台の計測値を、CLB の受信API (POST /api/device/measurements) に HTTPS で送る。
// --raw を付けると、生値の入口 (POST /api/device/raw-measurements) に、機器の決まりで作った整数の生値を送る。
// 機器の側は CLB を知らない、という形にするため、CLB のパッケージは参照しない (HTTP と JSON だけ)。
// 計測と送信は分けている。毎周 4 台を計測して待ち行列 (先入れ先出し) に入れ、送れるときに先頭から順に送る。
// 送れない間は持ち越して、後の周で送る (後送り)。送る順番は入れ替えない。
//
// 使い方: dotnet run --project Simulator/EquipmentSimulator -- [--url https://localhost:7137] [--count 5] [--interval 1] [--seed 42]
//                                                            [--outage 開始:周数] [--skew 管理番号:秒 ...]
//                                                            [--missing 管理番号:周 ...] [--fault 管理番号:周 ...]
//                                                            [--zero 管理番号:周 ...] [--spike 管理番号:周:値 ...] [--raw]
//                                                            [--stop 管理番号:周 ...]
//   --raw             生値の入口に送る。JSON は assetNo・measuredAt・metric・status・raw だけ (unit と value は送らない。
//                       missing・sensor_error のときは raw も送らない)。生値 = (値 − 生値のオフセット) ÷ 生値の倍率 (設備ごとの決まり)。
//                       値は取らない (--raw だけを書く)。--missing・--fault・--zero・--spike と一緒に使える。
//                       --spike の値が生値にしたとき整数にならないときは、送らずに終了コード 2。
//                       画面には、生値と、受信API が返した値・単位を並べて出す。
//   --outage 4:4        4 周目から 4 周の間 (4〜7 周目)、送信だけを止める (計測は続ける)。周は 1 から数える。
//                       サーバーを止めずに、同じ通信断を何度でも再現するためのもの。
//   --skew EQ-0004:300  その設備の時計をずらす (計測時刻 = 今 + ずれ。マイナスは時計が遅れている)。何回でも書ける。
//   --missing EQ-0001:4-6   その周は値を取れない (欠測)。status=missing で、value は送らない。
//   --fault EQ-0002:5-8     センサー異常。status=sensor_error で、value は送らない。
//   --zero EQ-0003:4-6      値を 0.0 にする (ポンプ停止を模す)。status=ok。
//   --spike EQ-0004:6:850   その周だけ、決めた値を status=ok で送る (センサーが壊れているのに、機器が気づかない場合)。
//                       この 4 つの周は 4 (1 つの周) か 4-6 (4〜6 周目)。どれも何回でも書ける。同じ設備の同じ周には 1 つだけ。
//                       指定のない周・設備は status=ok で、乱数の値を送る。
//                       値の乱数は、指定のある周でも今までどおり引いてから状態と値を決める
//                       (--seed が同じなら、指定のない周の値は今までと同じになる)。
//   --stop EQ-0004:20       その周から、その設備は計測も送信もしない (電源が切れた・線が抜けたことを模す)。周は 1 つの周だけ (20 など)。
//                       何回でも書けるが、同じ設備には 1 つだけ。止まる前の周に計測して待ち行列に残っている分は、今までどおり送る。
//                       止まった周に 1 回だけ、その設備の行の代わりに「止めています」の行を出す。
//                       止まったあとの周に --missing・--fault・--zero・--spike の指定があっても、エラーにはせず、使わない (止まっているほうを優先)。
//                       値の乱数は、止まった周でも今までどおり引いてから捨てる (--seed が同じなら、止めていない設備の値は今までと同じになる)。
// キーは環境変数 CLB_DEVICE_API_KEY から読む (コマンドの引数やファイルには書かない)。
using System.Globalization;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

Console.OutputEncoding = Encoding.UTF8;

// ---- 架空の設備 4 台 (管理番号・計測項目・中心・ぶれ幅・単位・生値の倍率・生値のオフセット) ----
// 生値の倍率とオフセットは、機器の側の決まり (取扱説明書に書いてある、機器が値を整数にする方法)。
// サーバーの変換ルール (conversion_rules) とは別に、ここに書く (機器は CLB を知らない、という形のため)。
// 生値 = (値 − オフセット) ÷ 倍率。乱数の値は小数 1 桁なので、どの機器でも整数になる。
Device[] devices =
[
    new("EQ-0001", "temperature", 25.0m, 0.5m, "℃", 0.1m, 0m),       // 25.3 → 253
    new("EQ-0002", "temperature", 40.0m, 0.5m, "℃", 0.1m, 0m),       // 40.1 → 401
    new("EQ-0003", "flow", 35.0m, 2.0m, "L/min", 0.001m, 0m),        // 35.0 → 35000
    new("EQ-0004", "temperature", 120.0m, 1.0m, "℃", 0.01m, -40m),   // 120.3 → 16030
];

// ---- 引数 ----
const string usage = "使い方: EquipmentSimulator [--url https://localhost:7137] [--count 5] [--interval 1] [--seed 42] [--outage 開始:周数] [--skew 管理番号:秒 ...]"
                   + " [--missing 管理番号:周 ...] [--fault 管理番号:周 ...] [--zero 管理番号:周 ...] [--spike 管理番号:周:値 ...] [--raw]"
                   + " [--stop 管理番号:周 ...]";
var url = "https://localhost:7137";
var count = 5;
var interval = 1.0;
var seed = 42;
var outageStart = 0;    // 0 は通信断なし
var outageRounds = 0;
var skews = new Dictionary<string, int>(StringComparer.Ordinal);    // 管理番号 → 時計のずれ (秒)
var conditions = new Dictionary<(string AssetNo, int Round), Condition>();    // (管理番号, 周) → その周の状態と値
var stops = new Dictionary<string, int>(StringComparer.Ordinal);    // 管理番号 → 止まる周 (その周から計測も送信もしない)
var raw = false;    // true なら生値の入口に送る
// 引数は「名前と値の組」。--raw だけは値を取らない (名前だけ)
for (var i = 0; i < args.Length; i++)
{
    if (args[i] == "--raw")
    {
        raw = true;
        continue;
    }
    var text = i + 1 < args.Length ? args[i + 1] : string.Empty;
    var name = args[i++];
    switch (name)
    {
        case "--url": url = text; break;
        case "--count" when int.TryParse(text, out var c) && c > 0: count = c; break;
        case "--interval" when double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var s) && s >= 0: interval = s; break;
        case "--seed" when int.TryParse(text, out var r): seed = r; break;
        case "--outage":
            if (!TryParseOutage(text, out outageStart, out outageRounds, out var outageError)) return ArgumentError(name, text, outageError);
            break;
        case "--skew":
            if (!TryParseSkew(text, devices, out var skewAssetNo, out var skewSeconds, out var skewError)) return ArgumentError(name, text, skewError);
            skews[skewAssetNo] = skewSeconds;
            break;
        case "--missing":
        case "--fault":
        case "--zero":
        case "--spike":
            if (!TryParseCondition(name, text, devices, conditions, out var conditionError)) return ArgumentError(name, text, conditionError);
            break;
        case "--stop":
            if (!TryParseStop(text, devices, stops, out var stopError)) return ArgumentError(name, text, stopError);
            break;
        default:
            return ArgumentError(name, text, null);
    }
}

// --raw のとき: --zero・--spike の値が、その機器の生値にしたとき整数になるか (ならなければ送らずに終了コード 2)
if (raw)
{
    foreach (var ((assetNo, _), condition) in conditions)
    {
        if (condition.Value is not decimal conditionValue) continue;
        var device = devices.First(e => e.AssetNo == assetNo);
        if (ToRaw(device, conditionValue) == null)
        {
            return ArgumentError(condition.Option, condition.Text, $"生値が整数になりません ({assetNo} の生値 = (値 − {device.RawOffset.ToString(CultureInfo.InvariantCulture)}) ÷ {device.RawScale.ToString(CultureInfo.InvariantCulture)})");
        }
    }
}

// ---- キー (環境変数から。値は画面に出さない) ----
var apiKey = Environment.GetEnvironmentVariable("CLB_DEVICE_API_KEY");
if (string.IsNullOrEmpty(apiKey))
{
    Console.Error.WriteLine("環境変数 CLB_DEVICE_API_KEY がありません。送らずに終了します。");
    return 2;
}

// ---- 送り先 (HTTPS だけ。スキームの大文字小文字は Uri が小文字に直したあとで比べる) ----
if (!Uri.TryCreate(url, UriKind.Absolute, out var baseUri))
{
    Console.Error.WriteLine($"--url が URL ではありません: {url}");
    return 2;
}
if (baseUri.Scheme != Uri.UriSchemeHttps)
{
    Console.Error.WriteLine($"--url が https ではありません ({baseUri.Scheme})。キーを平文で送らないよう、送らずに終了します。");
    return 2;
}
var endpoint = new Uri(baseUri, raw ? "/api/device/raw-measurements" : "/api/device/measurements");

using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
http.DefaultRequestHeaders.Add("X-Api-Key", apiKey);
// 値がない (missing・sensor_error) ときは、JSON に value を入れない (--raw のときは raw を入れない)
var jsonOptions = new JsonSerializerOptions(JsonSerializerDefaults.Web) { DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull };

var random = new Random(seed);
var queue = new Queue<Pending>();   // 送る前の計測値 (先入れ先出し)
var measured = 0;
var measuredByStatus = new Dictionary<string, int>(StringComparer.Ordinal) { ["ok"] = 0, ["missing"] = 0, ["sensor_error"] = 0 };
var sent = 0;
var rejected = 0;
var failedAttempts = 0;
for (var round = 1; round <= count; round++)
{
    if (round > 1) await Task.Delay(TimeSpan.FromSeconds(interval));

    // 1. 計測: 4 台の値を作り、待ち行列の後ろに入れる (送れるかどうかに関係なく、毎周計測する)
    foreach (var device in devices)
    {
        // 値は「中心 ± ぶれ幅」の範囲の乱数を小数 1 桁に丸めたもの
        // (指定のある周でも乱数は必ず引く。引く回数を変えないので、--seed が同じなら指定のない周の値は今までと同じ)
        var randomValue = Math.Round(device.Center + device.Spread * (decimal)(random.NextDouble() * 2 - 1), 1, MidpointRounding.AwayFromZero);
        // --stop: 止まる周から、その設備は計測も送信もしない (乱数は上で引いてから捨てる。この周の --missing などの指定も使わない)。
        // 止まった周にだけ、待ち行列に「止めた」印を入れる (送る順の、その設備の行の位置に 1 回だけ出すため。送らない・数えない)
        if (stops.TryGetValue(device.AssetNo, out var stopRound) && round >= stopRound)
        {
            if (round == stopRound) queue.Enqueue(new Pending(device, string.Empty, string.Empty, null, round, null, Stopped: true));
            continue;
        }
        // 状態と値: 指定のない周は ok で乱数の値。missing・sensor_error は値なし、--zero は 0.0、--spike は決めた値 (どちらも ok)
        var status = "ok";
        decimal? value = randomValue;
        if (conditions.TryGetValue((device.AssetNo, round), out var condition))
        {
            status = condition.Status;
            value = condition.Value;
        }
        // 計測時刻は、計測した時点の機器の時計 (このPCの時計 + その設備のずれ) を時差付きで
        // (例: 2026-11-30T10:00:00+09:00。秒より細かい部分は付けない)
        var clock = DateTimeOffset.Now.AddSeconds(skews.GetValueOrDefault(device.AssetNo));
        var measuredAt = clock.ToString("yyyy-MM-dd'T'HH:mm:sszzz", CultureInfo.InvariantCulture);
        // 生値 (--raw のときだけ使う): 機器の決まりで値を整数にする。値がない (missing・sensor_error) ときは生値もない
        // (--zero・--spike の値は引数を読んだときに整数になることを確かめてある。乱数の値は小数 1 桁なので必ず整数になる)
        int? rawValue = raw && value is decimal v ? ToRaw(device, v) ?? throw new InvalidOperationException($"{device.AssetNo} の値 {v} が生値の整数になりません") : null;
        queue.Enqueue(new Pending(device, measuredAt, status, value, round, rawValue));
        measured++;
        measuredByStatus[status]++;
    }

    // 2. 通信断 (模擬): この周は送らずに持ち越す
    if (outageStart > 0 && round >= outageStart && round < outageStart + outageRounds)
    {
        Console.WriteLine($"[{round} 周目] 通信断（模擬）：送らずに持ち越し {PendingCount(queue)} 件");
        continue;
    }

    // 3. 送信: 待ち行列の先頭から順に送る
    //    2xx → 待ち行列から外す / 4xx → 送り直しても通らないので外して「断られた」と数える
    //    5xx・接続できない・タイムアウト → この周の送信をここで止め、先頭を含めて残りを次の周に持ち越す
    while (queue.Count > 0)
    {
        var item = queue.Peek();
        // 「止めた」印: 送らずに外し、その設備の行の代わりに 1 回だけ出す
        if (item.Stopped)
        {
            queue.Dequeue();
            Console.WriteLine(StoppedText(item));
            continue;
        }
        var body = new { assetNo = item.Device.AssetNo, measuredAt = item.MeasuredAt, metric = item.Device.Metric, status = item.Status, value = item.Value, unit = item.Device.Unit };
        // --raw のとき: unit と value は送らず、生値 (raw) を送る (missing・sensor_error のときは raw も送らない)
        var rawBody = new { assetNo = item.Device.AssetNo, measuredAt = item.MeasuredAt, metric = item.Device.Metric, status = item.Status, raw = item.Raw };
        RawResponse? returned = null;    // --raw のとき、受信API が返した値と単位
        var sentAt = DateTimeOffset.Now;
        string status;
        var stop = false;
        try
        {
            using var response = raw
                ? await http.PostAsJsonAsync(endpoint, rawBody, jsonOptions)
                : await http.PostAsJsonAsync(endpoint, body, jsonOptions);
            var code = (int)response.StatusCode;
            status = $"{code} {response.StatusCode}";
            if (response.IsSuccessStatusCode)
            {
                queue.Dequeue();
                sent++;
                if (raw)
                {
                    try { returned = await response.Content.ReadFromJsonAsync<RawResponse>(jsonOptions); }
                    catch (JsonException) { }    // 本文が読めなくても送れたことには変わりない (値の欄は - になる)
                }
            }
            else if (code >= 400 && code < 500)
            {
                queue.Dequeue();
                rejected++;
                status += "（断られた）";
            }
            else
            {
                failedAttempts++;
                stop = true;
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            status = $"送信できませんでした ({ex.GetType().Name}: {ex.Message})";
            failedAttempts++;
            stop = true;
        }
        var carried = round - item.Round;
        var note = carried > 0 ? $"（{carried} 周持ち越し）" : string.Empty;
        if (raw)
        {
            // 生値と、受信API が返した値・単位を並べる (値は画面の計測値の一覧と同じ書式 0.0## で出す。値がない・断られた・送れなかったときは -)
            var rawText = item.Raw?.ToString(CultureInfo.InvariantCulture) ?? "-";
            var returnedValue = returned?.Value?.ToString("0.0##", CultureInfo.InvariantCulture) ?? "-";
            var returnedUnit = returned?.Unit ?? "-";
            Console.WriteLine($"{item.Device.AssetNo}  計測 {item.MeasuredAt}  送信 {sentAt:HH:mm:ss.fff}  {PadRightByWidth(StatusText(item.Status), 12)} {rawText,6} → {returnedValue,-7} {PadRightByWidth(returnedUnit, 5)}  → {status}{note}");
        }
        else
        {
            var valueText = item.Value?.ToString(CultureInfo.InvariantCulture) ?? "-";
            Console.WriteLine($"{item.Device.AssetNo}  計測 {item.MeasuredAt}  送信 {sentAt:HH:mm:ss.fff}  {PadRightByWidth(StatusText(item.Status), 12)} {valueText,6} {PadRightByWidth(item.Device.Unit, 5)}  → {status}{note}");
        }
        if (stop)
        {
            Console.WriteLine($"[{round} 周目] 送信をここで止め、{PendingCount(queue)} 件を次の周に持ち越します");
            break;
        }
    }
}

// 4. 最後の周のあとに残った値は、送らずに捨てる (ファイルには残さない)
// (通信断の間に止まった設備の「止めた」印が残っていたら、ここで 1 回だけ出す。印は数えない)
foreach (var item in queue.Where(e => e.Stopped)) Console.WriteLine(StoppedText(item));
var discarded = PendingCount(queue);
if (discarded > 0) Console.WriteLine($"最後の周のあとに送れずに残った {discarded} 件は、送らずに捨てます。");
queue.Clear();

var attempts = failedAttempts > 0 ? $"（送れなかった試み {failedAttempts} 回。後の周で送り直した分を含む）" : string.Empty;
var byStatus = $"（正常 {measuredByStatus["ok"]}、欠測 {measuredByStatus["missing"]}、センサー異常 {measuredByStatus["sensor_error"]}）";
Console.WriteLine($"計測 {measured} 件{byStatus}：送った {sent} 件、断られた {rejected} 件、送れずに捨てた {discarded} 件{attempts}");
return sent == measured ? 0 : 1;

// 画面に出す状態の名前
static string StatusText(string status) => status switch
{
    "ok" => "正常",
    "missing" => "欠測",
    "sensor_error" => "センサー異常",
    _ => status,
};

// 待ち行列の、送る計測値の件数 (「止めた」印は数えない)
static int PendingCount(Queue<Pending> queue) => queue.Count(e => !e.Stopped);

// --stop で止まった設備の行 (止まった周に 1 回だけ出す)
static string StoppedText(Pending item) => $"{item.Device.AssetNo}  （{item.Round} 周目から止めています。計測も送信もしません）";

// 画面の幅 (全角は 2 文字分) で右を空白で埋める
static string PadRightByWidth(string text, int width)
{
    var used = text.Sum(e => e > 0x7F ? 2 : 1);
    return used >= width ? text : text + new string(' ', width - used);
}

// 引数の誤り: 送らずに終了コード 2
static int ArgumentError(string name, string text, string? reason)
{
    Console.Error.WriteLine($"引数が正しくありません: {name} {text}" + (reason == null ? string.Empty : $"。{reason}"));
    Console.Error.WriteLine(usage);
    return 2;
}

// --outage 開始:周数 (どちらも 1 以上の整数)
static bool TryParseOutage(string text, out int start, out int rounds, out string? reason)
{
    start = 0;
    rounds = 0;
    var parts = text.Split(':');
    if (parts.Length != 2 || !int.TryParse(parts[0], out var s) || !int.TryParse(parts[1], out var r))
    {
        reason = "開始:周数 の形で書いてください。例 4:4";
        return false;
    }
    if (s < 1 || r < 1)
    {
        reason = "開始と周数は 1 以上です。周は 1 から数えます";
        return false;
    }
    start = s;
    rounds = r;
    reason = null;
    return true;
}

// --skew 管理番号:秒 (管理番号はシミュレーターの設備のどれか、秒は整数。マイナスは時計が遅れている)
static bool TryParseSkew(string text, Device[] devices, out string assetNo, out int seconds, out string? reason)
{
    assetNo = string.Empty;
    seconds = 0;
    var colon = text.IndexOf(':');
    if (colon <= 0)
    {
        reason = "管理番号:秒 の形で書いてください。例 EQ-0004:300、EQ-0002:-20";
        return false;
    }
    var asset = text[..colon];
    if (!devices.Any(e => e.AssetNo == asset))
    {
        reason = $"管理番号 {asset} はシミュレーターの設備にありません ({string.Join("、", devices.Select(e => e.AssetNo))})";
        return false;
    }
    if (!int.TryParse(text[(colon + 1)..], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var s))
    {
        reason = "ずれは秒の整数で書いてください。例 EQ-0004:300、EQ-0002:-20";
        return false;
    }
    assetNo = asset;
    seconds = s;
    reason = null;
    return true;
}

// --missing・--fault・--zero 管理番号:周、--spike 管理番号:周:値
// (管理番号はシミュレーターの設備のどれか。周は 4 か 4-6。同じ設備の同じ周に 2 つ以上は指定できない)
static bool TryParseCondition(string name, string text, Device[] devices, Dictionary<(string AssetNo, int Round), Condition> conditions, out string? reason)
{
    var isSpike = name == "--spike";
    var parts = text.Split(':');
    if (parts.Length != (isSpike ? 3 : 2) || parts[0].Length == 0)
    {
        reason = isSpike ? "管理番号:周:値 の形で書いてください。例 EQ-0004:6:850" : "管理番号:周 の形で書いてください。例 EQ-0001:4、EQ-0001:4-6";
        return false;
    }
    var asset = parts[0];
    if (!devices.Any(e => e.AssetNo == asset))
    {
        reason = $"管理番号 {asset} はシミュレーターの設備にありません ({string.Join("、", devices.Select(e => e.AssetNo))})";
        return false;
    }
    if (!TryParseRounds(parts[1], out var first, out var last, out reason)) return false;
    decimal? spikeValue = null;
    if (isSpike)
    {
        if (!decimal.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out var v))
        {
            reason = "値は数値で書いてください。例 EQ-0004:6:850";
            return false;
        }
        spikeValue = v;
    }
    var condition = name switch
    {
        "--missing" => new Condition(name, text, "missing", null),
        "--fault" => new Condition(name, text, "sensor_error", null),
        "--zero" => new Condition(name, text, "ok", 0.0m),
        _ => new Condition(name, text, "ok", spikeValue),
    };
    for (var round = first; round <= last; round++)
    {
        if (conditions.TryGetValue((asset, round), out var other))
        {
            reason = $"{asset} の {round} 周目には、もう {other.Option} の指定があります。同じ設備の同じ周に指定できるのは 1 つだけです";
            return false;
        }
    }
    for (var round = first; round <= last; round++) conditions[(asset, round)] = condition;
    reason = null;
    return true;
}

// --stop 管理番号:周 (管理番号はシミュレーターの設備のどれか。周は 1 以上の整数で、1 つの周だけ。同じ設備には 1 つだけ)
static bool TryParseStop(string text, Device[] devices, Dictionary<string, int> stops, out string? reason)
{
    var parts = text.Split(':');
    if (parts.Length != 2 || parts[0].Length == 0)
    {
        reason = "管理番号:周 の形で書いてください。例 EQ-0004:20";
        return false;
    }
    var asset = parts[0];
    if (!devices.Any(e => e.AssetNo == asset))
    {
        reason = $"管理番号 {asset} はシミュレーターの設備にありません ({string.Join("、", devices.Select(e => e.AssetNo))})";
        return false;
    }
    if (!int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var round) || round < 1)
    {
        reason = "周は 1 以上の整数で書いてください。周は 1 から数えます。例 EQ-0004:20";
        return false;
    }
    if (stops.TryGetValue(asset, out var other))
    {
        reason = $"{asset} には、もう --stop {asset}:{other} の指定があります。止める周は 1 つの設備に 1 つだけです";
        return false;
    }
    stops[asset] = round;
    reason = null;
    return true;
}

// 周: 4 (1 つの周) か 4-6 (4〜6 周目)。周は 1 から数える
static bool TryParseRounds(string text, out int first, out int last, out string? reason)
{
    first = 0;
    last = 0;
    var parts = text.Split('-');
    if (parts.Length > 2
        || !int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var f)
        || !int.TryParse(parts[^1], NumberStyles.None, CultureInfo.InvariantCulture, out var l))
    {
        reason = "周は 4 か 4-6 の形で書いてください";
        return false;
    }
    if (f < 1)
    {
        reason = "周は 1 以上です。周は 1 から数えます";
        return false;
    }
    if (l < f)
    {
        reason = $"周の終わり {l} が始まり {f} より前です。例 4-6";
        return false;
    }
    first = f;
    last = l;
    reason = null;
    return true;
}

// 機器の決まりで値を生値にする: 生値 = (値 − オフセット) ÷ 倍率。整数にならない・int に入らないときは null
static int? ToRaw(Device device, decimal value)
{
    var rawValue = (value - device.RawOffset) / device.RawScale;
    if (rawValue != decimal.Truncate(rawValue) || rawValue < int.MinValue || rawValue > int.MaxValue) return null;
    return (int)rawValue;
}

// RawScale・RawOffset は機器の側の生値の決まり (サーバーの変換ルールとは別)
record Device(string AssetNo, string Metric, decimal Center, decimal Spread, string Unit, decimal RawScale, decimal RawOffset);
// Raw は --raw のときだけ入る (値がないときは null)
// Stopped は --stop で止まった周の「止めた」印 (計測値ではない。送らない・数えない)
record Pending(Device Device, string MeasuredAt, string Status, decimal? Value, int Round, int? Raw, bool Stopped = false);
// その周の状態と値 (Option・Text は指定した引数の名前と中身。同じ周に重ねたとき・生値が整数にならないときのメッセージに使う)
record Condition(string Option, string Text, string Status, decimal? Value);
// 生値の入口が返す本文のうち、画面に出すもの (受信API が直した値と単位)
record RawResponse(decimal? Value, string? Unit);
