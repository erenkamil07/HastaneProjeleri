using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using MiniEpikriz.Api.Veri;

namespace MiniEpikriz.Api.Guvenlik;

public static class Roller
{
    public const string Hekim = "Hekim";       // servis uzmanı: taslak üretir, düzenler, onaylar
    public const string Asistan = "Asistan";   // asistan hekim: taslak üretir ve düzenler, onaylayamaz
    public const string Yonetici = "Yonetici"; // kalite birimi: tüm servisler salt okuma + raporlar
}

public static class Politikalar
{
    public const string EpikrizYaz = nameof(EpikrizYaz);
    public const string EpikrizOnay = nameof(EpikrizOnay);
    public const string Rapor = nameof(Rapor);

    public static void Ekle(Microsoft.AspNetCore.Authorization.AuthorizationOptions o)
    {
        o.AddPolicy(EpikrizYaz, p => p.RequireRole(Roller.Hekim, Roller.Asistan));
        o.AddPolicy(EpikrizOnay, p => p.RequireRole(Roller.Hekim));
        o.AddPolicy(Rapor, p => p.RequireRole(Roller.Hekim, Roller.Yonetici));
        o.FallbackPolicy = o.DefaultPolicy;
    }
}

public class JwtAyarlari
{
    public string Yayinci { get; set; } = "MiniEpikriz";
    public string Hedef { get; set; } = "MiniEpikriz.Web";
    public string Anahtar { get; set; } = "";
    public int SureSaat { get; set; } = 8;
    public SymmetricSecurityKey ImzaAnahtari() => new(Encoding.UTF8.GetBytes(Anahtar));
}

public record GirisIstegi(string KullaniciAdi, string Sifre);
public record GirisCevabi(string Token, DateTime Bitis, string KullaniciAdi, string AdSoyad, string Rol, int? ServisId);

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
            .. (k.ServisId is { } sv ? new[] { new Claim("servis", sv.ToString()) } : []),
        ], simdi, simdi.AddHours(a.SureSaat), new SigningCredentials(a.ImzaAnahtari(), SecurityAlgorithms.HmacSha256));
        return new GirisCevabi(new JwtSecurityTokenHandler().WriteToken(token), simdi.AddHours(a.SureSaat), k.KullaniciAdi, k.AdSoyad, k.Rol, k.ServisId);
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
        app.MapPost("/api/auth/giris", async (GirisIstegi g, EpikrizDbContext db, TokenServisi ts) =>
        {
            var k = await db.Kullanicilar.FirstOrDefaultAsync(x => x.KullaniciAdi == (g.KullaniciAdi ?? "").Trim().ToLower());
            if (k is null || Hasher.VerifyHashedPassword(k, k.SifreHash, g.Sifre ?? "") == PasswordVerificationResult.Failed)
                return Results.Problem("Kullanıcı adı veya şifre hatalı.", statusCode: 401, title: "Giriş başarısız");
            return Results.Ok(ts.Uret(k));
        }).AllowAnonymous();

        app.MapGet("/api/auth/ben", (ClaimsPrincipal u) => new
        {
            KullaniciAdi = u.Identity!.Name, AdSoyad = u.FindFirstValue("ad_soyad"), Rol = u.FindFirstValue(ClaimTypes.Role), ServisId = u.KisitliServis(),
        });
    }

    public static string Ad(this ClaimsPrincipal u) => u.Identity?.Name ?? "?";

    /// <summary>Hekim ve asistan yalnızca kendi servisinde çalışır; yönetici için null (kısıt yok).</summary>
    public static int? KisitliServis(this ClaimsPrincipal u) =>
        u.IsInRole(Roller.Yonetici) ? null : int.TryParse(u.FindFirstValue("servis"), out var s) ? s : -1;

    public static bool ServiseErisebilir(this ClaimsPrincipal u, int servisId) => u.KisitliServis() is not { } k || k == servisId;
}
