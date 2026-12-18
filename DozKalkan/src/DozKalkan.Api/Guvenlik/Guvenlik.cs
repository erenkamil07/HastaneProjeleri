using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using DozKalkan.Api.Veri;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace DozKalkan.Api.Guvenlik;

public static class Roller
{
    public const string Hemsire = "Hemsire";   // başucu uygulama, senkron, onay QR'ı
    public const string Hekim = "Hekim";       // order değiştirme / iptal
    public const string Sorumlu = "Sorumlu";   // sorumlu hemşire / kalite: inceleme kuyruğunu kapatır
}

public static class Politikalar
{
    public const string Uygulama = nameof(Uygulama);
    public const string OrderYaz = nameof(OrderYaz);
    public const string Inceleme = nameof(Inceleme);
    public const string Pano = nameof(Pano);

    public static void Ekle(Microsoft.AspNetCore.Authorization.AuthorizationOptions o)
    {
        o.AddPolicy(Uygulama, p => p.RequireRole(Roller.Hemsire));
        o.AddPolicy(OrderYaz, p => p.RequireRole(Roller.Hekim));
        o.AddPolicy(Inceleme, p => p.RequireRole(Roller.Sorumlu));
        o.AddPolicy(Pano, p => p.RequireRole(Roller.Hemsire, Roller.Hekim, Roller.Sorumlu));
        o.FallbackPolicy = o.DefaultPolicy;
    }
}

public class JwtAyarlari
{
    public string Yayinci { get; set; } = "DozKalkan";
    public string Hedef { get; set; } = "DozKalkan.Istemci";
    public string Anahtar { get; set; } = "";
    public int SureSaat { get; set; } = 12;
    public SymmetricSecurityKey ImzaAnahtari() => new(Encoding.UTF8.GetBytes(Anahtar));
}

public record GirisIstegi(string KullaniciAdi, string Sifre);

/// <param name="OnayAnahtari">Yalnız hemşireye: kendi onay QR'ını internetsiz üretmesi için (base64).</param>
public record GirisCevabi(string Token, DateTime Bitis, int Id, string KullaniciAdi, string AdSoyad, string Rol, string? OnayAnahtari);

public sealed class TokenServisi(IOptions<JwtAyarlari> ayar, TimeProvider zaman)
{
    public GirisCevabi Uret(Kullanici k)
    {
        var a = ayar.Value;
        var simdi = zaman.GetUtcNow().UtcDateTime;
        var token = new JwtSecurityToken(a.Yayinci, a.Hedef,
        [
            new(JwtRegisteredClaimNames.Sub, k.Id.ToString()),
            new(JwtRegisteredClaimNames.UniqueName, k.KullaniciAdi),
            new(ClaimTypes.Role, k.Rol),
            new("ad_soyad", k.AdSoyad),
        ], simdi, simdi.AddHours(a.SureSaat), new SigningCredentials(a.ImzaAnahtari(), SecurityAlgorithms.HmacSha256));
        var onay = k.Rol == Roller.Hemsire && k.OnayAnahtari.Length > 0 ? Convert.ToBase64String(k.OnayAnahtari) : null;
        return new GirisCevabi(new JwtSecurityTokenHandler().WriteToken(token), simdi.AddHours(a.SureSaat), k.Id, k.KullaniciAdi, k.AdSoyad, k.Rol, onay);
    }

    public TokenValidationParameters Parametreler() => new()
    {
        ValidIssuer = ayar.Value.Yayinci,
        ValidAudience = ayar.Value.Hedef,
        IssuerSigningKey = ayar.Value.ImzaAnahtari(),
        ClockSkew = TimeSpan.FromMinutes(1),
        NameClaimType = JwtRegisteredClaimNames.UniqueName,
        RoleClaimType = ClaimTypes.Role,
    };
}

public static class GirisUclari
{
    private static readonly PasswordHasher<Kullanici> Hasher = new();
    public static string Hashle(Kullanici k, string sifre) => Hasher.HashPassword(k, sifre);

    public static void MapGiris(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/auth/giris", async (GirisIstegi g, DozDbContext db, TokenServisi ts) =>
        {
            var ad = (g.KullaniciAdi ?? "").Trim().ToLowerInvariant();
            var k = await db.Kullanicilar.FirstOrDefaultAsync(x => x.KullaniciAdi == ad);
            if (k is null || Hasher.VerifyHashedPassword(k, k.SifreHash, g.Sifre ?? "") == PasswordVerificationResult.Failed)
                return Results.Problem("Kullanıcı adı veya şifre hatalı.", statusCode: 401, title: "Giriş başarısız");
            return Results.Ok(ts.Uret(k));
        }).AllowAnonymous();
    }

    public static int KullaniciId(this ClaimsPrincipal u) => int.Parse(u.FindFirstValue(JwtRegisteredClaimNames.Sub)!);
    public static string AdSoyad(this ClaimsPrincipal u) => u.FindFirstValue("ad_soyad") ?? u.Identity?.Name ?? "?";
}
