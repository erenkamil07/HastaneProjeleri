using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using MiniStok.Api.Veri;

namespace MiniStok.Api.Guvenlik;

public static class Roller
{
    public const string Eczaci = "Eczaci";       // ana depo: mal kabul, transfer, talep karşılama, imha
    public const string Hemsire = "Hemsire";     // kendi servis deposu: sarf, talep
    public const string Yonetici = "Yonetici";   // raporlar, salt okuma
}

public static class Politikalar
{
    public const string DepoIslem = nameof(DepoIslem);
    public const string ServisIslem = nameof(ServisIslem);
    public const string Rapor = nameof(Rapor);

    public static void Ekle(Microsoft.AspNetCore.Authorization.AuthorizationOptions o)
    {
        o.AddPolicy(DepoIslem, p => p.RequireRole(Roller.Eczaci));
        o.AddPolicy(ServisIslem, p => p.RequireRole(Roller.Hemsire, Roller.Eczaci));
        o.AddPolicy(Rapor, p => p.RequireRole(Roller.Eczaci, Roller.Yonetici));
        o.FallbackPolicy = o.DefaultPolicy;
    }
}

public class JwtAyarlari
{
    public string Yayinci { get; set; } = "MiniStok";
    public string Hedef { get; set; } = "MiniStok.Web";
    public string Anahtar { get; set; } = "";
    public int SureSaat { get; set; } = 8;
    public SymmetricSecurityKey ImzaAnahtari() => new(Encoding.UTF8.GetBytes(Anahtar));
}

public record GirisIstegi(string KullaniciAdi, string Sifre);
public record GirisCevabi(string Token, DateTime Bitis, string KullaniciAdi, string AdSoyad, string Rol, int? DepoId);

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
            .. (k.DepoId is { } d ? new[] { new Claim("depo", d.ToString()) } : []),
        ], simdi, simdi.AddHours(a.SureSaat), new SigningCredentials(a.ImzaAnahtari(), SecurityAlgorithms.HmacSha256));
        return new GirisCevabi(new JwtSecurityTokenHandler().WriteToken(token), simdi.AddHours(a.SureSaat), k.KullaniciAdi, k.AdSoyad, k.Rol, k.DepoId);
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
        app.MapPost("/api/auth/giris", async (GirisIstegi g, StokDbContext db, TokenServisi ts) =>
        {
            var k = await db.Kullanicilar.FirstOrDefaultAsync(x => x.KullaniciAdi == (g.KullaniciAdi ?? "").Trim().ToLower());
            if (k is null || Hasher.VerifyHashedPassword(k, k.SifreHash, g.Sifre ?? "") == PasswordVerificationResult.Failed)
                return Results.Problem("Kullanıcı adı veya şifre hatalı.", statusCode: 401, title: "Giriş başarısız");
            return Results.Ok(ts.Uret(k));
        }).AllowAnonymous();

        app.MapGet("/api/auth/ben", (ClaimsPrincipal u) => new
        {
            KullaniciAdi = u.Identity!.Name, AdSoyad = u.FindFirstValue("ad_soyad"), Rol = u.FindFirstValue(ClaimTypes.Role), DepoId = u.KisitliDepo(),
        });
    }

    public static string Ad(this ClaimsPrincipal u) => u.Identity?.Name ?? "?";

    /// <summary>Hemşire yalnızca bağlı olduğu servis deposunda işlem yapar; diğer roller için null (kısıt yok).</summary>
    public static int? KisitliDepo(this ClaimsPrincipal u) =>
        u.IsInRole(Roller.Hemsire) ? int.TryParse(u.FindFirstValue("depo"), out var d) ? d : -1 : null;

    /// <summary>Kısıtlı kullanıcı başka deponun verisine erişemez.</summary>
    public static bool DepoyaErisebilir(this ClaimsPrincipal u, int depoId) => u.KisitliDepo() is not { } k || k == depoId;
}
