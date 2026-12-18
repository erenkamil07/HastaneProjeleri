using System.Text.Json;
using System.Text.Json.Serialization;
using DozKalkan.Api.Alan;
using DozKalkan.Api.Guvenlik;
using DozKalkan.Api.Uclar;
using DozKalkan.Api.Veri;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<DozDbContext>(o => o.UseSqlServer(builder.Configuration.GetConnectionString("Doz"),
    sql => sql.UseCompatibilityLevel(160)));
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<YazmaKilidi>();
builder.Services.AddScoped<UygulamaServisi>();
builder.Services.AddScoped<BaslangicVerisi>();

builder.Services.Configure<JwtAyarlari>(builder.Configuration.GetSection("Jwt"));
builder.Services.AddSingleton<TokenServisi>();
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
builder.Services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
    .Configure<TokenServisi>((o, ts) => { o.MapInboundClaims = false; o.TokenValidationParameters = ts.Parametreler(); });
builder.Services.AddAuthorization(Politikalar.Ekle);

// Vite sunucusu /api'yi vekillediği için tarayıcı aynı kaynaktan konuşur; bu kural API'ye doğrudan erişim için.
builder.Services.AddCors(o => o.AddDefaultPolicy(p => p
    .WithOrigins(builder.Configuration.GetSection("Cors:Kaynaklar").Get<string[]>() ?? [])
    .AllowAnyHeader().AllowAnyMethod()));

builder.Services.ConfigureHttpJsonOptions(o =>
{
    o.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
    o.SerializerOptions.DictionaryKeyPolicy = JsonNamingPolicy.CamelCase;
});
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<IslemHatasiIsleyici>();

var app = builder.Build();

if (app.Services.GetRequiredService<IOptions<JwtAyarlari>>().Value.Anahtar.Length < 32)
    throw new InvalidOperationException("Jwt:Anahtar en az 32 karakter olmalı (ortam değişkeni: Jwt__Anahtar).");

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseCors();
app.UseAuthentication();
app.UseAuthorization();

if (app.Configuration.GetValue("Veritabani:OtomatikKur", true))
{
    using var scope = app.Services.CreateScope();
    await scope.ServiceProvider.GetRequiredService<DozDbContext>().Database.MigrateAsync();
    await scope.ServiceProvider.GetRequiredService<BaslangicVerisi>().YukleAsync();
}

app.MapGet("/api/saglik", (TimeProvider z) => new { Durum = "ayakta", SunucuZamani = z.GetUtcNow() }).AllowAnonymous();
app.MapGiris();
app.MapDozUclari();
app.Run();
