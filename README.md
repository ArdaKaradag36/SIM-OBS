# SIM-OBS — Öğrenci bilgi paneli (simülasyon)

Bu depo, **dashboard’lı kurumsal bilgi sistemlerinde** sık karşılaşılan senaryoları uçtan uca denemek için hazırlanmış **simülasyon projesidir**: veritabanında kimlik veya anahtar alanların güncellenmesi, dağınık tablolarda **eşleşme / çakışma riskinin** yönetimi, **tek transaction** ile tutarlı güncelleme, başarısızlıkta **geri alma**, arayüzden gelen isteklerin **anlamlı yanıt ve hata** ile sonuçlanması ve **büyük hacimli örnek veri** altında panel davranışının gözlemlenmesi. Üretim kodu değil; eğitim, POC ve teknik sunum amaçlıdır.

Özetle: PostgreSQL’de öğrenci, ders kaydı, not, devamsızlık ve işlem logları tutulur; **öğrenci numarası** değişimi ilişkili tablolara **tek transaction** ile yayılır, çakışan hedef numara kontrol edilir.

**Stack:** PostgreSQL · ASP.NET Core 8 (`SimObs`) · Npgsql · Python (Faker) · statik web arayüzü.

## İlk defa kurulum

Aşağıdaki adımlar depoyu ilk kez indiren ve çalıştıran biri içindir. Komutları **proje kökünden** (`SIM-OBS/`) verdiğiniz varsayılır.

**Gereksinimler:** [Docker](https://docs.docker.com/get-docker/) (Compose dahil), [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0), örnek veri üretmek için Python 3. `psql` yoksa Docker içinden de şema çalıştırılabilir (aşağıda).

1. **Veritabanı konteyneri** — PostgreSQL’i ayağa kaldırır; veritabanı adı `simobs`, varsayılan host portu **15433** (içeride 5432).

   ```bash
   docker compose up -d
   ```

2. **Şema** — tabloları oluşturur. `psql` kuruluysa:

   ```bash
   PGPASSWORD=postgres psql -h localhost -p 15433 -U postgres -d simobs -f database/schema.sql
   ```

   `psql` yoksa örnek:

   ```bash
   docker compose exec -T postgres psql -U postgres -d simobs < database/schema.sql
   ```

3. **(İsteğe bağlı) Örnek veri** — panelde dolu listeler için:

   ```bash
   cd scripts
   python3 -m venv .venv
   source .venv/bin/activate   # Windows: .venv\Scripts\activate
   pip install -r requirements.txt
   python seed_data.py
   cd ..
   ```

   Hacim ve bağlantı için ortam değişkenleri: `SIMOBS_SEED_STUDENTS`, `SIMOBS_SEED_NOTLAR`, `SIMOBS_SEED_DEVAMSIZLIK`, `SIMOBS_DATABASE_URL`, `SIMOBS_DB_*` (varsayılan port `15433`).

4. **API ve arayüz** — statik UI API ile aynı kökten sunulur:

   ```bash
   cd src/SimObs
   dotnet run --urls http://localhost:5227
   ```

5. Tarayıcıda **`http://localhost:5227`** adresini açın. Swagger (geliştirme): `/swagger`.

**Sorun giderme**

- **`Bind for ... 15433 failed`** — 15433 başka bir süreçte; `docker-compose.yml` içindeki host portunu (ör. `15434:5432`) değiştirip `src/SimObs/appsettings*.json` ve `scripts/seed_data.py` içindeki portu aynı yapın.
- **Sayfalarda 500 / veritabanı yok** — önce `docker compose up -d`, ardından şema adımını çalıştırın. API, `appsettings.json` içindeki `ConnectionStrings:DefaultConnection` ile aynı host/port/kullanıcıya bağlanmalıdır.

## Kurulum (özet)

1. `docker compose up -d` — host portu **15433**, veritabanı **simobs**.
2. Şema: yukarıdaki `psql` veya `docker compose exec` komutu.
3. İsteğe bağlı örnek veri: `scripts` içinde venv + `pip install -r requirements.txt` + `python seed_data.py`.
4. `cd src/SimObs && dotnet run --urls http://localhost:5227`

Bağlantı: `ConnectionStrings:DefaultConnection` veya ortamda `ConnectionStrings__DefaultConnection`. Arayüzü API ile aynı kökten açın; gerekirse `wwwroot/index.html` içinde `meta name="simobs-api-base"` ile API adresini verin.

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
