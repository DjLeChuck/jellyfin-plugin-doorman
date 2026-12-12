#!/usr/bin/env python3
"""
SQLite cost of an "Id NOT IN (...)" depending on the shape EF Core 10 generates.

- params: one parameter per id, EF Core 10's default (IN (@p1, @p2, ...)).
- params x3: the same predicate three times in the query (the core's nested queries).
- json: a single JSON parameter, what EF.Parameter(ids) produces on SQLite (json_each).

Table and queries mimic a Jellyfin library page: filter by type, sort by name, LIMIT 100, plus the
COUNT(*) behind TotalRecordCount. No prepared-statement cache, like Microsoft.Data.Sqlite, which
prepares every command.

Usage: python3 bench_sqlite.py [number_of_items]
"""
import json
import random
import sqlite3
import sys
import time
import uuid

ROWS = int(sys.argv[1]) if len(sys.argv) > 1 else 50_000
SIZES = [0, 256, 1_000, 5_000, 15_000, 37_000]
RUNS = 20

db = sqlite3.connect(":memory:", cached_statements=0)
db.execute("""CREATE TABLE BaseItems (
    Id TEXT PRIMARY KEY, Type TEXT NOT NULL, SortName TEXT, TopParentId TEXT, IsFolder INTEGER)""")
db.execute("CREATE INDEX IX_Type_SortName ON BaseItems (Type, SortName)")
random.seed(42)
ids = [str(uuid.uuid4()).upper() for _ in range(ROWS)]
db.executemany(
    "INSERT INTO BaseItems VALUES (?, ?, ?, ?, 0)",
    ((i, random.choice(["Movie", "Episode", "Episode"]), uuid.uuid4().hex, "LIB") for i in ids),
)
db.commit()
movie_ids = [r[0] for r in db.execute("SELECT Id FROM BaseItems WHERE Type = 'Movie'")]

def page_sql(predicate: str) -> list[str]:
    base = "Type = 'Movie' AND IsFolder = 0 AND TopParentId = 'LIB'"
    where = f"{base} AND {predicate}" if predicate else base
    return [
        f"SELECT Id FROM BaseItems WHERE {where} ORDER BY SortName LIMIT 100",
        f"SELECT COUNT(*) FROM BaseItems WHERE {where}",
    ]

def timed(statements: list[str], params: list) -> float:
    best = float("inf")
    for _ in range(RUNS):
        start = time.perf_counter()
        for statement in statements:
            db.execute(statement, params).fetchall()
        best = min(best, time.perf_counter() - start)
    return best * 1000

print(f"SQLite {sqlite3.sqlite_version}, {ROWS} rows, {len(movie_ids)} movies")
print(f"{'hidden':>7} | {'params':>12} | {'params x3':>12} | {'json':>9}")

for n in SIZES:
    excluded = random.sample(movie_ids, min(n, len(movie_ids))) if n else []
    cells = []

    if n == 0:
        base = timed(page_sql(""), [])
        print(f"{0:>7} | {base:>9.2f} ms | {'':>12} | {'':>9}")
        continue

    marks = ",".join("?" * len(excluded))
    for repeat in (1, 3):
        predicate = " AND ".join([f"Id NOT IN ({marks})"] * repeat)
        try:
            cells.append(f"{timed(page_sql(predicate), excluded * repeat):>9.2f} ms")
        except sqlite3.OperationalError as error:
            cells.append(f"{'ERROR':>12}")
            last_error = str(error)

    payload = json.dumps(excluded)
    json_ms = timed(page_sql("Id NOT IN (SELECT value FROM json_each(?))"), [payload])
    print(f"{n:>7} | {cells[0]:>12} | {cells[1]:>12} | {json_ms:>6.2f} ms")

if "last_error" in globals():
    print(f"\nERROR = {last_error}")
