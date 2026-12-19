-- Выполнить после schema.sql.
PRAGMA foreign_keys = ON;

BEGIN IMMEDIATE;

CREATE VIEW IF NOT EXISTS space_occupancy AS
SELECT
    b.id AS booking_id,
    s.id AS space_id,
    s.name AS space_name,
    b.starts_at,
    b.ends_at
FROM bookings AS b
JOIN spaces AS s ON s.id = b.space_id
WHERE b.status = 'confirmed';

CREATE TRIGGER IF NOT EXISTS trg_bookings_audit_insert
AFTER INSERT ON bookings
BEGIN
    INSERT INTO booking_history (booking_id, action, old_status, new_status)
    VALUES (NEW.id, 'created', NULL, NEW.status);
END;

CREATE TRIGGER IF NOT EXISTS trg_bookings_audit_status
AFTER UPDATE OF status ON bookings
WHEN OLD.status <> NEW.status
BEGIN
    INSERT INTO booking_history (booking_id, action, old_status, new_status)
    VALUES (NEW.id, 'status_changed', OLD.status, NEW.status);
END;

CREATE INDEX IF NOT EXISTS idx_bookings_confirmed_space_start
ON bookings (space_id, starts_at, ends_at)
WHERE status = 'confirmed';

COMMIT;
