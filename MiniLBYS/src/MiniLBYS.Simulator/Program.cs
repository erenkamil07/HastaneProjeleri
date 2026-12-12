using System.Text.Json.Serialization;
using MiniLBYS.Simulator;

// Sanal laboratuvar cihazları. LBYS'nin cihaz portlarına TCP ile bağlanır; HTTP ile kumanda edilir (numune yükle, arıza ver).
var builder = WebApplication.CreateBuilder(args);
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddSingleton<SimDurumu>();

var ayarlar = builder.Configuration.GetSection("Cihazlar").Get<List<CihazAyari>>() ?? [];
foreach (var a in ayarlar)
{
    builder.Services.AddSingleton<SanalCihaz>(sp => a.Protokol == "HL7"
        ? ActivatorUtilities.CreateInstance<Hl7Cihazi>(sp, a)
        : ActivatorUtilities.CreateInstance<AstmCihazi>(sp, a));
}
builder.Services.AddHostedService(sp => new CihazBaslatici(sp.GetServices<SanalCihaz>()));

var app = builder.Build();
var sim = app.MapGroup("/sim");

SanalCihaz? Bul(IEnumerable<SanalCihaz> c, string kod) => c.FirstOrDefault(x => x.Ayar.Kod.Equals(kod, StringComparison.OrdinalIgnoreCase));

sim.MapGet("/cihazlar", (IEnumerable<SanalCihaz> cihazlar) => cihazlar.Select(c => new
{
    c.Ayar.Kod, c.Ayar.Ad, c.Ayar.Protokol, c.Ayar.Port, c.Durum, c.Bagli, c.Kapali, c.Bekleyen, c.Islenen, c.SonHata,
    Testler = c.Testler.Select(t => new { t.Kod, t.Ad, t.Birim }),
}));

sim.MapPost("/cihazlar/{kod}/numune", (string kod, NumuneYukleIstegi g, IEnumerable<SanalCihaz> cihazlar) =>
{
    var c = Bul(cihazlar, kod);
    if (c is null) return Results.NotFound();
    if (string.IsNullOrWhiteSpace(g.Barkod)) return Results.BadRequest(new { hata = "Barkod gerekli." });
    c.NumuneYukle(new NumuneIsi(g.Barkod.Trim(), g.Senaryo ?? Senaryo.Rastgele));
    return Results.Accepted();
});

sim.MapPost("/cihazlar/{kod}/guc", (string kod, GucIstegi g, IEnumerable<SanalCihaz> cihazlar) =>
{
    var c = Bul(cihazlar, kod);
    if (c is null) return Results.NotFound();
    c.Kapali = !g.Acik;
    return Results.NoContent();
});

sim.MapGet("/ariza", (SimDurumu d) => d.Ariza);
sim.MapPost("/ariza", (ArizaAyarlari a, SimDurumu d) =>
{
    d.Ariza.CerceveBozmaOrani = Math.Clamp(a.CerceveBozmaOrani, 0, 1);
    d.Ariza.KopmaOrani = Math.Clamp(a.KopmaOrani, 0, 1);
    return d.Ariza;
});

sim.MapGet("/log", (SimDurumu d, long? sonra) => d.Log(sonra ?? 0));

app.Run();

public record NumuneYukleIstegi(string Barkod, Senaryo? Senaryo);
public record GucIstegi(bool Acik);

/// <summary>Aynı türden birden çok cihaz olabildiği için BackgroundService'ler elle başlatılır.</summary>
sealed class CihazBaslatici(IEnumerable<SanalCihaz> cihazlar) : IHostedService
{
    public Task StartAsync(CancellationToken ct) => Task.WhenAll(cihazlar.Select(c => c.StartAsync(ct)));
    public Task StopAsync(CancellationToken ct) => Task.WhenAll(cihazlar.Select(c => c.StopAsync(ct)));
}
