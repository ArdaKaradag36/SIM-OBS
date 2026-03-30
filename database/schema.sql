-- PostgreSQL. İlişkisel FK tanımlı değildir (örnek senaryo).

CREATE TABLE IF NOT EXISTS ogrenciler (
    tckn            VARCHAR(11) PRIMARY KEY,
    ogrenci_no      BIGINT NOT NULL UNIQUE,
    ad              VARCHAR(100) NOT NULL,
    soyad           VARCHAR(100) NOT NULL
);

CREATE INDEX IF NOT EXISTS idx_ogrenciler_ogrenci_no ON ogrenciler (ogrenci_no);

CREATE TABLE IF NOT EXISTS ders_kayitlari (
    kayit_id        BIGSERIAL PRIMARY KEY,
    ogrenci_no      BIGINT NOT NULL,
    ders_kodu       VARCHAR(20) NOT NULL,
    donem           VARCHAR(20) NOT NULL
);

CREATE INDEX IF NOT EXISTS idx_ders_kayitlari_ogrenci_no ON ders_kayitlari (ogrenci_no);

CREATE TABLE IF NOT EXISTS notlar (
    not_id          BIGSERIAL PRIMARY KEY,
    ogrenci_no      BIGINT NOT NULL,
    ders_kodu       VARCHAR(20) NOT NULL,
    vize            SMALLINT,
    final           SMALLINT
);

CREATE INDEX IF NOT EXISTS idx_notlar_ogrenci_no ON notlar (ogrenci_no);

CREATE TABLE IF NOT EXISTS devamsizlik (
    devamsizlik_id  BIGSERIAL PRIMARY KEY,
    ogrenci_no      BIGINT NOT NULL,
    tarih           DATE NOT NULL,
    durum           VARCHAR(20) NOT NULL
);

CREATE INDEX IF NOT EXISTS idx_devamsizlik_ogrenci_no ON devamsizlik (ogrenci_no);

CREATE TABLE IF NOT EXISTS sistem_loglari (
    log_id          BIGSERIAL PRIMARY KEY,
    islem_yapan     VARCHAR(200) NOT NULL,
    degisen_veri    VARCHAR(100) NOT NULL,
    eski            TEXT,
    yeni            TEXT,
    tarih           TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    mesaj           TEXT
);

CREATE INDEX IF NOT EXISTS idx_sistem_loglari_tarih ON sistem_loglari (tarih DESC);
