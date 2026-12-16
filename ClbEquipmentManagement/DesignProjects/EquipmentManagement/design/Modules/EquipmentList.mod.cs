// 設備一覧（NAK-16）

// 一覧の行ごとに呼ばれる
void List_OnAfterInitialization()
{
    // 通信の状態が未接続（offline）の行だけ、そのセルの文字を暗めの赤にする
    // （色は補い。記号と文字だけでも分かるようにしてある。表示名ではなくコード値で比べる）
    if (LinkState.Value == "offline") LinkState.Color = "#b02a37";

    // 値と単位を1つの列にまとめる（例：39.8 ℃）。書式は計測値の「値」と同じ 0.0##
    // 値が空（欠測・センサー異常・未受信）のときは空のまま（状態は「最後の報告」の列で分かる）
    if (LastValue.Value != null) LastValueText.Value = $"{LastValue.Value:0.0##} {LastUnit.Value}";
}
