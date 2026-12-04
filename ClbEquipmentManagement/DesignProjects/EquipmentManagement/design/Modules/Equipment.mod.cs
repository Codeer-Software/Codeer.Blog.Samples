// 設備の詳細：計測値と受信の遅れのグラフ、計測値の集計
// 横軸のラベルは、ブラウザ（見ている人の時刻帯）で計測時刻を文字にして渡す。+9 時間はしない。

// 詳細を開く前：グラフが自分でデータを読みに行かないようにする（行はスクリプトで渡す）
void Detail_OnBeforeInitialization()
{
    ValueChart.AllowLoad = false;
    DelayChart.AllowLoad = false;
}

// 詳細を開いたあと：この設備の新しい 60 件を読み、古い順（左が古い）にしてグラフに渡す。そのあと集計を出す
void Detail_OnAfterInitialization()
{
    if (this.IsNewData) return;

    var search = new ModuleSearcher<MeasurementDelay>();
    search.AddEquals(e => e.Equipment.Value, Id.Value);
    search.OrderByDescending(e => e.MeasuredAt.Value);
    search.Limit(60);
    var rows = search.Execute();

    // 新しい順に取れているので、後ろから詰めて古い順にする
    // 計測時刻の Value は UTC なので、ToLocalTime() でブラウザの時刻帯に直してから文字にする
    // 値のグラフには状態が ok の行だけを渡す。値が空の行を渡すと、グラフでは 0 の高さに描かれ、
    // 本当の 0 と見分けられない（NAK-12 作業依頼_01 で確認）。欠測の描き方は NAK-18 で扱う
    // 受信の遅れのグラフには全部の行を渡す（欠測でも、届いた時刻は本物なので）
    var valueItems = new List<Module>();
    var delayItems = new List<Module>();
    for (var i = rows.Count - 1; i >= 0; i--)
    {
        var row = rows[i];
        row.ChartLabel.Value = $"{row.MeasuredAt.Value.ToLocalTime():MM/dd HH:mm:ss}";
        if (row.Status.Value == "ok") valueItems.Add(row);
        delayItems.Add(row);
    }

    ValueChart.SetSeriesData(valueItems);
    DelayChart.SetSeriesData(delayItems);

    ShowMeasurementSummary();
}

// 計測値の集計：この設備の全件を状態でまとめ、件数と、正常の値の平均・最小・最大を出す
// （ModuleAggregator の平均・最小・最大は、値が空の行を数えない。件数は数える。NAK-12 作業依頼_01 で確認）
// 例：全 10 件 ／ 正常 7 件（平均 25.1、最小 24.8、最大 25.4） ／ 欠測 3 件
void ShowMeasurementSummary()
{
    var where = new ModuleSearcher<Measurement>();
    where.AddEquals(e => e.Equipment.Value, Id.Value);
    var agg = new ModuleAggregator<Measurement>();
    agg.Where(where);
    agg.GroupBy(e => e.Status);
    var count = agg.Count();
    var avg = agg.Avg(e => e.Value);
    var min = agg.Min(e => e.Value);
    var max = agg.Max(e => e.Value);
    var result = agg.Execute();

    if (result.TotalCount == 0)
    {
        MeasurementSummary.Text = "計測値はありません";
        return;
    }

    // 集計の結果にある状態だけを書く（0 件の状態は結果に出ない）
    // 見出しは表示名（KeyText）、状態の判定は値（Key。ok など）で行う
    var text = $"全 {result.TotalCount} 件";
    for (var i = 0; i < result.Rows.Count; i++)
    {
        var row = result.Rows[i];
        text = text + $" ／ {row.KeyText(0)} {row.Number(count)} 件";
        if ((string)row.Key(0) == "ok")
        {
            text = text + $"（平均 {row.Number(avg):0.0}、最小 {row.Number(min):0.0}、最大 {row.Number(max):0.0}）";
        }
    }
    MeasurementSummary.Text = text;
}
