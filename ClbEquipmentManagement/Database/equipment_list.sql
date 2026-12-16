-- 設備一覧（QueryField 用）：台帳の状態・通信の状態・機器の最後の報告を、別の列で出す（NAK-16）
-- DesignProjects/EquipmentManagement/design/Modules/EquipmentList.Query.sql と同じ（末尾の ; だけ違う）
-- 時刻は UTC のまま比べる（received_at はサーバーが UTC で付けている。strftime の 'now' も UTC）
-- 判定は一覧を読み込んだときに1回だけ行う。開いたままでは変わらない（読み直すと変わる）
-- 経過は秒の整数で返す（「未接続とみなす秒数」と同じ単位で比べられるように、単位を秒にそろえる）
-- 通信の状態はコード値（excluded・never・offline・online）で返す。表示名は画面のセレクトの選択肢で付ける
-- （台帳の状態 status は、NAK-04 から日本語の言葉のまま保存しているので、言葉で比べている）
SELECT
  t.*,
  CAST((julianday(t.checked_at) - julianday(t.last_received_at)) * 86400 AS INTEGER) AS elapsed_seconds,
  CASE
    WHEN t.status <> '稼働中' OR t.offline_after_seconds IS NULL THEN 'excluded'  -- 対象外
    WHEN t.last_received_at IS NULL THEN 'never'                                   -- 未受信
    WHEN (julianday(t.checked_at) - julianday(t.last_received_at)) * 86400 > t.offline_after_seconds THEN 'offline'  -- 未接続
    ELSE 'online'                                                                  -- 受信中
  END AS link_state
FROM (
  SELECT
    e.id                    AS equipment_id,
    e.asset_no              AS asset_no,
    m.model_code            AS model_code,
    e.status                AS status,             -- 台帳の状態
    e.offline_after_seconds AS offline_after_seconds,
    i.location              AS current_location,
    (SELECT MAX(x.received_at) FROM measurements x
      WHERE x.equipment_id = e.id AND x.received_at IS NOT NULL) AS last_received_at,
    lm.measured_at          AS last_measured_at,
    lm.status               AS last_status,        -- 機器の最後の報告
    lm.value                AS last_value,
    lm.unit                 AS last_unit,
    strftime('%Y-%m-%d %H:%M:%f', 'now') AS checked_at  -- 判定した時刻（UTC。ミリ秒まで）
  FROM equipments e
  JOIN device_models m ON m.id = e.device_model_id
  LEFT JOIN installations i ON i.equipment_id = e.id AND i.ended_on IS NULL
  LEFT JOIN measurements lm ON lm.id = (
    SELECT y.id FROM measurements y
    WHERE y.equipment_id = e.id AND y.received_at IS NOT NULL
    ORDER BY y.measured_at DESC, y.id DESC LIMIT 1)
) t
ORDER BY t.asset_no;
