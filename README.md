# SIM-OBS — Öğrenci bilgi paneli (simülasyon)

Bu depo, **dashboard’lı kurumsal bilgi sistemlerinde** sık karşılaşılan senaryoları uçtan uca denemek için hazırlanmış **simülasyon projesidir**: veritabanında kimlik veya anahtar alanların güncellenmesi, dağınık tablolarda **eşleşme / çakışma riskinin** yönetimi, **tek transaction** ile tutarlı güncelleme, başarısızlıkta **geri alma**, arayüzden gelen isteklerin **anlamlı yanıt ve hata** ile sonuçlanması ve **büyük hacimli örnek veri** altında panel davranışının gözlemlenmesi. Üretim kodu değil; eğitim, POC ve teknik sunum amaçlıdır.

Özetle: PostgreSQL’de öğrenci, ders kaydı, not, devamsızlık ve işlem logları tutulur; **öğrenci numarası** değişimi ilişkili tablolara **tek transaction** ile yayılır, çakışan hedef numara kontrol edilir.

**Stack:** PostgreSQL · ASP.NET Core 8 (`SimObs`) · Npgsql · Python (Faker) · statik web arayüzü.

## Kurulum

1. PostgreSQL (Docker): `docker compose up -d` — port **15432**, veritabanı adı **simobs**.
2. Şema: `psql -h localhost -p 15432 -U postgres -d simobs -f database/schema.sql`
3. Örnek veri: `cd scripts && python3 -m venv .venv && source .venv/bin/activate && pip install -r requirements.txt && python seed_data.py`  
   Ortam: `SIMOBS_SEED_STUDENTS`, `SIMOBS_SEED_NOTLAR`, `SIMOBS_SEED_DEVAMSIZLIK`, `SIMOBS_DATABASE_URL`, `SIMOBS_DB_*`.
4. API: `cd src/SimObs && dotnet run --urls http://localhost:5227` → `http://localhost:5227/`

Bağlantı: `ConnectionStrings:DefaultConnection` veya `ConnectionStrings__DefaultConnection`. Arayüzü API ile aynı kökten açın; gerekirse `wwwroot/index.html` içinde `meta name="simobs-api-base"` ile API adresini verin.

## HTTP API

| Yöntem | Yol |
|--------|-----|
| GET | `/api/ogrenci/lookup?tckn=` veya `&ogrenciNo=` |
| POST | `/api/ogrenci/sync-ogrenci-no` — `{ eskiOgrenciNo, yeniOgrenciNo, islemYapan }` |
| GET | `/api/obs/ozet` |
| GET | `/api/obs/ogrenciler?q=&sayfa=&sayfaBoyutu=` |
| GET | `/api/obs/ogrenciler/{no}/profil` |
| GET | `/api/obs/ogrenciler/{no}/ders-kayitlari` · `/notlar` · `/devamsizlik` |
| GET | `/api/obs/ders-kayitlari` · `/notlar` · `/devamsizlik` · `/sistem-loglari` (`q`, `ogrenciNo`, `sayfa`, `sayfaBoyutu`) |

Swagger (Development): `/swagger`.

## GitHub

Public depoda gerçek şifre kullanmayın; `ConnectionStrings__DefaultConnection` veya `appsettings.*.local.json` ile yönetin. `appsettings.json` içindeki örnek parola yalnızca Docker’daki demo kullanıcı içindir.
