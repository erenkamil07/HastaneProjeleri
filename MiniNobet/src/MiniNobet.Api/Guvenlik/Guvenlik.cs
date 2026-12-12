using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using MiniNobet.Api.Veri;

namespace MiniNobet.Api.Guvenlik;

public static class Roller
{
    public const string Personel = "Personel";   // kendi nöbetleri, tercih, izin talebi, nöbet değişimi
    public const string Sorumlu = "Sorumlu";     // birim sorumlusu: çizelge oluşturur/yayınlar, izin ve değişim onaylar
    public const string Yonetici = "Yonetici";   // tüm birimler (salt okuma + raporlar)
}

public static class Politikalar
{
    public const string CizelgeYonetim = nameof(CizelgeYonetim);
    public const string Rapor = nameof(Rapor);

    public static void Ekle(Microsoft.AspNetCore.Authorization.AuthorizationOptions o)
    {
        o.AddPolicy(CizelgeYonetim, p => p.RequireRole(Roller.Sorumlu));
        o.AddPolicy(Rapor, p => p.RequireRole(Roller.Sorumlu, Roller.Yonetici));
        o.FallbackPolicy = o.DefaultPolicy;
    }
}

public class JwtAyarlari
{
    public string Yayinci { get; set; } = "MiniNobet";
    public string Hedef { get; set; } = "MiniNobet.Web";
    public string Anahtar { get; set; } = "";
    public int SureSaat { get; set; } = 8;
    public SymmetricSecurityKey ImzaAnahtari() => new(Encoding.UTF8.GetBytes(Anahtar));
}

public record GirisIstegi(string KullaniciAdi, string Sifre);
public record GirisCevabi(string Token, DateTime Bitis, string KullaniciAdi, string AdSoyad, string Rol, int? BirimId, int? PersonelId);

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
            .. (k.BirimId is { } b ? new[] { new Claim("birim", b.ToString()) } : []),
            .. (k.PersonelId is { } p ? new[] { new Claim("personel", p.ToString()) } : []),
        ], simdi, simdi.AddHours(a.SureSaat), new SigningCredentials(a.ImzaAnahtari(), SecurityAlgorithms.HmacSha256));
        return new GirisCevabi(new JwtSecurityTokenHandler().WriteToken(token), simdi.AddHours(a.SureSaat), k.KullaniciAdi, k.AdSoyad, k.Rol, k.BirimId, k.PersonelId);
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
        app.MapPost("/api/auth/giris", async (GirisIstegi g, NobetDbContext db, TokenServisi ts) =>
        {
            var k = await db.Kullanicilar.FirstOrDefaultAsync(x => x.KullaniciAdi == (g.KullaniciAdi ?? "").Trim().ToLower());
            if (k is null || Hasher.VerifyHashedPassword(k, k.SifreHash, g.Sifre ?? "") == PasswordVerificationResult.Failed)
                return Results.Problem("Kullanıcı adı veya şifre hatalı.", statusCode: 401, title: "Giriş başarısız");
            return Results.Ok(ts.Uret(k));
        }).AllowAnonymous();

        app.MapGet("/api/auth/ben", (ClaimsPrincipal u) => new
        {
            KullaniciAdi = u.Identity!.Name, AdSoyad = u.FindFirstValue("ad_soyad"), Rol = u.FindFirstValue(ClaimTypes.Role), BirimId = u.KisitliBirim(), PersonelId = u.PersonelId(),
        });
    }

    public static string Ad(this ClaimsPrincipal u) => u.Identity?.Name ?? "?";

    /// <summary>Personel ve sorumlu yalnızca kendi biriminde çalışır; yönetici için null (kısıt yok).</summary>
    public static int? KisitliBirim(this ClaimsPrincipal u) =>
        u.IsInRole(Roller.Yonetici) ? null : int.TryParse(u.FindFirstValue("birim"), out var b) ? b : -1;

    public static bool BirimeErisebilir(this ClaimsPrincipal u, int birimId) => u.KisitliBirim() is not { } k || k == birimId;

    public static int? PersonelId(this ClaimsPrincipal u) => int.TryParse(u.FindFirstValue("personel"), out var p) ? p : null;
}
