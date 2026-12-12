using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using MiniHBYS.Api.Guvenlik;
using MiniHBYS.Api.Entegrasyon;
using MiniHBYS.Api.Servisler;
using MiniHBYS.Api.Uclar;
using MiniHBYS.Api.Veri;

var builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<TesisAyarlari>(builder.Configuration.GetSection("Tesis"));
builder.Services.Configure<MedulaAyarlari>(builder.Configuration.GetSection("Medula"));
builder.Services.Configure<ENabizAyarlari>(builder.Configuration.GetSection("ENabiz"));

builder.Services.AddDbContext<HbysDbContext>(o => o.UseSqlServer(
    builder.Configuration.GetConnectionString("Hbys"),
    // Not: EnableRetryOnFailure, elle açılan transaction'larla birlikte kullanılamaz; yerel geliştirmede kapalı.
    sql => sql.UseCompatibilityLevel(160)));

// ---- Kimlik doğrulama (JWT) ve rol bazlı yetkilendirme ----
builder.Services.Configure<JwtAyarlari>(builder.Configuration.GetSection("Jwt"));
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<TokenServisi>();
builder.Services.AddScoped<GirisServisi>();
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
builder.Services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
    .Configure<TokenServisi>((o, ts) =>
    {
        o.MapInboundClaims = false; // "unique_name", "role" gibi talepler olduğu gibi kalsın
        o.TokenValidationParameters = ts.DogrulamaParametreleri();
    });
builder.Services.AddAuthorization(o =>
{
    Politikalar.Ekle(o);
    // Varsayılan: her uç giriş ister. Açık uçlar (giriş, sağlık) AllowAnonymous ile işaretlenir.
    o.FallbackPolicy = o.DefaultPolicy;
});

builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<KullaniciBaglami>();
builder.Services.AddScoped<DenetimServisi>();
builder.Services.AddScoped<FaturaDenetimServisi>();
builder.Services.AddScoped<BaslangicVerisi>();
builder.Services.AddSingleton<ENabizPaketUretici>();
builder.Services.AddSingleton<IMedulaIstemcisi, MedulaIstemcisi>();
builder.Services.AddSingleton<IENabizIstemcisi, ENabizIstemcisi>();
if (builder.Configuration.GetValue("ENabiz:KuyrukAktif", true))
    builder.Services.AddHostedService<ENabizGonderimServisi>();

builder.Services.ConfigureHttpJsonOptions(o =>
{
    o.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
    // Dapper'ın dinamik satırları sözlük olarak serileşir; anahtarlar da camelCase olsun.
    o.SerializerOptions.DictionaryKeyPolicy = JsonNamingPolicy.CamelCase;
});
builder.Services.AddProblemDetails();

var app = builder.Build();

var jwt = app.Services.GetRequiredService<IOptions<JwtAyarlari>>().Value;
if (jwt.Anahtar.Length < 32)
    throw new InvalidOperationException("Jwt:Anahtar en az 32 karakter olmalı (ortam değişkeni: Jwt__Anahtar).");

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseAuthentication();
app.UseAuthorization();

// Geliştirme kolaylığı: açılışta migration'ları uygula ve veritabanı boşsa demo verisini yükle.
if (app.Configuration.GetValue("Veritabani:OtomatikKur", true))
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<HbysDbContext>();
    await db.Database.MigrateAsync();
    await scope.ServiceProvider.GetRequiredService<BaslangicVerisi>().YukleAsync();
}

app.MapGet("/api/saglik", () => Results.Ok(new { Durum = "ayakta", Zaman = DateTime.Now })).AllowAnonymous();
app.MapGirisUclari();
app.MapKlinikUclar();
app.MapYonetimUclar();

app.Run();
