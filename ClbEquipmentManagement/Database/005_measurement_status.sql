-- ClbEquipmentManagement：計測値に状態を足し、値を空にできるようにする（NAK-12）
-- 対象：SQLite。データソース Main（main.db）。004_received_at.sql のあとに流す。
-- status は、機器が報告する値の状態。ok（正常）・missing（欠測：値を取れなかった）・sensor_error（センサー異常）。
-- value は、正常のときだけ入れる（0 も正常な値）。値が無いことを 0 や -999 で表さない。
-- 値の範囲（高すぎる・低すぎる）は判定しない（閾値の扱いは NAK-20）。
--
-- SQLite の ALTER TABLE では、すでにある列の NOT NULL を外せないので、表を作り直す。
-- NAK-11 までに保存した行は、すべて値を受け取った行なので「ok」にする。
-- 流す前に main.db を別の名前で写しておくこと（途中で止まったときに戻すため）。

CREATE TABLE measurements_new (
  id            INTEGER PRIMARY KEY AUTOINCREMENT,
  equipment_id  INTEGER NOT NULL REFERENCES equipments(id),
  measured_at   DATETIME NOT NULL,  -- 機器が付けた計測時刻（UTC）
  received_at   DATETIME,           -- サーバーが受け取った時刻（UTC）。NAK-06 までの行は NULL
  metric        TEXT NOT NULL,      -- 計測項目：temperature（温度）・flow（流量）
  status        TEXT NOT NULL       -- 値の状態：ok・missing・sensor_error
                CHECK (status IN ('ok', 'missing', 'sensor_error')),
  value         REAL,               -- 値。正常のときだけ入る（0 も正常な値）
  unit          TEXT NOT NULL,      -- 単位：℃・L/min
  -- 正常なら値がある。正常でなければ値は空（受信API の検証をすり抜けたときの最後の止め）
  CHECK ((status = 'ok') = (value IS NOT NULL))
);

-- NAK-11 までの行を写す（すべて正常）
INSERT INTO measurements_new (id, equipment_id, measured_at, received_at, metric, status, value, unit)
  SELECT id, equipment_id, measured_at, received_at, metric, 'ok', value, unit
  FROM measurements;

-- 続き番号を引き継ぐ（写すだけだと、消した行の Id がもう一度使われることがある）
DELETE FROM sqlite_sequence WHERE name = 'measurements_new';
INSERT INTO sqlite_sequence (name, seq)
  SELECT 'measurements_new', seq FROM sqlite_sequence WHERE name = 'measurements';

DROP TABLE measurements;
ALTER TABLE measurements_new RENAME TO measurements;

-- 索引を作り直す（003・004 と同じ）
CREATE INDEX ix_measurements_equipment_time
  ON measurements(equipment_id, measured_at);
CREATE INDEX ix_measurements_received_at
  ON measurements(received_at);
