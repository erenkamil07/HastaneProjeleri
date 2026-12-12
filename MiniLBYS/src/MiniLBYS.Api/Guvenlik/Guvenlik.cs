using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using MiniLBYS.Api.Veri;

namespace MiniLBYS.Api.Guvenlik;

public static class Roller
{
    public const string Kabul = "Kabul";           // numune kabul / red
    public const string Teknisyen = "Teknisyen";   // cihaz, teknik onay, tekrar, panik bildirimi
    public const string Uzman = "Uzman";           // laboratuvar uzmanı: son onay, raporlar
}

public static class Politikalar
{
    public const string NumuneKabul = nameof(NumuneKabul);
    public const string TeknikIslem = nameof(TeknikIslem);
    public const string UzmanOnay = nameof(UzmanOnay);
    public const string PanikBildirim = nameof(PanikBildirim);
    public const string NumuneRed = nameof(NumuneRed);

    public static void Ekle(Microsoft.AspNetCore.Authorization.AuthorizationOptions o)
    {
        o.AddPolicy(NumuneKabul, p => p.RequireRole(Roller.Kabul, Roller.Uzman));
        o.AddPolicy(TeknikIslem, p => p.RequireRole(Roller.Teknisyen, Roller.Uzman));
        o.AddPolicy(UzmanOnay, p => p.RequireRole(Roller.Uzman));
        o.AddPolicy(PanikBildirim, p => p.RequireRole(Roller.Teknisyen, Roller.Uzman));
        o.AddPolicy(NumuneRed, p => p.RequireRole(Roller.Kabul, Roller.Teknisyen, Roller.Uzman));
        o.FallbackPolicy = o.DefaultPolicy;
    }
}

public class JwtAyarlari
{
    public string Yayinci { get; set; } = "MiniLBYS";
    public string Hedef { get; set; } = "MiniLBYS.Web";
    public string Anahtar { get; set; } = "";
    public int SureSaat { get; set; } = 8;
    public SymmetricSecurityKey ImzaAnahtari() => new(Encoding.UTF8.GetBytes(Anahtar));
}

public record GirisIstegi(string KullaniciAdi, string Sifre);
public record GirisCevabi(string Token, DateTime Bitis, string KullaniciAdi, string AdSoyad, string Rol);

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
        return new GirisCevabi(new JwtSecurityTokenHandler().WriteToken(token), simdi.AddHours(a.SureSaat), k.KullaniciAdi, k.AdSoyad, k.Rol);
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
        app.MapPost("/api/auth/giris", async (GirisIstegi g, LbysDbContext db, TokenServisi ts) =>
        {
            var k = await db.Kullanicilar.FirstOrDefaultAsync(x => x.KullaniciAdi == (g.KullaniciAdi ?? "").Trim().ToLower());
            if (k is null || Hasher.VerifyHashedPassword(k, k.SifreHash, g.Sifre ?? "") == PasswordVerificationResult.Failed)
                return Results.Problem("Kullanıcı adı veya şifre hatalı.", statusCode: 401, title: "Giriş başarısız");
            return Results.Ok(ts.Uret(k));
        }).AllowAnonymous();

        app.MapGet("/api/auth/ben", (ClaimsPrincipal u) => new
        {
            KullaniciAdi = u.Identity!.Name, AdSoyad = u.FindFirstValue("ad_soyad"), Rol = u.FindFirstValue(ClaimTypes.Role),
        });
    }

    public static string Ad(this ClaimsPrincipal u) => u.Identity?.Name ?? "?";
}
