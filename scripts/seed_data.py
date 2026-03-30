#!/usr/bin/env python3
"""Faker ile PostgreSQL'e toplu örnek veri. Ortam: OBS_DATABASE_URL veya OBS_DB_*."""
from __future__ import annotations

import os
import random
import sys
from datetime import date, timedelta

import psycopg2
from faker import Faker
from psycopg2.extras import execute_batch

# --- yapılandırma ---
STUDENT_COUNT = int(os.environ.get("OBS_SEED_STUDENTS", "100000"))
TARGET_NOTLAR = int(os.environ.get("OBS_SEED_NOTLAR", "500000"))
TARGET_DEVAMSIZLIK = int(os.environ.get("OBS_SEED_DEVAMSIZLIK", "1000000"))

BATCH = 5000
OGRENCI_NO_START = int(os.environ.get("OBS_OGRENCI_NO_START", "100000000"))


def get_conn():
    url = os.environ.get("OBS_DATABASE_URL")
    if url:
        return psycopg2.connect(url)
    return psycopg2.connect(
        host=os.environ.get("OBS_DB_HOST", "localhost"),
        port=int(os.environ.get("OBS_DB_PORT", "15432")),
        dbname=os.environ.get("OBS_DB_NAME", "obs_test"),
        user=os.environ.get("OBS_DB_USER", "postgres"),
        password=os.environ.get("OBS_DB_PASSWORD", "postgres"),
    )


def main() -> int:
    try:
        fake = Faker("tr_TR")
    except Exception:
        fake = Faker()
    Faker.seed(42)
    random.seed(42)

    conn = get_conn()
    conn.autocommit = False
    cur = conn.cursor()

    print("Mevcut veriler temizleniyor (TRUNCATE)...")
    cur.execute(
        """
        TRUNCATE TABLE
            sistem_loglari,
            devamsizlik,
            notlar,
            ders_kayitlari,
            ogrenciler
        RESTART IDENTITY CASCADE;
        """
    )
    conn.commit()

    ders_kodlari = [f"DERS{i:03d}" for i in range(1, 201)]
    donemler = ["2023-1", "2023-2", "2024-1", "2024-2", "2025-1"]

    print(f"{STUDENT_COUNT} öğrenci üretiliyor...")
    students = []
    used_tckn: set[str] = set()
    for i in range(STUDENT_COUNT):
        no = OGRENCI_NO_START + i
        while True:
            t = fake.numerify(text="###########")[:11].zfill(11)
            if t not in used_tckn:
                used_tckn.add(t)
                break
        students.append((t, no, fake.first_name(), fake.last_name()))

    execute_batch(
        cur,
        """
        INSERT INTO ogrenciler (tckn, ogrenci_no, ad, soyad)
        VALUES (%s, %s, %s, %s)
        """,
        students,
        page_size=BATCH,
    )
    conn.commit()
    print("Öğrenciler tamam.")

    # Ders kayıtları: her öğrenciye 2–8 ders
    print("Ders kayıtları yazılıyor...")
    dk_rows = []
    for tckn, no, _, _ in students:
        n = random.randint(2, 8)
        picks = random.sample(ders_kodlari, min(n, len(ders_kodlari)))
        for dk in picks:
            dk_rows.append((no, dk, random.choice(donemler)))
        if len(dk_rows) >= BATCH:
            execute_batch(
                cur,
                """
                INSERT INTO ders_kayitlari (ogrenci_no, ders_kodu, donem)
                VALUES (%s, %s, %s)
                """,
                dk_rows,
                page_size=BATCH,
            )
            conn.commit()
            dk_rows.clear()
    if dk_rows:
        execute_batch(
            cur,
            """
            INSERT INTO ders_kayitlari (ogrenci_no, ders_kodu, donem)
            VALUES (%s, %s, %s)
            """,
            dk_rows,
            page_size=BATCH,
        )
        conn.commit()

    # Notlar: hedef sayıya yaklaşana kadar rastgele öğrenci + mevcut ders çifti
    print(f"Notlar hedefi ~{TARGET_NOTLAR}...")
    cur.execute("SELECT ogrenci_no, ders_kodu FROM ders_kayitlari")
    pairs = cur.fetchall()
    if not pairs:
        print("Ders kaydı yok, not üretilemedi.", file=sys.stderr)
        return 1
    not_rows = []
    for _ in range(TARGET_NOTLAR):
        no, dk = random.choice(pairs)
        not_rows.append((no, dk, random.randint(0, 100), random.randint(0, 100)))
        if len(not_rows) >= BATCH:
            execute_batch(
                cur,
                """
                INSERT INTO notlar (ogrenci_no, ders_kodu, vize, final)
                VALUES (%s, %s, %s, %s)
                """,
                not_rows,
                page_size=BATCH,
            )
            conn.commit()
            not_rows.clear()
    if not_rows:
        execute_batch(
            cur,
            """
            INSERT INTO notlar (ogrenci_no, ders_kodu, vize, final)
            VALUES (%s, %s, %s, %s)
            """,
            not_rows,
            page_size=BATCH,
        )
        conn.commit()

    # Devamsızlık: rastgele öğrenci + tarih
    print(f"Devamsızlık hedefi ~{TARGET_DEVAMSIZLIK}...")
    durumlar = ["geldi", "gelmedi", "mazeretli", "raporlu"]
    start_d = date(2022, 1, 1)
    dev_rows = []
    nos = [s[1] for s in students]
    for _ in range(TARGET_DEVAMSIZLIK):
        no = random.choice(nos)
        d = start_d + timedelta(days=random.randint(0, 1200))
        dev_rows.append((no, d, random.choice(durumlar)))
        if len(dev_rows) >= BATCH:
            execute_batch(
                cur,
                """
                INSERT INTO devamsizlik (ogrenci_no, tarih, durum)
                VALUES (%s, %s, %s)
                """,
                dev_rows,
                page_size=BATCH,
            )
            conn.commit()
            dev_rows.clear()
    if dev_rows:
        execute_batch(
            cur,
            """
            INSERT INTO devamsizlik (ogrenci_no, tarih, durum)
            VALUES (%s, %s, %s)
            """,
            dev_rows,
            page_size=BATCH,
        )
        conn.commit()

    cur.execute("SELECT COUNT(*) FROM ogrenciler")
    c_o = cur.fetchone()[0]
    cur.execute("SELECT COUNT(*) FROM ders_kayitlari")
    c_d = cur.fetchone()[0]
    cur.execute("SELECT COUNT(*) FROM notlar")
    c_n = cur.fetchone()[0]
    cur.execute("SELECT COUNT(*) FROM devamsizlik")
    c_dev = cur.fetchone()[0]

    cur.close()
    conn.close()

    print("--- Özet ---")
    print(f"  ogrenciler:    {c_o}")
    print(f"  ders_kayitlari:{c_d}")
    print(f"  notlar:        {c_n}")
    print(f"  devamsizlik:   {c_dev}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
