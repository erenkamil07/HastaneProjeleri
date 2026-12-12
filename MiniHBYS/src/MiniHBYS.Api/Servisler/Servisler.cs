using System.Data;
using System.Text.Json;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using MiniHBYS.Api.Entegrasyon;
using MiniHBYS.Api.Veri;
using MiniHBYS.Core.Faturalama;

namespace MiniHBYS.Api.Servisler;

/// <summary>İşlemi yapan kullanıcı: JWT'deki kullanıcı adı. HTTP isteği dışında (arka plan, seed) "sistem".</summary>
public sealed class KullaniciBaglami(IHttpContextAccessor http)
{
    public string Ad => http.HttpContext?.User.Identity is { IsAuthenticated: true, Name: { } ad } ? ad : "sistem";
}

/// <summary>
/// Denetim logu. Kayıt ekleme ve zincir doğrulama SQL Server'daki stored procedure'lerle yapılır;
/// hash (SHA-256) hesabı da veritabanında, tek bir fonksiyonla yapıldığı için yazma ve doğrulama aynı formülü kullanır.
/// </summary>
public sealed class DenetimServisi(HbysDbContext db, KullaniciBaglami kullanici)
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = false };

    public async Task YazAsync(string islem, string varlik, object varlikId, object? detay = null, CancellationToken ct = default,
        string? kullaniciAdi = null)
    {
        var kim = kullaniciAdi ?? kullanici.Ad;
        var detayJson = detay is null ? null : JsonSerializer.Serialize(detay, Json);
        // NULL olabilen parametre tipiyle birlikte verilir (EF, tipsiz DBNull'ı eşleyemez).
        var detayParam = new SqlParameter("@Detay", SqlDbType.NVarChar, -1) { Value = (object?)detayJson ?? DBNull.Value };
        await db.Database.ExecuteSqlAsync(
            $"EXEC denetim.sp_KayitEkle @Kullanici={kim}, @Islem={islem}, @Varlik={varlik}, @VarlikId={varlikId.ToString()}, @Detay={detayParam}",
            ct);
    }

    public record DogrulamaSonucu(bool Gecerli, long KayitSayisi, long? BozukKayitId);

    public async Task<DogrulamaSonucu> ZinciriDogrulaAsync(CancellationToken ct = default)
    {
        var sayi = await db.DenetimKayitlari.LongCountAsync(ct);
        var bozuk = await db.Database
            .SqlQuery<long?>($"SELECT denetim.fn_IlkBozukKayit() AS Value")
            .SingleAsync(ct);
        return new DogrulamaSonucu(bozuk is null, sayi, bozuk);
    }
}

/// <summary>Bir başvuruyu veritabanından okuyup kural motorunun beklediği modele çevirir.</summary>
public sealed class FaturaDenetimServisi(HbysDbContext db, IOptions<TesisAyarlari> tesis)
{
    private static readonly FaturaKuralMotoru Motor = FaturaKuralMotoru.Varsayilan();

    public static FaturaKuralMotoru KuralMotoru => Motor;

    public static IQueryable<Basvuru> TamBasvuru(IQueryable<Basvuru> q) => q
        .Include(b => b.Hasta)
        .Include(b => b.Brans)
        .Include(b => b.Hekim)
        .Include(b => b.Muayene)
        .Include(b => b.Tanilar).ThenInclude(t => t.Icd10)
        .Include(b => b.Istemler).ThenInclude(i => i.SutIslem)
        .Include(b => b.Istemler).ThenInclude(i => i.Sonuclar).ThenInclude(s => s.LoincTest)
        .AsSplitQuery();

    public FaturaBaglami Baglam(Basvuru b) => new(
        b.Id,
        b.Hasta!.Guvence,
        b.Hasta.Cinsiyet,
        b.ProvizyonTakipNo,
        tesis.Value.Basamak,
        b.Muayene is null ? null : new MuayeneOzeti(b.Muayene.Sikayet, b.Muayene.Bulgu),
        b.Tanilar.Select(t => t.Icd10Kodu).ToList(),
        b.Istemler.Select(i => new FaturaKalemi(i.Id, i.SutIslem!.Tanim(), i.Adet, i.Endikasyon, i.IstemZamani, i.SonucVar)).ToList());

    public DenetimSonucu Denetle(Basvuru b) => Motor.Denetle(Baglam(b));

    public async Task<(Basvuru? Basvuru, DenetimSonucu? Sonuc)> DenetleAsync(int basvuruId, CancellationToken ct = default)
    {
        var b = await TamBasvuru(db.Basvurular).FirstOrDefaultAsync(x => x.Id == basvuruId, ct);
        return b is null ? (null, null) : (b, Denetle(b));
    }
}

/// <summary>Laboratuvar sonucunun referans ve panik aralığına göre değerlendirilmesi.</summary>
public static class LabDegerlendirme
{
    public static (bool ReferansDisi, bool Panik) Degerlendir(LoincTest t, decimal deger)
    {
        var panik = (t.PanikAlt is { } pa && deger < pa) || (t.PanikUst is { } pu && deger > pu);
        var refDisi = panik || (t.RefAlt is { } ra && deger < ra) || (t.RefUst is { } ru && deger > ru);
        return (refDisi, panik);
    }
}
