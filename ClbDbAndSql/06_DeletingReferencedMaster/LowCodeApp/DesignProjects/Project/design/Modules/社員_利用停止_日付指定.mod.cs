// 抽出条件で 廃止日 と比べる日付(今日)を入れる
void Detail_OnAfterInitialization()
{
    基準日.Value = DateOnly.FromDateTime(DateTime.Today);
}
