using Npgsql;
using NpgsqlTypes;

namespace ObsApi.Services;

public sealed class ObsVeriServisi
{
    private readonly string _cs;
    private const int MaxSayfaBoyutu = 100;

    public ObsVeriServisi(IConfiguration configuration)
    {
        _cs = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("ConnectionStrings:DefaultConnection eksik.");
    }

    public async Task<OzetDto> OzetAsync(CancellationToken ct = default)
    {
        await using var conn = new NpgsqlConnection(_cs);
        await conn.OpenAsync(ct);
        async Task<long> C(string sql)
        {
            await using var cmd = new NpgsqlCommand(sql, conn);
            var o = await cmd.ExecuteScalarAsync(ct);
            return o is long l ? l : Convert.ToInt64(o);
        }

        return new OzetDto(
            await C("SELECT COUNT(*)::bigint FROM ogrenciler"),
            await C("SELECT COUNT(*)::bigint FROM ders_kayitlari"),
            await C("SELECT COUNT(*)::bigint FROM notlar"),
            await C("SELECT COUNT(*)::bigint FROM devamsizlik"),
            await C("SELECT COUNT(*)::bigint FROM sistem_loglari"));
    }

    public async Task<SayfaliListeDto<OgrenciSatirDto>> OgrencilerListeAsync(
        string? q,
        int sayfa,
        int sayfaBoyutu,
        CancellationToken ct = default)
    {
        sayfaBoyutu = Math.Clamp(sayfaBoyutu, 1, MaxSayfaBoyutu);
        sayfa = Math.Max(1, sayfa);
        var offset = (sayfa - 1) * sayfaBoyutu;

        await using var conn = new NpgsqlConnection(_cs);
        await conn.OpenAsync(ct);

        var pattern = BosMu(q) ? null : "%" + EscapeLike(q!.Trim()) + "%";

        const string where = """
            WHERE (@pattern IS NULL OR
              tckn ILIKE @pattern ESCAPE E'\\' OR
              CAST(ogrenci_no AS TEXT) LIKE @pattern ESCAPE E'\\' OR
              ad ILIKE @pattern ESCAPE E'\\' OR
              soyad ILIKE @pattern ESCAPE E'\\' OR
              (ad || ' ' || soyad) ILIKE @pattern ESCAPE E'\\')
            """;

        long toplam;
        await using (var c = new NpgsqlCommand($"SELECT COUNT(*)::bigint FROM ogrenciler {where}", conn))
        {
            c.Parameters.AddWithValue("pattern", NpgsqlDbType.Text, pattern is null ? DBNull.Value : pattern);
            var o = await c.ExecuteScalarAsync(ct);
            toplam = o is long l ? l : Convert.ToInt64(o);
        }

        var liste = new List<OgrenciSatirDto>();
        await using (var c = new NpgsqlCommand(
                         $"""
                         SELECT tckn, ogrenci_no, ad, soyad
                         FROM ogrenciler
                         {where}
                         ORDER BY ogrenci_no
                         LIMIT @lim OFFSET @off
                         """,
                         conn))
        {
            c.Parameters.AddWithValue("pattern", NpgsqlDbType.Text, pattern is null ? DBNull.Value : pattern);
            c.Parameters.AddWithValue("lim", sayfaBoyutu);
            c.Parameters.AddWithValue("off", offset);
            await using var r = await c.ExecuteReaderAsync(ct);
            while (await r.ReadAsync(ct))
            {
                liste.Add(new OgrenciSatirDto(
                    r.GetString(0),
                    r.GetInt64(1),
                    r.GetString(2),
                    r.GetString(3)));
            }
        }

        return new SayfaliListeDto<OgrenciSatirDto>(liste, toplam, sayfa, sayfaBoyutu);
    }

    public async Task<OgrenciProfilDto?> OgrenciProfilAsync(long ogrenciNo, CancellationToken ct = default)
    {
        await using var conn = new NpgsqlConnection(_cs);
        await conn.OpenAsync(ct);

        string? tckn;
        string? ad;
        string? soyad;
        await using (var c = new NpgsqlCommand(
                         "SELECT tckn, ad, soyad FROM ogrenciler WHERE ogrenci_no = @no LIMIT 1",
                         conn))
        {
            c.Parameters.AddWithValue("no", ogrenciNo);
            await using var r = await c.ExecuteReaderAsync(ct);
            if (!await r.ReadAsync(ct)) return null;
            tckn = r.GetString(0);
            ad = r.GetString(1);
            soyad = r.GetString(2);
        }

        async Task<long> Cnt(string sql)
        {
            await using var c = new NpgsqlCommand(sql, conn);
            c.Parameters.AddWithValue("no", ogrenciNo);
            var o = await c.ExecuteScalarAsync(ct);
            return o is long l ? l : Convert.ToInt64(o);
        }

        return new OgrenciProfilDto(
            tckn!,
            ogrenciNo,
            ad!,
            soyad!,
            await Cnt("SELECT COUNT(*)::bigint FROM ders_kayitlari WHERE ogrenci_no = @no"),
            await Cnt("SELECT COUNT(*)::bigint FROM notlar WHERE ogrenci_no = @no"),
            await Cnt("SELECT COUNT(*)::bigint FROM devamsizlik WHERE ogrenci_no = @no"));
    }

    public async Task<SayfaliListeDto<DersKayitSatirDto>> OgrenciDersKayitlariAsync(
        long ogrenciNo,
        int sayfa,
        int sayfaBoyutu,
        CancellationToken ct = default)
    {
        sayfaBoyutu = Math.Clamp(sayfaBoyutu, 1, MaxSayfaBoyutu);
        sayfa = Math.Max(1, sayfa);
        var offset = (sayfa - 1) * sayfaBoyutu;

        await using var conn = new NpgsqlConnection(_cs);
        await conn.OpenAsync(ct);

        long toplam;
        await using (var c = new NpgsqlCommand(
                         "SELECT COUNT(*)::bigint FROM ders_kayitlari WHERE ogrenci_no = @no",
                         conn))
        {
            c.Parameters.AddWithValue("no", ogrenciNo);
            var o = await c.ExecuteScalarAsync(ct);
            toplam = o is long l ? l : Convert.ToInt64(o);
        }

        var liste = new List<DersKayitSatirDto>();
        await using (var c = new NpgsqlCommand(
                         """
                         SELECT kayit_id, ogrenci_no, ders_kodu, donem
                         FROM ders_kayitlari
                         WHERE ogrenci_no = @no
                         ORDER BY kayit_id
                         LIMIT @lim OFFSET @off
                         """,
                         conn))
        {
            c.Parameters.AddWithValue("no", ogrenciNo);
            c.Parameters.AddWithValue("lim", sayfaBoyutu);
            c.Parameters.AddWithValue("off", offset);
            await using var r = await c.ExecuteReaderAsync(ct);
            while (await r.ReadAsync(ct))
            {
                liste.Add(new DersKayitSatirDto(
                    r.GetInt64(0),
                    r.GetInt64(1),
                    r.GetString(2),
                    r.GetString(3)));
            }
        }

        return new SayfaliListeDto<DersKayitSatirDto>(liste, toplam, sayfa, sayfaBoyutu);
    }

    public async Task<SayfaliListeDto<NotSatirDto>> OgrenciNotlarAsync(
        long ogrenciNo,
        int sayfa,
        int sayfaBoyutu,
        CancellationToken ct = default)
    {
        sayfaBoyutu = Math.Clamp(sayfaBoyutu, 1, MaxSayfaBoyutu);
        sayfa = Math.Max(1, sayfa);
        var offset = (sayfa - 1) * sayfaBoyutu;

        await using var conn = new NpgsqlConnection(_cs);
        await conn.OpenAsync(ct);

        long toplam;
        await using (var c = new NpgsqlCommand(
                         "SELECT COUNT(*)::bigint FROM notlar WHERE ogrenci_no = @no",
                         conn))
        {
            c.Parameters.AddWithValue("no", ogrenciNo);
            var o = await c.ExecuteScalarAsync(ct);
            toplam = o is long l ? l : Convert.ToInt64(o);
        }

        var liste = new List<NotSatirDto>();
        await using (var c = new NpgsqlCommand(
                         """
                         SELECT not_id, ogrenci_no, ders_kodu, vize, final
                         FROM notlar
                         WHERE ogrenci_no = @no
                         ORDER BY not_id
                         LIMIT @lim OFFSET @off
                         """,
                         conn))
        {
            c.Parameters.AddWithValue("no", ogrenciNo);
            c.Parameters.AddWithValue("lim", sayfaBoyutu);
            c.Parameters.AddWithValue("off", offset);
            await using var r = await c.ExecuteReaderAsync(ct);
            while (await r.ReadAsync(ct))
            {
                liste.Add(new NotSatirDto(
                    r.GetInt64(0),
                    r.GetInt64(1),
                    r.GetString(2),
                    r.IsDBNull(3) ? null : r.GetInt16(3),
                    r.IsDBNull(4) ? null : r.GetInt16(4)));
            }
        }

        return new SayfaliListeDto<NotSatirDto>(liste, toplam, sayfa, sayfaBoyutu);
    }

    public async Task<SayfaliListeDto<DevamsizlikSatirDto>> OgrenciDevamsizlikAsync(
        long ogrenciNo,
        int sayfa,
        int sayfaBoyutu,
        CancellationToken ct = default)
    {
        sayfaBoyutu = Math.Clamp(sayfaBoyutu, 1, MaxSayfaBoyutu);
        sayfa = Math.Max(1, sayfa);
        var offset = (sayfa - 1) * sayfaBoyutu;

        await using var conn = new NpgsqlConnection(_cs);
        await conn.OpenAsync(ct);

        long toplam;
        await using (var c = new NpgsqlCommand(
                         "SELECT COUNT(*)::bigint FROM devamsizlik WHERE ogrenci_no = @no",
                         conn))
        {
            c.Parameters.AddWithValue("no", ogrenciNo);
            var o = await c.ExecuteScalarAsync(ct);
            toplam = o is long l ? l : Convert.ToInt64(o);
        }

        var liste = new List<DevamsizlikSatirDto>();
        await using (var c = new NpgsqlCommand(
                         """
                         SELECT devamsizlik_id, ogrenci_no, tarih, durum
                         FROM devamsizlik
                         WHERE ogrenci_no = @no
                         ORDER BY tarih DESC, devamsizlik_id DESC
                         LIMIT @lim OFFSET @off
                         """,
                         conn))
        {
            c.Parameters.AddWithValue("no", ogrenciNo);
            c.Parameters.AddWithValue("lim", sayfaBoyutu);
            c.Parameters.AddWithValue("off", offset);
            await using var r = await c.ExecuteReaderAsync(ct);
            while (await r.ReadAsync(ct))
            {
                liste.Add(new DevamsizlikSatirDto(
                    r.GetInt64(0),
                    r.GetInt64(1),
                    r.GetFieldValue<DateOnly>(2),
                    r.GetString(3)));
            }
        }

        return new SayfaliListeDto<DevamsizlikSatirDto>(liste, toplam, sayfa, sayfaBoyutu);
    }

    public async Task<SayfaliListeDto<DersKayitSatirDto>> DersKayitlariGenelAsync(
        string? q,
        long? ogrenciNo,
        int sayfa,
        int sayfaBoyutu,
        CancellationToken ct = default)
    {
        sayfaBoyutu = Math.Clamp(sayfaBoyutu, 1, MaxSayfaBoyutu);
        sayfa = Math.Max(1, sayfa);
        var offset = (sayfa - 1) * sayfaBoyutu;

        await using var conn = new NpgsqlConnection(_cs);
        await conn.OpenAsync(ct);

        var pattern = BosMu(q) ? null : "%" + EscapeLike(q!.Trim()) + "%";

        const string where = """
            WHERE (@ogrenci IS NULL OR ogrenci_no = @ogrenci)
              AND (@pattern IS NULL OR
                ders_kodu ILIKE @pattern ESCAPE E'\\' OR
                donem ILIKE @pattern ESCAPE E'\\' OR
                CAST(ogrenci_no AS TEXT) LIKE @pattern ESCAPE E'\\' OR
                CAST(kayit_id AS TEXT) LIKE @pattern ESCAPE E'\\')
            """;

        long toplam;
        await using (var c = new NpgsqlCommand($"SELECT COUNT(*)::bigint FROM ders_kayitlari {where}", conn))
        {
            c.Parameters.AddWithValue("ogrenci", NpgsqlDbType.Bigint, ogrenciNo.HasValue ? ogrenciNo.Value : DBNull.Value);
            c.Parameters.AddWithValue("pattern", NpgsqlDbType.Text, pattern is null ? DBNull.Value : pattern);
            var o = await c.ExecuteScalarAsync(ct);
            toplam = o is long l ? l : Convert.ToInt64(o);
        }

        var liste = new List<DersKayitSatirDto>();
        await using (var c = new NpgsqlCommand(
                         $"""
                         SELECT kayit_id, ogrenci_no, ders_kodu, donem
                         FROM ders_kayitlari
                         {where}
                         ORDER BY kayit_id DESC
                         LIMIT @lim OFFSET @off
                         """,
                         conn))
        {
            c.Parameters.AddWithValue("ogrenci", NpgsqlDbType.Bigint, ogrenciNo.HasValue ? ogrenciNo.Value : DBNull.Value);
            c.Parameters.AddWithValue("pattern", NpgsqlDbType.Text, pattern is null ? DBNull.Value : pattern);
            c.Parameters.AddWithValue("lim", sayfaBoyutu);
            c.Parameters.AddWithValue("off", offset);
            await using var r = await c.ExecuteReaderAsync(ct);
            while (await r.ReadAsync(ct))
            {
                liste.Add(new DersKayitSatirDto(
                    r.GetInt64(0),
                    r.GetInt64(1),
                    r.GetString(2),
                    r.GetString(3)));
            }
        }

        return new SayfaliListeDto<DersKayitSatirDto>(liste, toplam, sayfa, sayfaBoyutu);
    }

    public async Task<SayfaliListeDto<NotSatirDto>> NotlarGenelAsync(
        string? q,
        long? ogrenciNo,
        int sayfa,
        int sayfaBoyutu,
        CancellationToken ct = default)
    {
        sayfaBoyutu = Math.Clamp(sayfaBoyutu, 1, MaxSayfaBoyutu);
        sayfa = Math.Max(1, sayfa);
        var offset = (sayfa - 1) * sayfaBoyutu;

        await using var conn = new NpgsqlConnection(_cs);
        await conn.OpenAsync(ct);

        var pattern = BosMu(q) ? null : "%" + EscapeLike(q!.Trim()) + "%";

        const string where = """
            WHERE (@ogrenci IS NULL OR ogrenci_no = @ogrenci)
              AND (@pattern IS NULL OR
                ders_kodu ILIKE @pattern ESCAPE E'\\' OR
                CAST(ogrenci_no AS TEXT) LIKE @pattern ESCAPE E'\\' OR
                CAST(not_id AS TEXT) LIKE @pattern ESCAPE E'\\')
            """;

        long toplam;
        await using (var c = new NpgsqlCommand($"SELECT COUNT(*)::bigint FROM notlar {where}", conn))
        {
            c.Parameters.AddWithValue("ogrenci", NpgsqlDbType.Bigint, ogrenciNo.HasValue ? ogrenciNo.Value : DBNull.Value);
            c.Parameters.AddWithValue("pattern", NpgsqlDbType.Text, pattern is null ? DBNull.Value : pattern);
            var o = await c.ExecuteScalarAsync(ct);
            toplam = o is long l ? l : Convert.ToInt64(o);
        }

        var liste = new List<NotSatirDto>();
        await using (var c = new NpgsqlCommand(
                         $"""
                         SELECT not_id, ogrenci_no, ders_kodu, vize, final
                         FROM notlar
                         {where}
                         ORDER BY not_id DESC
                         LIMIT @lim OFFSET @off
                         """,
                         conn))
        {
            c.Parameters.AddWithValue("ogrenci", NpgsqlDbType.Bigint, ogrenciNo.HasValue ? ogrenciNo.Value : DBNull.Value);
            c.Parameters.AddWithValue("pattern", NpgsqlDbType.Text, pattern is null ? DBNull.Value : pattern);
            c.Parameters.AddWithValue("lim", sayfaBoyutu);
            c.Parameters.AddWithValue("off", offset);
            await using var r = await c.ExecuteReaderAsync(ct);
            while (await r.ReadAsync(ct))
            {
                liste.Add(new NotSatirDto(
                    r.GetInt64(0),
                    r.GetInt64(1),
                    r.GetString(2),
                    r.IsDBNull(3) ? null : r.GetInt16(3),
                    r.IsDBNull(4) ? null : r.GetInt16(4)));
            }
        }

        return new SayfaliListeDto<NotSatirDto>(liste, toplam, sayfa, sayfaBoyutu);
    }

    public async Task<SayfaliListeDto<DevamsizlikSatirDto>> DevamsizlikGenelAsync(
        string? q,
        long? ogrenciNo,
        int sayfa,
        int sayfaBoyutu,
        CancellationToken ct = default)
    {
        sayfaBoyutu = Math.Clamp(sayfaBoyutu, 1, MaxSayfaBoyutu);
        sayfa = Math.Max(1, sayfa);
        var offset = (sayfa - 1) * sayfaBoyutu;

        await using var conn = new NpgsqlConnection(_cs);
        await conn.OpenAsync(ct);

        var pattern = BosMu(q) ? null : "%" + EscapeLike(q!.Trim()) + "%";

        const string where = """
            WHERE (@ogrenci IS NULL OR ogrenci_no = @ogrenci)
              AND (@pattern IS NULL OR
                durum ILIKE @pattern ESCAPE E'\\' OR
                CAST(ogrenci_no AS TEXT) LIKE @pattern ESCAPE E'\\' OR
                CAST(devamsizlik_id AS TEXT) LIKE @pattern ESCAPE E'\\' OR
                CAST(tarih AS TEXT) LIKE @pattern ESCAPE E'\\')
            """;

        long toplam;
        await using (var c = new NpgsqlCommand($"SELECT COUNT(*)::bigint FROM devamsizlik {where}", conn))
        {
            c.Parameters.AddWithValue("ogrenci", NpgsqlDbType.Bigint, ogrenciNo.HasValue ? ogrenciNo.Value : DBNull.Value);
            c.Parameters.AddWithValue("pattern", NpgsqlDbType.Text, pattern is null ? DBNull.Value : pattern);
            var o = await c.ExecuteScalarAsync(ct);
            toplam = o is long l ? l : Convert.ToInt64(o);
        }

        var liste = new List<DevamsizlikSatirDto>();
        await using (var c = new NpgsqlCommand(
                         $"""
                         SELECT devamsizlik_id, ogrenci_no, tarih, durum
                         FROM devamsizlik
                         {where}
                         ORDER BY tarih DESC, devamsizlik_id DESC
                         LIMIT @lim OFFSET @off
                         """,
                         conn))
        {
            c.Parameters.AddWithValue("ogrenci", NpgsqlDbType.Bigint, ogrenciNo.HasValue ? ogrenciNo.Value : DBNull.Value);
            c.Parameters.AddWithValue("pattern", NpgsqlDbType.Text, pattern is null ? DBNull.Value : pattern);
            c.Parameters.AddWithValue("lim", sayfaBoyutu);
            c.Parameters.AddWithValue("off", offset);
            await using var r = await c.ExecuteReaderAsync(ct);
            while (await r.ReadAsync(ct))
            {
                liste.Add(new DevamsizlikSatirDto(
                    r.GetInt64(0),
                    r.GetInt64(1),
                    r.GetFieldValue<DateOnly>(2),
                    r.GetString(3)));
            }
        }

        return new SayfaliListeDto<DevamsizlikSatirDto>(liste, toplam, sayfa, sayfaBoyutu);
    }

    public async Task<SayfaliListeDto<SistemLogSatirDto>> SistemLoglariAsync(
        int sayfa,
        int sayfaBoyutu,
        CancellationToken ct = default)
    {
        sayfaBoyutu = Math.Clamp(sayfaBoyutu, 1, MaxSayfaBoyutu);
        sayfa = Math.Max(1, sayfa);
        var offset = (sayfa - 1) * sayfaBoyutu;

        await using var conn = new NpgsqlConnection(_cs);
        await conn.OpenAsync(ct);

        long toplam;
        await using (var c = new NpgsqlCommand("SELECT COUNT(*)::bigint FROM sistem_loglari", conn))
        {
            var o = await c.ExecuteScalarAsync(ct);
            toplam = o is long l ? l : Convert.ToInt64(o);
        }

        var liste = new List<SistemLogSatirDto>();
        await using (var c = new NpgsqlCommand(
                         """
                         SELECT log_id, islem_yapan, degisen_veri, eski, yeni, tarih, mesaj
                         FROM sistem_loglari
                         ORDER BY tarih DESC, log_id DESC
                         LIMIT @lim OFFSET @off
                         """,
                         conn))
        {
            c.Parameters.AddWithValue("lim", sayfaBoyutu);
            c.Parameters.AddWithValue("off", offset);
            await using var r = await c.ExecuteReaderAsync(ct);
            while (await r.ReadAsync(ct))
            {
                liste.Add(new SistemLogSatirDto(
                    r.GetInt64(0),
                    r.GetString(1),
                    r.GetString(2),
                    r.IsDBNull(3) ? null : r.GetString(3),
                    r.IsDBNull(4) ? null : r.GetString(4),
                    r.GetFieldValue<DateTimeOffset>(5),
                    r.IsDBNull(6) ? null : r.GetString(6)));
            }
        }

        return new SayfaliListeDto<SistemLogSatirDto>(liste, toplam, sayfa, sayfaBoyutu);
    }

    private static bool BosMu(string? s) => string.IsNullOrWhiteSpace(s);

    private static string EscapeLike(string s)
    {
        return s.Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("%", "\\%", StringComparison.Ordinal)
            .Replace("_", "\\_", StringComparison.Ordinal);
    }
}

public sealed record OzetDto(
    long OgrenciSayisi,
    long DersKayitSayisi,
    long NotSayisi,
    long DevamsizlikSayisi,
    long LogSayisi);

public sealed record SayfaliListeDto<T>(
    IReadOnlyList<T> Kayitlar,
    long Toplam,
    int Sayfa,
    int SayfaBoyutu);

public sealed record OgrenciSatirDto(string Tckn, long OgrenciNo, string Ad, string Soyad);

public sealed record OgrenciProfilDto(
    string Tckn,
    long OgrenciNo,
    string Ad,
    string Soyad,
    long DersKayitSayisi,
    long NotSayisi,
    long DevamsizlikSayisi);

public sealed record DersKayitSatirDto(long KayitId, long OgrenciNo, string DersKodu, string Donem);

public sealed record NotSatirDto(long NotId, long OgrenciNo, string DersKodu, short? Vize, short? Final);

public sealed record DevamsizlikSatirDto(long DevamsizlikId, long OgrenciNo, DateOnly Tarih, string Durum);

public sealed record SistemLogSatirDto(
    long LogId,
    string IslemYapan,
    string DegisenVeri,
    string? Eski,
    string? Yeni,
    DateTimeOffset Tarih,
    string? Mesaj);
