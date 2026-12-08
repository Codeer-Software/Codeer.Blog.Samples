-- ClbEquipmentManagement：生値を業務の値に直す変換ルール（NAK-13）
-- 対象：SQLite。データソース Main（main.db）。005_measurement_status.sql のあとに流す。
--
-- 機器の中には、値を整数の生値で送るものがある（例：25.3℃ を 253 と送る）。
-- 受信API の生値の入口が、変換ルールで業務の値に直してから保存する。画面では値を直さない。
--   業務の値 = 生値 × 倍率 + オフセット（式はこの1つ。オフセットは業務の単位で書く）
-- 業務の単位は項目で決まる（温度は ℃、流量は L/min。受信API のコードの表）。ルールは単位を持たない。
-- 計測値には、直した値のほかに、生値と使ったルールの Id を残す（ルールを間違えたときに探して直すため）。
-- ルールは書き換えない。変えるときは新しい行を足し、古い行の「有効」を外す。

-- 変換ルール：機種と項目ごとに、生値を業務の値に直す決まり
CREATE TABLE conversion_rules (
  id               INTEGER PRIMARY KEY AUTOINCREMENT,
  name             TEXT NOT NULL,                     -- 名前（例：TC200 温度）
  device_model_id  INTEGER NOT NULL REFERENCES device_models(id),
  metric           TEXT NOT NULL,                     -- 計測項目：temperature・flow
  raw_unit         TEXT NOT NULL,                     -- 生値の単位（説明。例：0.1℃、mL/min）
  scale            REAL NOT NULL CHECK (scale <> 0),  -- 倍率
  offset_value     REAL NOT NULL DEFAULT 0,           -- オフセット（業務の単位。倍率のあとに足す。OFFSET は SQL の語なので列名を変えている）
  example_raw      INTEGER NOT NULL,                  -- 確認用の生値（取扱説明書の例）
  example_value    REAL NOT NULL,                     -- 確認用の値（業務の単位）
  is_active        INTEGER NOT NULL DEFAULT 0 CHECK (is_active IN (0, 1)),  -- 有効（1）・無効（0）。既定は無効（画面の新規作成の初期値と同じ。有効にするのは人が選んだときだけ）
  note             TEXT,
  -- 確認用の組が式に合うこと（倍率とオフセットの取り違えを、登録のときに止める）
  CHECK (abs(example_raw * scale + offset_value - example_value) < 0.000001)
);

-- 有効なルールは、機種と項目の組み合わせで1つだけ
CREATE UNIQUE INDEX ux_conversion_rules_active
  ON conversion_rules(device_model_id, metric) WHERE is_active = 1;

-- 架空の決まり（機種は 002_seed.sql の id）
INSERT INTO conversion_rules (id, name, device_model_id, metric, raw_unit, scale, offset_value, example_raw, example_value, is_active) VALUES
  (1, 'TC100 温度', 1, 'temperature', '0.1℃（符号付き）',            0.1,   0,   253,   25.3,   1),
  (2, 'TC200 温度', 2, 'temperature', '0.01℃（-40℃ を 0 とする）',  0.01,  -40, 16034, 120.34, 1),
  (3, 'PU050 流量', 3, 'flow',        'mL/min',                     0.001, 0,   35012, 35.012, 1);

-- 計測値に、生値と使った変換ルールを足す（業務の値で届いた行は、どちらも空）
ALTER TABLE measurements ADD COLUMN raw_value INTEGER;  -- 生値（機器が送った整数）
ALTER TABLE measurements ADD COLUMN conversion_rule_id INTEGER REFERENCES conversion_rules(id)
  -- 生値があるなら、ルールもある
  CHECK (conversion_rule_id IS NOT NULL OR raw_value IS NULL)
  -- ルールを使った行は、正常なら生値がある。正常でなければ生値は空（単位を決めたルールの Id は残す）
  CHECK (conversion_rule_id IS NULL OR ((status = 'ok') = (raw_value IS NOT NULL)));

-- 計測値が使っているルールの中身（機種・項目・倍率・オフセット）は変えられない
-- （画面の「更新無効」をすり抜けたときの最後の止め）。名前・生値の単位・有効・備考は変えられる。
-- 値が変わったときだけ止める（同じ値を書き直す UPDATE では止めない）。
CREATE TRIGGER tr_conversion_rules_used
BEFORE UPDATE ON conversion_rules
WHEN (NEW.device_model_id IS NOT OLD.device_model_id
      OR NEW.metric IS NOT OLD.metric
      OR NEW.scale IS NOT OLD.scale
      OR NEW.offset_value IS NOT OLD.offset_value)
 AND EXISTS (SELECT 1 FROM measurements WHERE conversion_rule_id = OLD.id)
BEGIN
  SELECT RAISE(ABORT, 'この変換ルールは計測値で使われているので、変えられません');
END;
