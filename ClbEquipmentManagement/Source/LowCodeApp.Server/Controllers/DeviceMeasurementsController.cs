using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Linq.Expressions;
using System.Security.Claims;
using Codeer.LowCode.Blazor.DataIO;
using Codeer.LowCode.Blazor.Repository.Data;
using Codeer.LowCode.Blazor.Repository.Match;
using LowCodeApp.Client.Shared.Modules;
using LowCodeApp.Server.Devices;
using LowCodeApp.Server.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LowCodeApp.Server.Controllers
{
    /// <summary>
    /// 受信API: 機器から計測値を 1 件受け取り、計測値モジュール (Measurement) に保存する。
    /// 受信時刻はサーバーが付ける (届いたときのサーバーの時計。UTC で保存する。機器からは受け取らない)。
    /// 値の状態は機器が報告する (ok・missing・sensor_error)。値は ok のときだけ受け取る (0 も ok の値)。
    /// 値の範囲 (高すぎる・低すぎる) は判定しない (閾値の扱いは別の回)。
    /// 生値の入口 (POST /api/device/raw-measurements): 機器が整数の生値を送る。単位は機器から受け取らず、項目で決まる (UnitOfMetric)。
    /// 設備の機種と項目の有効な変換ルール (ConversionRule) で「生値 × 倍率 + オフセット」に直して保存し、生値と使ったルールの Id も残す。
    /// 有効なルールがなければ断る (400。意味のわからない数を保存しない)。
    /// 認証は X-Api-Key ヘッダーのキー (DeviceApiKey) だけ。機器は Cookie もトークンも持たないので AutoValidateAntiforgeryToken は付けない。
    /// 保存は ModuleDataIO を通し、キーの ServiceAccount のユーザーの権限で行う (CLB の認可が効く)。
    /// </summary>
    [ApiController]
    [Route("api/device/measurements")]
    [Authorize(AuthenticationSchemes = DeviceApiKeyAuthenticationHandler.SchemeName)]
    public class DeviceMeasurementsController : ControllerBase
    {
        //受け付ける計測項目と単位の組み合わせ (生値の入口では、単位をこの表から決める)
        static readonly Dictionary<string, string> UnitOfMetric = new(StringComparer.Ordinal)
        {
            ["temperature"] = "℃",
            ["flow"] = "L/min",
        };

        //受け付ける値の状態 (機器が報告する。値を持つのは ok だけ)
        const string StatusOk = "ok";
        static readonly HashSet<string> Statuses = new(StringComparer.Ordinal)
        {
            StatusOk,
            "missing",
            "sensor_error",
        };

        //時差付きの時刻 (ISO 8601。末尾は Z か +hh:mm / -hh:mm) だけを受ける
        static readonly string[] MeasuredAtFormats = ["yyyy-MM-dd'T'HH:mm:ssK", "yyyy-MM-dd'T'HH:mm:ss.FFFFFFFK"];

        readonly ILogger<DeviceMeasurementsController> _logger;

        public DeviceMeasurementsController(ILogger<DeviceMeasurementsController> logger)
            => _logger = logger;

        //業務の値の入口: POST /api/device/measurements (機器が業務の値と単位を送る。生値と変換ルールは空で保存する)
        [HttpPost]
        public async Task<IActionResult> PostAsync(DeviceMeasurementRequest request)
        {
            //0. 受信時刻: サーバーの時計で、届いたときに付ける (機器が送ってきた値は使わない。DB には UTC で入れる)
            var receivedAtUtc = DateTimeOffset.UtcNow.UtcDateTime;

            //1. 計測時刻: 時差が付いているかを自分で調べてから DateTimeOffset に直し、すぐに UTC にする
            var measuredAtUtc = ParseMeasuredAt(request.MeasuredAt!);

            //2. 計測項目と単位の組み合わせ (値の範囲は調べない)
            if (!UnitOfMetric.TryGetValue(request.Metric!, out var unit))
            {
                ModelState.AddModelError("metric", "計測項目は temperature か flow です");
            }
            else if (!string.Equals(unit, request.Unit, StringComparison.Ordinal))
            {
                ModelState.AddModelError("unit", $"{request.Metric} の単位は {unit} です");
            }

            //3. 値の状態と、値の有無 (値は ok のときだけ。0 も ok の値。値の範囲は調べない)
            ValidateStatus(request.Status!, request.Value != null, "value", "値");

            if (!ModelState.IsValid) return ValidationProblem(ModelState);

            //4. このキーで送ってよい管理番号か
            if (!IsAllowedAsset(request.AssetNo!)) return Forbid(DeviceApiKeyAuthenticationHandler.SchemeName);

            //5. キーの ServiceAccount のユーザーで DataService を作る (以降の読み書きはこのユーザーの権限)
            await using var data = await CreateDataServiceAsync();

            //6. 管理番号から設備を探す (読むのは Id だけ。設備の画面の設置履歴などは読まない)
            var assetNo = request.AssetNo!;
            var equipment = await FindEquipmentAsync(data, assetNo, e => e.Id!);
            if (equipment == null) return ValidationProblem(ModelState);

            //7. 計測値を保存する (ModuleDataIO。画面から保存したときと同じ権限の判定とインターセプタを通る。値なしなら value は空で入る)
            var newId = IdFieldData.NewId();
            var measurement = new Measurement
            {
                Id = newId,
                Equipment = new LinkFieldData { Value = equipment.Id!.Value },
                MeasuredAt = new DateTimeFieldData { Value = measuredAtUtc },
                ReceivedAt = new DateTimeFieldData { Value = receivedAtUtc },
                Metric = new SelectFieldData { Value = request.Metric },
                Status = new SelectFieldData { Value = request.Status },
                Value = new NumberFieldData { Value = request.Value },
                Unit = new TextFieldData { Value = request.Unit },
            };
            //8. 失敗したら、全文をサーバーのログに出し、応答には詳しい内容を出さない
            var (saved, id) = await SaveAsync(data, newId, measurement, assetNo);
            if (!saved) return SaveFailed();

            //9. 成功: 201 と保存した Id
            _logger.LogInformation("受信API: 計測値を保存しました (キー {KeyName}、{AssetNo}、Id={Id}、計測 {MeasuredAt:O}、受信 {ReceivedAt:O}、状態 {Status})", KeyName, assetNo, id, measuredAtUtc, receivedAtUtc, request.Status);
            return StatusCode(StatusCodes.Status201Created, new { id });
        }

        //生値の入口: POST /api/device/raw-measurements (機器が整数の生値を送る。単位は項目で決まる。有効な変換ルールで業務の値に直す)
        [HttpPost("~/api/device/raw-measurements")]
        public async Task<IActionResult> PostRawAsync(DeviceRawMeasurementRequest request)
        {
            //0. 受信時刻 (業務の値の入口と同じ)
            var receivedAtUtc = DateTimeOffset.UtcNow.UtcDateTime;

            //1. 計測時刻 (業務の値の入口と同じ)
            var measuredAtUtc = ParseMeasuredAt(request.MeasuredAt!);

            //2. 計測項目。単位は機器から受け取らず、この表から決める
            if (!UnitOfMetric.TryGetValue(request.Metric!, out var unit))
            {
                ModelState.AddModelError("metric", "計測項目は temperature か flow です");
            }

            //3. 値の状態と、生値の有無 (生値は ok のときだけ。0 も ok の生値。値の範囲は調べない)
            ValidateStatus(request.Status!, request.Raw != null, "raw", "生値");

            if (!ModelState.IsValid) return ValidationProblem(ModelState);

            //4. このキーで送ってよい管理番号か (業務の値の入口と同じ)
            if (!IsAllowedAsset(request.AssetNo!)) return Forbid(DeviceApiKeyAuthenticationHandler.SchemeName);

            //5. キーの ServiceAccount のユーザーで DataService を作る (業務の値の入口と同じ)
            await using var data = await CreateDataServiceAsync();

            //6. 管理番号から設備を探す (読むのは Id と機種。機種で変換ルールを探す)
            var assetNo = request.AssetNo!;
            var equipment = await FindEquipmentAsync(data, assetNo, e => e.Id!, e => e.DeviceModel!);
            if (equipment == null) return ValidationProblem(ModelState);

            //7. その機種と項目の有効な変換ルールを探す (受信したときに有効なルール。読むのは Id・倍率・オフセット)
            var metric = request.Metric!;
            var deviceModelId = equipment.DeviceModel?.Value;
            var ruleCondition = new SearchCondition<ConversionRule>()
                .Where(e => e.DeviceModel!.Value == deviceModelId && e.Metric!.Value == metric && e.IsActive!.Value == true)
                .Select(e => e.Id!, e => e.Scale!, e => e.OffsetValue!);
            var rules = await data.ModuleDataIO.GetListAsync(ruleCondition);
            if (rules.Count == 0)
            {
                ModelState.AddModelError("metric", $"{assetNo} の機種には、{metric} の有効な変換ルールがありません");
                return ValidationProblem(ModelState);
            }
            if (rules.Count > 1)
            {
                //部分一意索引 (ux_conversion_rules_active) があるので起きないはず。起きたら、どれで直すか決められないので保存しない
                _logger.LogError("受信API: 有効な変換ルールが 2 つ以上あります (キー {KeyName}、{AssetNo}、{Metric}、Id={RuleIds})", KeyName, assetNo, metric, string.Join(",", rules.Select(e => e.Id?.Value)));
                return SaveFailed();
            }
            var rule = rules[0];

            //8. 業務の値 = 生値 × 倍率 + オフセット (ok のときだけ。decimal で計算し、丸めない。倍率・オフセットは DB で NOT NULL)
            var isOk = string.Equals(request.Status, StatusOk, StringComparison.Ordinal);
            decimal? value = isOk ? RawValueConverter.ToValue(request.Raw!.Value, rule.Scale!.Value!.Value, rule.OffsetValue!.Value!.Value) : null;

            //9. 計測値を保存する (業務の値の入口の保存に、生値と使ったルールの Id を足す。missing・sensor_error でもルールの Id は残す)
            var newId = IdFieldData.NewId();
            var measurement = new Measurement
            {
                Id = newId,
                Equipment = new LinkFieldData { Value = equipment.Id!.Value },
                MeasuredAt = new DateTimeFieldData { Value = measuredAtUtc },
                ReceivedAt = new DateTimeFieldData { Value = receivedAtUtc },
                Metric = new SelectFieldData { Value = request.Metric },
                Status = new SelectFieldData { Value = request.Status },
                Value = new NumberFieldData { Value = value },
                Unit = new TextFieldData { Value = unit },
                RawValue = new NumberFieldData { Value = request.Raw },
                ConversionRule = new LinkFieldData { Value = rule.Id!.Value },
            };
            var (saved, id) = await SaveAsync(data, newId, measurement, assetNo);
            if (!saved) return SaveFailed();

            //10. 成功: 201 と、保存した Id・業務の値・単位・使ったルールの Id
            var ruleId = rule.Id!.Value;
            _logger.LogInformation("受信API: 計測値を保存しました (キー {KeyName}、{AssetNo}、Id={Id}、計測 {MeasuredAt:O}、受信 {ReceivedAt:O}、状態 {Status}、生値 {Raw}、値 {Value}、変換ルール {RuleId})", KeyName, assetNo, id, measuredAtUtc, receivedAtUtc, request.Status, request.Raw, value, ruleId);
            return StatusCode(StatusCodes.Status201Created, new { id, value, unit, conversionRuleId = ruleId });
        }

        string KeyName => User.FindFirstValue(DeviceApiKeyAuthenticationHandler.KeyNameClaim) ?? string.Empty;

        //計測時刻を調べて UTC にする。誤りは ModelState に入れて null を返す (両方の入口で同じ)
        DateTime? ParseMeasuredAt(string text)
        {
            if (!HasOffset(text))
            {
                ModelState.AddModelError("measuredAt", "計測時刻には時差 (末尾の Z か +hh:mm / -hh:mm) が必要です");
                return null;
            }
            if (!DateTimeOffset.TryParseExact(text, MeasuredAtFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var measuredAt))
            {
                ModelState.AddModelError("measuredAt", "計測時刻の形が正しくありません (例: 2026-11-30T10:00:00+09:00)");
                return null;
            }
            return measuredAt.UtcDateTime;
        }

        //状態の候補と、値 (生値) の有無を調べる。誤りは ModelState に入れる (両方の入口で同じ。キーと名前だけが違う)
        void ValidateStatus(string status, bool hasValue, string valueKey, string valueName)
        {
            if (!Statuses.Contains(status))
            {
                ModelState.AddModelError("status", "状態は ok・missing・sensor_error のどれかです");
            }
            else if (string.Equals(status, StatusOk, StringComparison.Ordinal))
            {
                if (!hasValue) ModelState.AddModelError(valueKey, $"状態が ok のときは{valueName}が必要です");
            }
            else if (hasValue)
            {
                ModelState.AddModelError(valueKey, $"状態が missing・sensor_error のときは{valueName}を送りません");
            }
        }

        //このキーで送ってよい管理番号か。だめならログに出して false (両方の入口で同じ)
        bool IsAllowedAsset(string assetNo)
        {
            var allowedAssets = User.FindAll(DeviceApiKeyAuthenticationHandler.AllowedAssetClaim).Select(e => e.Value).ToList();
            if (allowedAssets.Contains("*") || allowedAssets.Contains(assetNo, StringComparer.Ordinal)) return true;
            _logger.LogWarning("受信API: キー {KeyName} は {AssetNo} を送れません", KeyName, assetNo);
            return false;
        }

        //キーの ServiceAccount のユーザーで DataService を作る (両方の入口で同じ)
        async Task<DataService> CreateDataServiceAsync()
        {
            var userId = await ServiceAccountResolver.FindUserIdAsync(User.FindFirstValue(DeviceApiKeyAuthenticationHandler.ServiceAccountClaim) ?? string.Empty);
            return new DataService(userId);
        }

        //管理番号から設備を探す (読む項目は呼ぶ側が決める)。なければ ModelState に入れて null (両方の入口で同じ)
        async Task<Equipment?> FindEquipmentAsync(DataService data, string assetNo, params Expression<Func<Equipment, object?>>[] fields)
        {
            var equipmentCondition = new SearchCondition<Equipment>()
                .Where(e => e.AssetNo!.Value == assetNo)
                .Select(fields);
            var equipment = (await data.ModuleDataIO.GetListAsync(equipmentCondition)).FirstOrDefault();
            if (equipment == null) ModelState.AddModelError("assetNo", $"管理番号 {assetNo} の設備がありません");
            return equipment;
        }

        //計測値を保存する。失敗したら全文をサーバーのログに出して false (両方の入口で同じ)
        async Task<(bool Saved, string? Id)> SaveAsync(DataService data, IdFieldData newId, Measurement measurement, string assetNo)
        {
            var submit = new ModuleSubmitData { ModuleName = nameof(Measurement), Id = newId.Value! };
            submit.Add.Add(ModuleData.Create(measurement));
            var results = await data.ModuleDataIO.SubmitWithTransactionAsync([submit]);
            var error = results.FirstOrDefault(e => !string.IsNullOrEmpty(e.ExceptionMessage))?.ExceptionMessage;
            if (error != null)
            {
                _logger.LogError("受信API: 計測値の保存に失敗しました (キー {KeyName}、{AssetNo}): {Error}", KeyName, assetNo, error);
                return (false, null);
            }
            return (true, results.FirstOrDefault()?.DestinationId);
        }

        //保存できなかったときの応答 (詳しい内容は出さない。両方の入口で同じ)
        IActionResult SaveFailed()
            => Problem(statusCode: StatusCodes.Status500InternalServerError, title: "計測値を保存できませんでした");

        //末尾が Z か +hh:mm / -hh:mm か
        static bool HasOffset(string text)
        {
            if (text.EndsWith('Z')) return true;
            if (text.Length < 6) return false;
            var tail = text[^6..];
            return (tail[0] == '+' || tail[0] == '-') && char.IsAsciiDigit(tail[1]) && char.IsAsciiDigit(tail[2]) && tail[3] == ':' && char.IsAsciiDigit(tail[4]) && char.IsAsciiDigit(tail[5]);
        }
    }

    /// <summary>
    /// 受信API が受ける計測値 1 件。計測時刻は string で受け、時差の有無を自分で調べる
    /// (DateTimeOffset で受けると、時差のない文字列もサーバーの時刻帯で補われて通ってしまうため)。
    /// 値 (Value) は必須にしない。省いたときも null のときも「値なし」(missing・sensor_error のとき)。
    /// </summary>
    public class DeviceMeasurementRequest
    {
        [Required] public string? AssetNo { get; set; }
        [Required] public string? MeasuredAt { get; set; }
        [Required] public string? Metric { get; set; }
        [Required] public string? Status { get; set; }
        public decimal? Value { get; set; }
        [Required] public string? Unit { get; set; }
    }

    /// <summary>
    /// 生値の入口が受ける計測値 1 件。単位 (Unit) は持たない (単位は項目で決まる。送ってきても読まない)。
    /// 生値 (Raw) は整数で、必須にしない (missing・sensor_error のときは送らない)。
    /// 小数・文字・int に入らない数は、JSON の読み取りの誤りとして ASP.NET が 400 を返す。
    /// </summary>
    public class DeviceRawMeasurementRequest
    {
        [Required] public string? AssetNo { get; set; }
        [Required] public string? MeasuredAt { get; set; }
        [Required] public string? Metric { get; set; }
        [Required] public string? Status { get; set; }
        public int? Raw { get; set; }
    }
}
