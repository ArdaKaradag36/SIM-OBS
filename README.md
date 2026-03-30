# OBS-TESTING — Öğrenci bilgi paneli

Bu depo, **dashboard’lı kurumsal bilgi sistemlerinde** sık karşılaşılan senaryoları uçtan uca denemek için hazırlanmış **simülasyon projesidir**: veritabanında kimlik veya anahtar alanların güncellenmesi, dağınık tablolarda **eşleşme / çakışma riskinin** yönetimi, **tek transaction** ile tutarlı güncelleme, başarısızlıkta **geri alma**, arayüzden gelen isteklerin **anlamlı yanıt ve hata** ile sonuçlanması ve **büyük hacimli örnek veri** altında panel davranışının gözlemlenmesi. Üretim kodu değil; eğitim, POC ve teknik sunum amaçlıdır.

Özetle: PostgreSQL’de öğrenci, ders kaydı, not, devamsızlık ve işlem logları tutulur; **öğrenci numarası** değişimi ilişkili tablolara **tek transaction** ile yayılır, çakışan hedef numara kontrol edilir.

**Stack:** PostgreSQL · ASP.NET Core 8 · Npgsql · Python (Faker) ile örnek veri üretimi · statik web arayüzü (`wwwroot`).

## Kurulum

1. PostgreSQL (Docker): `docker compose up -d` — varsayılan port **15432**.
2. Şema: `psql -h localhost -p 15432 -U postgres -d obs_test -f database/schema.sql`
3. Örnek veri: `cd scripts && python3 -m venv .venv && source .venv/bin/activate && pip install -r requirements.txt && python seed_data.py`  
   Boyutlar: `OBS_SEED_STUDENTS`, `OBS_SEED_NOTLAR`, `OBS_SEED_DEVAMSIZLIK`, `OBS_DATABASE_URL` / `OBS_DB_PORT`.
4. API: `cd src/ObsApi && dotnet run --urls http://localhost:5227` → tarayıcı: `http://localhost:5227/`

Bağlantı: `ConnectionStrings:DefaultConnection` (`appsettings.json`) veya `ConnectionStrings__DefaultConnection`. Arayüzü statik dosya sunucusuyla açmayın; API ile aynı origin gerekir. Gerekirse `wwwroot/index.html` içinde `meta name="obs-api-base"` ile API kökünü verin.

## HTTP API

| Yöntem | Yol |
|--------|-----|
| GET | `/api/ogrenci/lookup?tckn=` veya `&ogrenciNo=` |
| POST | `/api/ogrenci/sync-ogrenci-no` — `{ eskiOgrenciNo, yeniOgrenciNo, islemYapan }` |
| GET | `/api/obs/ozet` |
| GET | `/api/obs/ogrenciler?q=&sayfa=&sayfaBoyutu=` |
| GET | `/api/obs/ogrenciler/{no}/profil` |
| GET | `/api/obs/ogrenciler/{no}/ders-kayitlari` · `/notlar` · `/devamsizlik` |
| GET | `/api/obs/ders-kayitlari` · `/notlar` · `/devamsizlik` · `/sistem-loglari` (sorgu parametreleri: `q`, `ogrenciNo`, `sayfa`, `sayfaBoyutu`) |

Swagger (Development): `/swagger`.

## GitHub

Portföy veya teknik paylaşım için uygundur; README + net yapı + `docker-compose` ile klonlayıp çalıştırılabilir. **Public** depoda gerçek şifre kullanmayın; yerelde `ConnectionStrings__DefaultConnection` veya `appsettings.*.local.json` (git’e eklenmez) ile yönetin. Yerel `appsettings.json` içindeki örnek parola yalnızca Docker’daki varsayılan demo kullanıcı içindir.
