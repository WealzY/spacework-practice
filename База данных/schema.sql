-- Начальная схема SQLite для коворкинга «СпейсВорк».
-- Цены хранятся в копейках, время событий — в UTC.
-- Внешние ключи нужно включать при каждом новом подключении к SQLite.
PRAGMA foreign_keys = ON;

BEGIN;

CREATE TABLE IF NOT EXISTS roles (
    id INTEGER PRIMARY KEY,
    name TEXT NOT NULL UNIQUE
) STRICT;

CREATE TABLE IF NOT EXISTS users (
    id INTEGER PRIMARY KEY,
    role_id INTEGER NOT NULL REFERENCES roles(id),
    name TEXT NOT NULL,
    email TEXT NOT NULL COLLATE NOCASE UNIQUE,
    password_hash TEXT NOT NULL
) STRICT;

CREATE TABLE IF NOT EXISTS rates (
    id INTEGER PRIMARY KEY,
    name TEXT NOT NULL UNIQUE,
    hourly_price_kopecks INTEGER NOT NULL CHECK (hourly_price_kopecks >= 0)
) STRICT;

CREATE TABLE IF NOT EXISTS spaces (
    id INTEGER PRIMARY KEY,
    rate_id INTEGER NOT NULL REFERENCES rates(id),
    name TEXT NOT NULL UNIQUE,
    kind TEXT NOT NULL CHECK (kind IN ('desk', 'meeting_room')),
    capacity INTEGER NOT NULL CHECK (capacity > 0),
    map_x REAL NOT NULL CHECK (map_x >= 0),
    map_y REAL NOT NULL CHECK (map_y >= 0)
) STRICT;

CREATE TABLE IF NOT EXISTS membership_plans (
    id INTEGER PRIMARY KEY,
    name TEXT NOT NULL UNIQUE,
    duration_days INTEGER NOT NULL CHECK (duration_days > 0),
    discount_percent INTEGER NOT NULL CHECK (discount_percent BETWEEN 0 AND 100)
) STRICT;

CREATE TABLE IF NOT EXISTS memberships (
    id INTEGER PRIMARY KEY,
    user_id INTEGER NOT NULL REFERENCES users(id),
    plan_id INTEGER NOT NULL REFERENCES membership_plans(id),
    starts_on TEXT NOT NULL CHECK (date(starts_on, '+0 days') IS starts_on),
    ends_on TEXT NOT NULL CHECK (date(ends_on, '+0 days') IS ends_on),
    CHECK (ends_on >= starts_on),
    UNIQUE (id, user_id)
) STRICT;

CREATE TABLE IF NOT EXISTS bookings (
    id INTEGER PRIMARY KEY,
    user_id INTEGER NOT NULL REFERENCES users(id),
    space_id INTEGER NOT NULL REFERENCES spaces(id),
    membership_id INTEGER,
    starts_at TEXT NOT NULL CHECK (datetime(starts_at, '+0 seconds') IS starts_at),
    ends_at TEXT NOT NULL CHECK (datetime(ends_at, '+0 seconds') IS ends_at),
    status TEXT NOT NULL DEFAULT 'confirmed' CHECK (status IN ('confirmed', 'cancelled')),
    hourly_price_kopecks INTEGER NOT NULL CHECK (hourly_price_kopecks >= 0),
    discount_percent INTEGER NOT NULL DEFAULT 0 CHECK (discount_percent BETWEEN 0 AND 100),
    total_kopecks INTEGER NOT NULL CHECK (total_kopecks >= 0),
    CHECK (ends_at > starts_at),
    CHECK (membership_id IS NOT NULL OR discount_percent = 0),
    -- Указанный абонемент должен принадлежать тому же клиенту, что и бронь.
    FOREIGN KEY (membership_id, user_id) REFERENCES memberships(id, user_id)
) STRICT;

CREATE TABLE IF NOT EXISTS passes (
    id INTEGER PRIMARY KEY,
    booking_id INTEGER NOT NULL UNIQUE REFERENCES bookings(id),
    code TEXT NOT NULL UNIQUE,
    issued_at TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP
        CHECK (datetime(issued_at, '+0 seconds') IS issued_at)
) STRICT;

CREATE TABLE IF NOT EXISTS booking_history (
    id INTEGER PRIMARY KEY,
    booking_id INTEGER NOT NULL REFERENCES bookings(id),
    action TEXT NOT NULL,
    changed_at TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP
        CHECK (datetime(changed_at, '+0 seconds') IS changed_at),
    old_status TEXT CHECK (old_status IN ('confirmed', 'cancelled')),
    new_status TEXT NOT NULL CHECK (new_status IN ('confirmed', 'cancelled'))
) STRICT;

COMMIT;
