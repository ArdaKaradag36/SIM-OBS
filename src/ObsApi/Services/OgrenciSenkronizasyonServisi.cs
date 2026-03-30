using Npgsql;

namespace ObsApi.Services;

public sealed class OgrenciSenkronizasyonServisi
{
    private readonly string _connectionString;

    public OgrenciSenkronizasyonServisi(IConfiguration configuration)
    {
        _connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("ConnectionStrings:DefaultConnection eksik.");
    }

    public async Task<OgrenciDurumDto?> OgrenciAraAsync(string? tckn, long? ogrenciNo, CancellationToken ct = default)
    {
        await using var conn = new NpgsqlConnection(_connectionString);
        await conn.OpenAsync(ct);

        string? rowTckn = null;
        long? rowNo = null;
        string? ad = null;
        string? soyad = null;

        if (!string.IsNullOrWhiteSpace(tckn))
        {
            tckn = tckn.Trim();
            await using var cmd = new NpgsqlCommand(
                "SELECT tckn, ogrenci_no, ad, soyad FROM ogrenciler WHERE tckn = @tckn LIMIT 1",
                conn);
            cmd.Parameters.AddWithValue("tckn", tckn);
            await using var r = await cmd.ExecuteReaderAsync(ct);
            if (!await r.ReadAsync(ct)) return null;
            rowTckn = r.GetString(0);
            rowNo = r.GetInt64(1);
            ad = r.GetString(2);
            soyad = r.GetString(3);
        }
        else if (ogrenciNo.HasValue)
        {
            await using var cmd = new NpgsqlCommand(
                "SELECT tckn, ogrenci_no, ad, soyad FROM ogrenciler WHERE ogrenci_no = @no LIMIT 1",
                conn);
            cmd.Parameters.AddWithValue("no", ogrenciNo.Value);
            await using var r = await cmd.ExecuteReaderAsync(ct);
            if (!await r.ReadAsync(ct)) return null;
            rowTckn = r.GetString(0);
            rowNo = r.GetInt64(1);
            ad = r.GetString(2);
            soyad = r.GetString(3);
        }
        else
        {
            return null;
        }

        long dersKayit = await CountAsync(conn, "SELECT COUNT(*)::bigint FROM ders_kayitlari WHERE ogrenci_no = @no", rowNo!.Value, ct);
        long notlar = await CountAsync(conn, "SELECT COUNT(*)::bigint FROM notlar WHERE ogrenci_no = @no", rowNo.Value, ct);
        long devamsizlik = await CountAsync(conn, "SELECT COUNT(*)::bigint FROM devamsizlik WHERE ogrenci_no = @no", rowNo.Value, ct);

        return new OgrenciDurumDto(rowTckn!, rowNo.Value, ad!, soyad!, dersKayit, notlar, devamsizlik);
    }

    private static async Task<long> CountAsync(NpgsqlConnection conn, string sql, long ogrenciNo, CancellationToken ct)
    {
        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("no", ogrenciNo);
        var o = await cmd.ExecuteScalarAsync(ct);
        return o is long l ? l : Convert.ToInt64(o);
    }

    public async Task<SenkronSonucDto> SenkronizeEtAsync(
        long eskiOgrenciNo,
        long yeniOgrenciNo,
        string islemYapan,
        CancellationToken ct = default)
    {
        if (eskiOgrenciNo == yeniOgrenciNo)
        {
            return new SenkronSonucDto(false, "Eski ve yeni öğrenci numarası aynı olamaz.", null, null, null, null, null);
        }

        await using var conn = new NpgsqlConnection(_connectionString);
        await conn.OpenAsync(ct);
        await using var tx = await conn.BeginTransactionAsync(ct);

        string? tckn;
        await using (var sel = new NpgsqlCommand(
                         "SELECT tckn FROM ogrenciler WHERE ogrenci_no = @eski FOR UPDATE",
                         conn,
                         (NpgsqlTransaction)tx))
        {
            sel.Parameters.AddWithValue("eski", eskiOgrenciNo);
            await using var reader = await sel.ExecuteReaderAsync(ct);
            if (!await reader.ReadAsync(ct))
            {
                await tx.RollbackAsync(ct);
                return new SenkronSonucDto(false, "Bu öğrenci numarasına sahip kayıt bulunamadı.", null, null, null, null, null);
            }

            tckn = reader.GetString(0);
        }

        await using (var chk = new NpgsqlCommand(
                         "SELECT 1 FROM ogrenciler WHERE ogrenci_no = @yeni AND tckn <> @tckn LIMIT 1",
                         conn,
                         (NpgsqlTransaction)tx))
        {
            chk.Parameters.AddWithValue("yeni", yeniOgrenciNo);
            chk.Parameters.AddWithValue("tckn", tckn!);
            var exists = await chk.ExecuteScalarAsync(ct);
            if (exists != null)
            {
                await tx.RollbackAsync(ct);
                return new SenkronSonucDto(false, "Yeni öğrenci numarası başka bir öğrenci tarafından kullanılıyor.", null, null, null, null, null);
            }
        }

        long ders;
        long not;
        long dev;

        await using (var u1 = new NpgsqlCommand(
                         "UPDATE ders_kayitlari SET ogrenci_no = @yeni WHERE ogrenci_no = @eski",
                         conn,
                         (NpgsqlTransaction)tx))
        {
            u1.Parameters.AddWithValue("eski", eskiOgrenciNo);
            u1.Parameters.AddWithValue("yeni", yeniOgrenciNo);
            ders = await u1.ExecuteNonQueryAsync(ct);
        }

        await using (var u2 = new NpgsqlCommand(
                         "UPDATE notlar SET ogrenci_no = @yeni WHERE ogrenci_no = @eski",
                         conn,
                         (NpgsqlTransaction)tx))
        {
            u2.Parameters.AddWithValue("eski", eskiOgrenciNo);
            u2.Parameters.AddWithValue("yeni", yeniOgrenciNo);
            not = await u2.ExecuteNonQueryAsync(ct);
        }

        await using (var u3 = new NpgsqlCommand(
                         "UPDATE devamsizlik SET ogrenci_no = @yeni WHERE ogrenci_no = @eski",
                         conn,
                         (NpgsqlTransaction)tx))
        {
            u3.Parameters.AddWithValue("eski", eskiOgrenciNo);
            u3.Parameters.AddWithValue("yeni", yeniOgrenciNo);
            dev = await u3.ExecuteNonQueryAsync(ct);
        }

        await using (var u4 = new NpgsqlCommand(
                         "UPDATE ogrenciler SET ogrenci_no = @yeni WHERE ogrenci_no = @eski AND tckn = @tckn",
                         conn,
                         (NpgsqlTransaction)tx))
        {
            u4.Parameters.AddWithValue("eski", eskiOgrenciNo);
            u4.Parameters.AddWithValue("yeni", yeniOgrenciNo);
            u4.Parameters.AddWithValue("tckn", tckn!);
            var ana = await u4.ExecuteNonQueryAsync(ct);
            if (ana != 1)
            {
                await tx.RollbackAsync(ct);
                return new SenkronSonucDto(false, "Ana tablo güncellenemedi (beklenmeyen durum).", null, null, null, null, null);
            }
        }

        var ozet = $"ogrenci_no: {eskiOgrenciNo} -> {yeniOgrenciNo}";
        await using (var log = new NpgsqlCommand(
                         """
                         INSERT INTO sistem_loglari (islem_yapan, degisen_veri, eski, yeni, mesaj)
                         VALUES (@kim, @alan, @eski, @yeni, @mesaj)
                         """,
                         conn,
                         (NpgsqlTransaction)tx))
        {
            log.Parameters.AddWithValue("kim", islemYapan);
            log.Parameters.AddWithValue("alan", "ogrenci_no");
            log.Parameters.AddWithValue("eski", eskiOgrenciNo.ToString());
            log.Parameters.AddWithValue("yeni", yeniOgrenciNo.ToString());
            log.Parameters.AddWithValue("mesaj", "İşlem başarıyla senkronize edildi.");
            await log.ExecuteNonQueryAsync(ct);
        }

        await tx.CommitAsync(ct);

        return new SenkronSonucDto(
            true,
            "İşlem başarıyla senkronize edildi.",
            1,
            ders,
            not,
            dev,
            ozet);
    }
}

public sealed record OgrenciDurumDto(
    string Tckn,
    long OgrenciNo,
    string Ad,
    string Soyad,
    long DersKayitSayisi,
    long NotSayisi,
    long DevamsizlikSayisi);

public sealed record SenkronSonucDto(
    bool Basarili,
    string Mesaj,
    long? AnaTabloGuncellenen,
    long? DersKayitlariGuncellenen,
    long? NotlarGuncellenen,
    long? DevamsizlikGuncellenen,
    string? Ozet);
