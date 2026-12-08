namespace LowCodeApp.Server.Devices
{
    /// <summary>
    /// 生値を業務の値に直す計算。式はこの1つだけ：業務の値 = 生値 × 倍率 + オフセット。
    /// オフセットは業務の単位で、倍率を掛けたあとに足す（取扱説明書の「(生値 − 4000) ÷ 100」の形とは順番が違う）。
    /// decimal で計算し、丸めない（倍率は 0.1・0.01・0.001 のような値だけを使う前提）。
    /// </summary>
    public static class RawValueConverter
    {
        public static decimal ToValue(int raw, decimal scale, decimal offset) => raw * scale + offset;
    }
}
