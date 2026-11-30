-- ClbEquipmentManagement：計測値に受信時刻を足す（NAK-11）
-- 対象：SQLite。データソース Main（main.db）。003_measurements.sql のあとに流す。
-- received_at は、受信API がサーバーの時計で付ける受信時刻（UTC）。機器からは受け取らない。
-- 画面では DateTimeField の「UTCとして保存」で現地時刻に直して表示する（コードや SQL で +9 時間しない）。
-- NAK-06 までに保存した行は、いつ届いたかの記録がないので NULL のままにする（計測時刻で埋めない）。
ALTER TABLE measurements ADD COLUMN received_at DATETIME;  -- サーバーが受け取った時刻（UTC）

-- 受信時刻で検索するための索引
CREATE INDEX ix_measurements_received_at
  ON measurements(received_at);
