// 機器シミュレーター: 架空の設備 4 台の計測値を、CLB の受信API (POST /api/device/measurements) に HTTPS で送る。
// 機器の側は CLB を知らない、という形にするため、CLB のパッケージは参照しない (HTTP と JSON だけ)。
// 計測と送信は分けている。毎周 4 台を計測して待ち行列 (先入れ先出し) に入れ、送れるときに先頭から順に送る。
// 送れない間は持ち越して、後の周で送る (後送り)。送る順番は入れ替えない。
//
// 使い方: dotnet run --project Simulator/EquipmentSimulator -- [--url https://localhost:7137] [--count 5] [--interval 1] [--seed 42]
//                                                            [--outage 開始:周数] [--skew 管理番号:秒 ...]
//   --outage 4:4        4 周目から 4 周の間 (4〜7 周目)、送信だけを止める (計測は続ける)。周は 1 から数える。
//                       サーバーを止めずに、同じ通信断を何度でも再現するためのもの。
//   --skew EQ-0004:300  その設備の時計をずらす (計測時刻 = 今 + ずれ。マイナスは時計が遅れている)。何回でも書ける。
// キーは環境変数 CLB_DEVICE_API_KEY から読む (コマンドの引数やファイルには書かない)。
using System.Globalization;
using System.Net.Http.Json;
using System.Text;

Console.OutputEncoding = Encoding.UTF8;

// ---- 架空の設備 4 台 (管理番号・計測項目・中心・ぶれ幅・単位) ----
Device[] devices =
[
    new("EQ-0001", "temperature", 25.0m, 0.5m, "℃"),
    new("EQ-0002", "temperature", 40.0m, 0.5m, "℃"),
    new("EQ-0003", "flow", 35.0m, 2.0m, "L/min"),
    new("EQ-0004", "temperature", 120.0m, 1.0m, "℃"),
];

// ---- 引数 ----
const string usage = "使い方: EquipmentSimulator [--url https://localhost:7137] [--count 5] [--interval 1] [--seed 42] [--outage 開始:周数] [--skew 管理番号:秒 ...]";
var url = "https://localhost:7137";
var count = 5;
var interval = 1.0;
var seed = 42;
var outageStart = 0;    // 0 は通信断なし
var outageRounds = 0;
var skews = new Dictionary<string, int>(StringComparer.Ordinal);    // 管理番号 → 時計のずれ (秒)
for (var i = 0; i < args.Length; i += 2)
{
    var text = i + 1 < args.Length ? args[i + 1] : string.Empty;
    switch (args[i])
    {
        case "--url": url = text; break;
        case "--count" when int.TryParse(text, out var c) && c > 0: count = c; break;
        case "--interval" when double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var s) && s >= 0: interval = s; break;
        case "--seed" when int.TryParse(text, out var r): seed = r; break;
        case "--outage":
            if (!TryParseOutage(text, out outageStart, out outageRounds, out var outageError)) return ArgumentError(args[i], text, outageError);
            break;
        case "--skew":
            if (!TryParseSkew(text, devices, out var skewAssetNo, out var skewSeconds, out var skewError)) return ArgumentError(args[i], text, skewError);
            skews[skewAssetNo] = skewSeconds;
            break;
        default:
            return ArgumentError(args[i], text, null);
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
var endpoint = new Uri(baseUri, "/api/device/measurements");

using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
http.DefaultRequestHeaders.Add("X-Api-Key", apiKey);

var random = new Random(seed);
var queue = new Queue<Pending>();   // 送る前の計測値 (先入れ先出し)
var measured = 0;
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
        var value = Math.Round(device.Center + device.Spread * (decimal)(random.NextDouble() * 2 - 1), 1, MidpointRounding.AwayFromZero);
        // 計測時刻は、計測した時点の機器の時計 (このPCの時計 + その設備のずれ) を時差付きで
        // (例: 2026-11-30T10:00:00+09:00。秒より細かい部分は付けない)
        var clock = DateTimeOffset.Now.AddSeconds(skews.GetValueOrDefault(device.AssetNo));
        var measuredAt = clock.ToString("yyyy-MM-dd'T'HH:mm:sszzz", CultureInfo.InvariantCulture);
        queue.Enqueue(new Pending(device, measuredAt, value, round));
        measured++;
    }

    // 2. 通信断 (模擬): この周は送らずに持ち越す
    if (outageStart > 0 && round >= outageStart && round < outageStart + outageRounds)
    {
        Console.WriteLine($"[{round} 周目] 通信断（模擬）：送らずに持ち越し {queue.Count} 件");
        continue;
    }

    // 3. 送信: 待ち行列の先頭から順に送る
    //    2xx → 待ち行列から外す / 4xx → 送り直しても通らないので外して「断られた」と数える
    //    5xx・接続できない・タイムアウト → この周の送信をここで止め、先頭を含めて残りを次の周に持ち越す
    while (queue.Count > 0)
    {
        var item = queue.Peek();
        var body = new { assetNo = item.Device.AssetNo, measuredAt = item.MeasuredAt, metric = item.Device.Metric, value = item.Value, unit = item.Device.Unit };
        var sentAt = DateTimeOffset.Now;
        string status;
        var stop = false;
        try
        {
            using var response = await http.PostAsJsonAsync(endpoint, body);
            var code = (int)response.StatusCode;
            status = $"{code} {response.StatusCode}";
            if (response.IsSuccessStatusCode)
            {
                queue.Dequeue();
                sent++;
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
        Console.WriteLine($"{item.Device.AssetNo}  計測 {item.MeasuredAt}  送信 {sentAt:HH:mm:ss.fff}  {item.Value.ToString(CultureInfo.InvariantCulture),6} {item.Device.Unit,-5}  → {status}{note}");
        if (stop)
        {
            Console.WriteLine($"[{round} 周目] 送信をここで止め、{queue.Count} 件を次の周に持ち越します");
            break;
        }
    }
}

// 4. 最後の周のあとに残った値は、送らずに捨てる (ファイルには残さない)
var discarded = queue.Count;
if (discarded > 0) Console.WriteLine($"最後の周のあとに送れずに残った {discarded} 件は、送らずに捨てます。");
queue.Clear();

var attempts = failedAttempts > 0 ? $"（送れなかった試み {failedAttempts} 回。後の周で送り直した分を含む）" : string.Empty;
Console.WriteLine($"計測 {measured} 件：送った {sent} 件、断られた {rejected} 件、送れずに捨てた {discarded} 件{attempts}");
return sent == measured ? 0 : 1;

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

record Device(string AssetNo, string Metric, decimal Center, decimal Spread, string Unit);
record Pending(Device Device, string MeasuredAt, decimal Value, int Round);
