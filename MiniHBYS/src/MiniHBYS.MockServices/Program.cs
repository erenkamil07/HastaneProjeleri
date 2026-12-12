using System.Text;
using MiniHBYS.Contracts.ENabiz;
using MiniHBYS.Contracts.Medula;
using MiniHBYS.MockServices;
using SoapCore;

// MiniHBYS mock servisleri: MEDULA provizyon ve e-Nabız SYS paket alıcısı.
// Gerçek SGK / Sağlık Bakanlığı servisleriyle hiçbir bağlantısı yoktur; davranışlarını taklit eder.

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSoapCore();
builder.Services.AddSingleton<MockDurumu>(sp =>
{
    var durum = new MockDurumu();
    builder.Configuration.GetSection("Mock").Bind(durum.Ayarlar);
    return durum;
});
builder.Services.AddSingleton<IHastaKabulIslemleri, MedulaMockServisi>();
builder.Services.AddSingleton<ISysServis, ENabizMockServisi>();

var app = builder.Build();

// 1) MEDULA çağrılarında HTTP Basic Authentication zorunlu (gerçek MEDULA gibi).
app.Use(async (ctx, next) =>
{
    if (ctx.Request.Path.StartsWithSegments("/medula") && ctx.Request.Method == "POST")
    {
        var ayar = app.Configuration.GetSection("Medula");
        var beklenen = "Basic " + Convert.ToBase64String(
            Encoding.UTF8.GetBytes($"{ayar["Kullanici"]}:{ayar["Sifre"]}"));
        if (ctx.Request.Headers.Authorization != beklenen)
        {
            ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
            ctx.Response.Headers.WWWAuthenticate = "Basic realm=\"MEDULA-MOCK\"";
            return;
        }
    }
    await next();
});

// 2) Kesinti / gecikme / zaman aşımı simülasyonu — HBYS'nin dış servis çöktüğünde nasıl davrandığını göstermek için.
app.Use(async (ctx, next) =>
{
    var soapCagrisi = ctx.Request.Method == "POST" &&
                      (ctx.Request.Path.StartsWithSegments("/medula") || ctx.Request.Path.StartsWithSegments("/enabiz"));
    if (soapCagrisi)
    {
        var durum = ctx.RequestServices.GetRequiredService<MockDurumu>();
        var a = durum.Ayarlar;
        var zar = Random.Shared.NextDouble();
        if (zar < a.KesintiOrani)
        {
            durum.Kaydet(ctx.Request.Path, "HTTP 503 (simüle kesinti)");
            ctx.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            await ctx.Response.WriteAsync("Servis geçici olarak kullanılamıyor (mock).");
            return;
        }
        if (zar < a.KesintiOrani + a.ZamanAsimiOrani)
        {
            durum.Kaydet(ctx.Request.Path, "Zaman aşımı (simüle)");
            await Task.Delay(TimeSpan.FromSeconds(30), ctx.RequestAborted);
        }
        await Task.Delay(Random.Shared.Next(a.MinGecikmeMs, a.MaxGecikmeMs + 1), ctx.RequestAborted);
    }
    await next();
});

((IApplicationBuilder)app).UseSoapEndpoint<IHastaKabulIslemleri>("/medula/HastaKabulIslemleri", new SoapEncoderOptions(), SoapSerializer.DataContractSerializer);
((IApplicationBuilder)app).UseSoapEndpoint<ISysServis>("/enabiz/SYSServis", new SoapEncoderOptions(), SoapSerializer.DataContractSerializer);

app.MapGet("/", () => Results.Text("""
    MiniHBYS Mock Servisleri (SİMÜLASYON — gerçek SGK/Bakanlık servisi değildir)
      WSDL: /medula/HastaKabulIslemleri?wsdl
      WSDL: /enabiz/SYSServis?wsdl
      GET  /mock/ayarlar   — kesinti/gecikme ayarları
      POST /mock/ayarlar   — ayarları değiştir (ör. MEDULA'yı "çökert")
      GET  /mock/kayitlar  — son 200 çağrı
    """));
app.MapGet("/mock/ayarlar", (MockDurumu d) => d.Ayarlar);
app.MapPost("/mock/ayarlar", (MockDurumu d, MockAyarlari yeni) =>
{
    d.Ayarlar.KesintiOrani = Math.Clamp(yeni.KesintiOrani, 0, 1);
    d.Ayarlar.ZamanAsimiOrani = Math.Clamp(yeni.ZamanAsimiOrani, 0, 1);
    d.Ayarlar.IsKuraliHataOrani = Math.Clamp(yeni.IsKuraliHataOrani, 0, 1);
    d.Ayarlar.MinGecikmeMs = Math.Max(0, yeni.MinGecikmeMs);
    d.Ayarlar.MaxGecikmeMs = Math.Max(d.Ayarlar.MinGecikmeMs, yeni.MaxGecikmeMs);
    return d.Ayarlar;
});
app.MapGet("/mock/kayitlar", (MockDurumu d) => d.SonKayitlar());

app.Run();

public partial class Program;
