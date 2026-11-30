// 設備の詳細：計測値と受信の遅れのグラフ
// 横軸のラベルは、ブラウザ（見ている人の時刻帯）で計測時刻を文字にして渡す。+9 時間はしない。

// 詳細を開く前：グラフが自分でデータを読みに行かないようにする（行はスクリプトで渡す）
void Detail_OnBeforeInitialization()
{
    ValueChart.AllowLoad = false;
    DelayChart.AllowLoad = false;
}

// 詳細を開いたあと：この設備の新しい 60 件を読み、古い順（左が古い）にしてグラフに渡す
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
    var items = new List<Module>();
    for (var i = rows.Count - 1; i >= 0; i--)
    {
        var row = rows[i];
        row.ChartLabel.Value = $"{row.MeasuredAt.Value.ToLocalTime():MM/dd HH:mm:ss}";
        items.Add(row);
    }

    ValueChart.SetSeriesData(items);
    DelayChart.SetSeriesData(items);
}
