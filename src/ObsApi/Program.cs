using ObsApi.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddSingleton<OgrenciSenkronizasyonServisi>();
builder.Services.AddSingleton<ObsVeriServisi>();
builder.Services.AddCors(o =>
{
    o.AddDefaultPolicy(p =>
    {
        p.AllowAnyOrigin().AllowAnyMethod().AllowAnyHeader();
    });
});

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseCors();
if (!app.Environment.IsDevelopment())
    app.UseHttpsRedirection();

app.UseDefaultFiles();
app.UseStaticFiles();

var api = app.MapGroup("/api");

api.MapGet("/ogrenci/lookup", async (
    string? tckn,
    long? ogrenciNo,
    OgrenciSenkronizasyonServisi svc,
    CancellationToken ct) =>
{
    if (string.IsNullOrWhiteSpace(tckn) && !ogrenciNo.HasValue)
        return Results.BadRequest(new { error = "tckn veya ogrenciNo gerekli." });

    var r = await svc.OgrenciAraAsync(tckn, ogrenciNo, ct);
    return r is null ? Results.NotFound(new { error = "Kayıt bulunamadı." }) : Results.Ok(r);
})
.WithOpenApi()
.WithName("OgrenciLookup");

api.MapPost("/ogrenci/sync-ogrenci-no", async (
    SenkronIstek body,
    OgrenciSenkronizasyonServisi svc,
    CancellationToken ct) =>
{
    if (string.IsNullOrWhiteSpace(body.IslemYapan))
        return Results.BadRequest(new { error = "islemYapan zorunlu." });

    var r = await svc.SenkronizeEtAsync(body.EskiOgrenciNo, body.YeniOgrenciNo, body.IslemYapan.Trim(), ct);
    return r.Basarili ? Results.Ok(r) : Results.BadRequest(r);
})
.WithOpenApi()
.WithName("OgrenciSync");

var obs = api.MapGroup("/obs");

obs.MapGet("/ozet", async (ObsVeriServisi v, CancellationToken ct) =>
    Results.Ok(await v.OzetAsync(ct)))
    .WithName("ObsOzet");

obs.MapGet("/ogrenciler", async (
    string? q,
    int? sayfa,
    int? sayfaBoyutu,
    ObsVeriServisi v,
    CancellationToken ct) =>
    Results.Ok(await v.OgrencilerListeAsync(q, sayfa ?? 1, sayfaBoyutu ?? 25, ct)))
    .WithName("ObsOgrenciler");

obs.MapGet("/ogrenciler/{ogrenciNo:long}/profil", async (
    long ogrenciNo,
    ObsVeriServisi v,
    CancellationToken ct) =>
{
    var p = await v.OgrenciProfilAsync(ogrenciNo, ct);
    return p is null ? Results.NotFound() : Results.Ok(p);
})
.WithName("ObsOgrenciProfil");

obs.MapGet("/ogrenciler/{ogrenciNo:long}/ders-kayitlari", async (
    long ogrenciNo,
    int? sayfa,
    int? sayfaBoyutu,
    ObsVeriServisi v,
    CancellationToken ct) =>
    Results.Ok(await v.OgrenciDersKayitlariAsync(ogrenciNo, sayfa ?? 1, sayfaBoyutu ?? 25, ct)))
    .WithName("ObsOgrenciDers");

obs.MapGet("/ogrenciler/{ogrenciNo:long}/notlar", async (
    long ogrenciNo,
    int? sayfa,
    int? sayfaBoyutu,
    ObsVeriServisi v,
    CancellationToken ct) =>
    Results.Ok(await v.OgrenciNotlarAsync(ogrenciNo, sayfa ?? 1, sayfaBoyutu ?? 25, ct)))
    .WithName("ObsOgrenciNotlar");

obs.MapGet("/ogrenciler/{ogrenciNo:long}/devamsizlik", async (
    long ogrenciNo,
    int? sayfa,
    int? sayfaBoyutu,
    ObsVeriServisi v,
    CancellationToken ct) =>
    Results.Ok(await v.OgrenciDevamsizlikAsync(ogrenciNo, sayfa ?? 1, sayfaBoyutu ?? 25, ct)))
    .WithName("ObsOgrenciDevamsizlik");

obs.MapGet("/ders-kayitlari", async (
    string? q,
    long? ogrenciNo,
    int? sayfa,
    int? sayfaBoyutu,
    ObsVeriServisi v,
    CancellationToken ct) =>
    Results.Ok(await v.DersKayitlariGenelAsync(q, ogrenciNo, sayfa ?? 1, sayfaBoyutu ?? 25, ct)))
    .WithName("ObsDersGenel");

obs.MapGet("/notlar", async (
    string? q,
    long? ogrenciNo,
    int? sayfa,
    int? sayfaBoyutu,
    ObsVeriServisi v,
    CancellationToken ct) =>
    Results.Ok(await v.NotlarGenelAsync(q, ogrenciNo, sayfa ?? 1, sayfaBoyutu ?? 25, ct)))
    .WithName("ObsNotlarGenel");

obs.MapGet("/devamsizlik", async (
    string? q,
    long? ogrenciNo,
    int? sayfa,
    int? sayfaBoyutu,
    ObsVeriServisi v,
    CancellationToken ct) =>
    Results.Ok(await v.DevamsizlikGenelAsync(q, ogrenciNo, sayfa ?? 1, sayfaBoyutu ?? 25, ct)))
    .WithName("ObsDevamsizlikGenel");

obs.MapGet("/sistem-loglari", async (
    int? sayfa,
    int? sayfaBoyutu,
    ObsVeriServisi v,
    CancellationToken ct) =>
    Results.Ok(await v.SistemLoglariAsync(sayfa ?? 1, sayfaBoyutu ?? 25, ct)))
    .WithName("ObsLoglar");

app.MapFallbackToFile("index.html");

app.Run();

internal sealed record SenkronIstek(long EskiOgrenciNo, long YeniOgrenciNo, string IslemYapan);
