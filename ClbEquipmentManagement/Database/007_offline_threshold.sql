-- ClbEquipmentManagement：設備ごとに、未接続とみなす秒数を持つ（NAK-16）
-- 対象：SQLite。データソース Main（main.db）。006_conversion_rules.sql のあとに流す。
--
-- 最後に計測値を受信してから、この秒数より長く届かなければ、設備一覧で「未接続」と出す。
-- 空（NULL）の設備は、届かなくても未接続とは判定しない（対象外）。
-- 台帳の状態が「稼働中」でない設備も、秒数にかかわらず対象外にする（判定は設備一覧の SQL で行う）。
-- 秒数は、機器の送信の間隔に余裕を足して決める。このサンプルの 60 秒は、シミュレーターで試すための値で、本番の目安ではない。
-- 列を足すだけで、表は作り直さない。今までのデータは残る。
-- NAK-04 の交換・移設を画面で行ったかどうかで、設備の状態と設置履歴の行は人によって違う。
-- どちらでも流せるよう、id は書かずに管理番号で引く。

ALTER TABLE equipments ADD COLUMN offline_after_seconds INTEGER
  CHECK (offline_after_seconds IS NULL OR offline_after_seconds > 0);

-- 今ある設備は、すべて 60 秒にする（保管中・修理中の設備は、秒数があっても対象外と判定される）
UPDATE equipments SET offline_after_seconds = 60;

-- まだつないでいない設備（「未受信」を見せるため。シミュレーターは送らない）
INSERT INTO equipments (asset_no, device_model_id, serial_no, status, offline_after_seconds) VALUES
  ('EQ-0006', 3, 'PU050-0002', '稼働中', 60);
INSERT INTO installations (equipment_id, location, started_on, ended_on, reason) VALUES
  ((SELECT id FROM equipments WHERE asset_no = 'EQ-0006'), '第1棟 試験室C', '2026-12-01 00:00:00', NULL, '新設');
