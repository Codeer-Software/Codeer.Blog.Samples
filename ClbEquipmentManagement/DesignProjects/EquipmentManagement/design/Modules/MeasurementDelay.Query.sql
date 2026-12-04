SELECT m.id, m.equipment_id, e.asset_no, m.measured_at, m.received_at, m.metric, m.status, m.value, m.unit,
       ROUND((julianday(m.received_at) - julianday(m.measured_at)) * 86400, 1) AS delay_seconds
FROM measurements m
JOIN equipments e ON e.id = m.equipment_id
WHERE m.received_at IS NOT NULL
