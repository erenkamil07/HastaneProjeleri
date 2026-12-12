namespace MiniHBYS.Core.Faturalama;

public enum Cinsiyet { Erkek = 1, Kadin = 2 }

public enum SosyalGuvence { SGK = 1, Ucretli = 2, OzelSigorta = 3 }

public enum IslemKategorisi { Muayene = 1, Laboratuvar = 2, Goruntuleme = 3, Girisimsel = 4 }

public enum KuralSeviyesi { Uyari = 1, Engelleyici = 2 }

/// <summary>Kural motorunun ihtiyaç duyduğu SUT işlem bilgisi (veritabanından bağımsız).</summary>
public sealed record SutIslemTanimi(
    string Kod,
    string Ad,
    IslemKategorisi Kategori,
    decimal Fiyat,
    bool EndikasyonZorunlu = false,
    IReadOnlyList<string>? UyumluTaniOnekleri = null,
    int GunlukMaxAdet = 1,
    Cinsiyet? CinsiyetKisiti = null,
    int MinBasamak = 1)
{
    public IReadOnlyList<string> UyumluTaniOnekleri { get; init; } = UyumluTaniOnekleri ?? [];
}

/// <summary>Faturaya girecek tek bir hizmet satırı.</summary>
public sealed record FaturaKalemi(
    int IstemId,
    SutIslemTanimi Islem,
    int Adet,
    string? Endikasyon,
    DateTime IstemZamani,
    bool SonucVar)
{
    public decimal Tutar => Islem.Fiyat * Adet;
}

public sealed record MuayeneOzeti(string? Sikayet, string? Bulgu);

/// <summary>Bir başvurunun fatura öncesi denetimi için gereken tüm bilgi.</summary>
public sealed record FaturaBaglami(
    int BasvuruId,
    SosyalGuvence Guvence,
    Cinsiyet HastaCinsiyeti,
    string? ProvizyonTakipNo,
    int TesisBasamagi,
    MuayeneOzeti? Muayene,
    IReadOnlyList<string> TaniKodlari,
    IReadOnlyList<FaturaKalemi> Kalemler)
{
    public decimal ToplamTutar => Kalemler.Sum(k => k.Tutar);
}

/// <summary>
/// Bir kuralın bulduğu sorun. <see cref="KalemRiskleri"/>: hangi istem satırının ne kadarlık kısmı
/// kesinti riski taşıyor (istem id → tutar). Aynı satır birden çok kurala takılırsa motor en büyüğünü sayar.
/// </summary>
public sealed record KuralBulgusu(
    string KuralKodu,
    string KuralAdi,
    KuralSeviyesi Seviye,
    string Mesaj,
    string Oneri,
    IReadOnlyDictionary<int, decimal> KalemRiskleri)
{
    /// <summary>Bulgu tek bir istem satırına aitse onun id'si; başvuru genelindeyse null.</summary>
    public int? IstemId => KalemRiskleri.Count == 1 ? KalemRiskleri.Keys.First() : null;
    public decimal RiskliTutar => KalemRiskleri.Values.Sum();
}

public sealed record DenetimSonucu(
    IReadOnlyList<KuralBulgusu> Bulgular,
    int RiskSkoru,
    decimal ToplamTutar,
    decimal RiskliTutar)
{
    public bool FaturalanabilirMi => Bulgular.All(b => b.Seviye != KuralSeviyesi.Engelleyici);
}
