"""Загрузка тарифов и мест из catalog.json в базу СпейсВорка."""

from contextlib import closing
import json
from pathlib import Path
import sqlite3


def unique_names(rows, section):
    names = [row["name"] for row in rows]
    if len(set(names)) != len(names):
        raise ValueError(f"В разделе {section} есть повторяющиеся названия.")
    return set(names)


def import_catalog(connection, catalog):
    rates = catalog["rates"]
    spaces = catalog["spaces"]
    rate_names = unique_names(rates, "rates")
    unique_names(spaces, "spaces")

    for space in spaces:
        if space["rate"] not in rate_names:
            raise ValueError(f"У места {space['name']} указан неизвестный тариф {space['rate']}.")

    # Если во время импорта произойдёт ошибка, SQLite отменит все изменения.
    with connection:
        connection.execute("BEGIN IMMEDIATE")
        connection.executemany(
            """
            INSERT INTO rates (name, hourly_price_kopecks)
            VALUES (:name, :hourly_price_kopecks)
            ON CONFLICT(name) DO UPDATE SET
                hourly_price_kopecks = excluded.hourly_price_kopecks
            """,
            rates,
        )
        rate_ids = dict(connection.execute("SELECT name, id FROM rates"))
        connection.executemany(
            """
            INSERT INTO spaces (name, rate_id, kind, capacity, map_x, map_y)
            VALUES (:name, :rate_id, :kind, :capacity, :map_x, :map_y)
            ON CONFLICT(name) DO UPDATE SET
                rate_id = excluded.rate_id,
                kind = excluded.kind,
                capacity = excluded.capacity,
                map_x = excluded.map_x,
                map_y = excluded.map_y
            """,
            [{**space, "rate_id": rate_ids[space["rate"]]} for space in spaces],
        )


if __name__ == "__main__":
    folder = Path(__file__).resolve().parent
    database = (folder / "spacework.db").as_uri()
    try:
        catalog = json.loads((folder / "catalog.json").read_text(encoding="utf-8-sig"))
        with closing(sqlite3.connect(f"{database}?mode=rw", uri=True)) as connection:
            connection.execute("PRAGMA foreign_keys = ON")
            import_catalog(connection, catalog)
    except (OSError, sqlite3.Error, KeyError, TypeError, ValueError) as error:
        raise SystemExit(f"Ошибка импорта: {error}") from None

    print(f"Обработано тарифов: {len(catalog['rates'])}. Мест: {len(catalog['spaces'])}.")
