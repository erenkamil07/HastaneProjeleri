using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using MiniHBYS.Api.Servisler;
using MiniHBYS.Api.Veri;

namespace MiniHBYS.Api.Guvenlik;

/// <summary>Roller. Her rol yalnızca işi için gereken ekranlara erişir ("bilmesi gereken kadar" ilkesi, KVKK).</summary>
public static class Roller
{
    public const string Sekreter = "Sekreter";   // hasta kabul
    public const string Hekim = "Hekim";         // muayene, tanı, istem, sonuç
    public const string Faturaci = "Faturaci";   // fatura ön denetimi, faturalama
    public const string Yonetici = "Yonetici";   // raporlar, e-Nabız kuyruğu, denetim logu

    public static readonly string[] Tumu = [Sekreter, Hekim, Faturaci, Yonetici];
}

/// <summary>Uçlarda kullanılan yetki politikaları (rol grupları).</summary>
public static class Politikalar
{
    public const string HastaKayit = nameof(HastaKayit);       // Sekreter, Yönetici
    public const string HastaGoruntule = nameof(HastaGoruntule); // Sekreter, Hekim, Yönetici
    public const string Klinik = nameof(Klinik);               // Hekim
    public const string Fatura = nameof(Fatura);               // Faturacı, Yönetici
    public const string FaturaGoruntule = nameof(FaturaGoruntule); // Hekim, Faturacı, Yönetici
    public const string Yonetim = nameof(Yonetim);             // Yönetici

    public static void Ekle(Microsoft.AspNetCore.Authorization.AuthorizationOptions o)
    {
        o.AddPolicy(HastaKayit, p => p.RequireRole(Roller.Sekreter, Roller.Yonetici));
        o.AddPolicy(HastaGoruntule, p => p.RequireRole(Roller.Sekreter, Roller.Hekim, Roller.Yonetici));
        o.AddPolicy(Klinik, p => p.RequireRole(Roller.Hekim));
        o.AddPolicy(Fatura, p => p.RequireRole(Roller.Faturaci, Roller.Yonetici));
        o.AddPolicy(FaturaGoruntule, p => p.RequireRole(Roller.Hekim, Roller.Faturaci, Roller.Yonetici));
        o.AddPolicy(Yonetim, p => p.RequireRole(Roller.Yonetici));
    }
}

public class JwtAyarlari
{
    public string Yayinci { get; set; } = "MiniHBYS";
    public string Hedef { get; set; } = "MiniHBYS.Web";
    /// <summary>İmzalama anahtarı (en az 32 karakter). Üretimde ortam değişkeni veya gizli kasadan verilmeli.</summary>
    public string Anahtar { get; set; } = "";
    /// <summary>Token ömrü: bir vardiya.</summary>
    public int SureSaat { get; set; } = 8;

    public SymmetricSecurityKey ImzaAnahtari() => new(Encoding.UTF8.GetBytes(Anahtar));
}

public static class Talepler
{
    public const string HekimId = "hekim_id";
    public const string AdSoyad = "ad_soyad";
}

public sealed class TokenServisi(IOptions<JwtAyarlari> ayarlar, TimeProvider zaman)
{
    public (string Token, DateTime Bitis) Uret(Kullanici k)
    {
        var a = ayarlar.Value;
        var bitis = zaman.GetUtcNow().UtcDateTime.AddHours(a.SureSaat);
        var talepler = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, k.Id.ToString()),
            new(JwtRegisteredClaimNames.UniqueName, k.KullaniciAdi),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("N")),
            new(ClaimTypes.Role, k.Rol),
            new(Talepler.AdSoyad, k.AdSoyad),
        };
        if (k.HekimId is { } hid) talepler.Add(new Claim(Talepler.HekimId, hid.ToString()));

        var token = new JwtSecurityToken(a.Yayinci, a.Hedef, talepler,
            notBefore: zaman.GetUtcNow().UtcDateTime, expires: bitis,
            signingCredentials: new SigningCredentials(a.ImzaAnahtari(), SecurityAlgorithms.HmacSha256));
        return (new JwtSecurityTokenHandler().WriteToken(token), bitis);
    }

    public TokenValidationParameters DogrulamaParametreleri()
    {
        var a = ayarlar.Value;
        return new TokenValidationParameters
        {
            ValidIssuer = a.Yayinci,
            ValidAudience = a.Hedef,
            IssuerSigningKey = a.ImzaAnahtari(),
            ValidateIssuerSigningKey = true,
            ClockSkew = TimeSpan.FromMinutes(1),
            NameClaimType = JwtRegisteredClaimNames.UniqueName,
            RoleClaimType = ClaimTypes.Role,
        };
    }
}

public record GirisIstegi(string KullaniciAdi, string Sifre);
public record GirisCevabi(string Token, DateTime Bitis, string KullaniciAdi, string AdSoyad, string Rol, int? HekimId);

/// <summary>
/// Giriş: şifre doğrulama + hesap kilitleme. Arka arkaya <see cref="MaxHataliGiris"/> hatalı denemede hesap
/// <see cref="KilitSuresi"/> boyunca kilitlenir (kaba kuvvet saldırısına karşı).
/// Kullanıcı yoksa da aynı hata mesajı döner (kullanıcı adı tahmin edilemesin).
/// </summary>
public sealed class GirisServisi(HbysDbContext db, TokenServisi tokenServisi, DenetimServisi denetim, TimeProvider zaman)
{
    public const int MaxHataliGiris = 5;
    public static readonly TimeSpan KilitSuresi = TimeSpan.FromMinutes(5);
    private static readonly PasswordHasher<Kullanici> Hasher = new();

    public static string SifreHashle(Kullanici k, string sifre) => Hasher.HashPassword(k, sifre);

    public enum Durum { Basarili, Hatali, Kilitli, Pasif }

    public async Task<(Durum Durum, GirisCevabi? Cevap)> GirisAsync(GirisIstegi g, CancellationToken ct = default)
    {
        var simdi = zaman.GetLocalNow().DateTime;
        var k = await db.Kullanicilar.FirstOrDefaultAsync(x => x.KullaniciAdi == g.KullaniciAdi, ct);
        if (k is null)
        {
            await denetim.YazAsync("GIRIS_HATALI", "Kullanici", "-", new { g.KullaniciAdi }, ct, kullaniciAdi: g.KullaniciAdi);
            return (Durum.Hatali, null);
        }
        if (!k.Aktif) return (Durum.Pasif, null);
        if (k.KilitBitis > simdi) return (Durum.Kilitli, null);

        var sonuc = Hasher.VerifyHashedPassword(k, k.SifreHash, g.Sifre ?? "");
        if (sonuc == PasswordVerificationResult.Failed)
        {
            k.HataliGirisSayisi++;
            if (k.HataliGirisSayisi >= MaxHataliGiris)
            {
                k.KilitBitis = simdi + KilitSuresi;
                k.HataliGirisSayisi = 0;
            }
            await db.SaveChangesAsync(ct);
            await denetim.YazAsync(k.KilitBitis > simdi ? "HESAP_KILITLENDI" : "GIRIS_HATALI", "Kullanici", k.Id, null, ct, kullaniciAdi: k.KullaniciAdi);
            return (k.KilitBitis > simdi ? Durum.Kilitli : Durum.Hatali, null);
        }

        if (sonuc == PasswordVerificationResult.SuccessRehashNeeded) k.SifreHash = Hasher.HashPassword(k, g.Sifre!);
        k.HataliGirisSayisi = 0;
        k.KilitBitis = null;
        k.SonGiris = simdi;
        await db.SaveChangesAsync(ct);
        await denetim.YazAsync("GIRIS", "Kullanici", k.Id, null, ct, kullaniciAdi: k.KullaniciAdi);

        var (token, bitis) = tokenServisi.Uret(k);
        return (Durum.Basarili, new GirisCevabi(token, bitis, k.KullaniciAdi, k.AdSoyad, k.Rol, k.HekimId));
    }
}

public static class ClaimsUzantilari
{
    public static int? HekimId(this ClaimsPrincipal u) =>
        int.TryParse(u.FindFirstValue(Talepler.HekimId), out var id) ? id : null;

    /// <summary>
    /// Hekim yalnızca kendisine atanmış başvurunun klinik kaydını değiştirebilir.
    /// (Rolü Hekim olmayanlar zaten Klinik politikasına takılır.)
    /// </summary>
    public static bool BasvuruSahibiMi(this ClaimsPrincipal u, Basvuru b) => u.HekimId() == b.HekimId;
}
