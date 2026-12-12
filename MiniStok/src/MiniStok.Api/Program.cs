using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using MiniStok.Api.Alan;
using MiniStok.Api.Guvenlik;
using MiniStok.Api.Uclar;
using MiniStok.Api.Veri;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<StokDbContext>(o => o.UseSqlServer(builder.Configuration.GetConnectionString("Stok"),
    sql => sql.UseCompatibilityLevel(160)));
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<DepoServisi>();
builder.Services.AddScoped<BaslangicVerisi>();

builder.Services.Configure<JwtAyarlari>(builder.Configuration.GetSection("Jwt"));
builder.Services.AddSingleton<TokenServisi>();
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
builder.Services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
    .Configure<TokenServisi>((o, ts) => { o.MapInboundClaims = false; o.TokenValidationParameters = ts.Parametreler(); });
builder.Services.AddAuthorization(Politikalar.Ekle);

builder.Services.ConfigureHttpJsonOptions(o =>
{
    o.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
    o.SerializerOptions.DictionaryKeyPolicy = JsonNamingPolicy.CamelCase; // Dapper dinamik satırları
});
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<IslemHatasiIsleyici>();

var app = builder.Build();

if (app.Services.GetRequiredService<IOptions<JwtAyarlari>>().Value.Anahtar.Length < 32)
    throw new InvalidOperationException("Jwt:Anahtar en az 32 karakter olmalı (ortam değişkeni: Jwt__Anahtar).");

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseAuthentication();
app.UseAuthorization();

if (app.Configuration.GetValue("Veritabani:OtomatikKur", true))
{
    using var scope = app.Services.CreateScope();
    await scope.ServiceProvider.GetRequiredService<StokDbContext>().Database.MigrateAsync();
    await scope.ServiceProvider.GetRequiredService<BaslangicVerisi>().YukleAsync();
}

app.MapGet("/api/saglik", () => new { Durum = "ayakta" }).AllowAnonymous();
app.MapGiris();
app.MapStokUclari();
app.Run();
