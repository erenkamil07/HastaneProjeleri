namespace MiniHBYS.Core.Faturalama;

/// <summary>
/// Fatura öncesi denetim kuralı. Her kural tek bir kesinti nedenini temsil eder;
/// yeni kural eklemek için bu arayüzü uygulayıp <see cref="FaturaKuralMotoru"/>'na vermek yeterli.
/// </summary>
public interface IFaturaKurali
{
    string Kod { get; }
    string Ad { get; }
    IEnumerable<KuralBulgusu> Degerlendir(FaturaBaglami b);
}

internal static class KuralYardimci
{
    public static IReadOnlyDictionary<int, decimal> Kalem(FaturaKalemi k) =>
        new Dictionary<int, decimal> { [k.IstemId] = k.Tutar };

    public static IReadOnlyDictionary<int, decimal> Kalemler(IEnumerable<FaturaKalemi> kalemler) =>
        kalemler.GroupBy(k => k.IstemId).ToDictionary(g => g.Key, g => g.Sum(k => k.Tutar));
}

/// <summary>R01 — Muayene notunda şikâyet ve bulgu olmalı. Kesintilerin sayıca en sık nedeni.</summary>
public sealed class MuayeneNotuKurali : IFaturaKurali
{
    public string Kod => "R01";
    public string Ad => "Muayene notu eksik";

    public IEnumerable<KuralBulgusu> Degerlendir(FaturaBaglami b)
    {
        var eksik = new List<string>();
        if (string.IsNullOrWhiteSpace(b.Muayene?.Sikayet)) eksik.Add("şikâyet");
        if (string.IsNullOrWhiteSpace(b.Muayene?.Bulgu)) eksik.Add("muayene bulgusu");
        if (eksik.Count == 0) yield break;

        yield return new KuralBulgusu(Kod, Ad, KuralSeviyesi.Engelleyici,
            $"Muayene kaydında {string.Join(" ve ", eksik)} yok.",
            "Hekim muayene ekranında şikâyet ve fizik muayene bulgusunu doldurmalı; boş dosya SGK incelemesinde muayene bedelinin kesilmesine yol açar.",
            KuralYardimci.Kalemler(b.Kalemler.Where(k => k.Islem.Kategori == IslemKategorisi.Muayene)));
    }
}

/// <summary>R02 — Faturalanan başvuruda en az bir tanı (ICD-10) olmalı.</summary>
public sealed class TaniVarKurali : IFaturaKurali
{
    public string Kod => "R02";
    public string Ad => "Tanı girilmemiş";

    public IEnumerable<KuralBulgusu> Degerlendir(FaturaBaglami b)
    {
        if (b.TaniKodlari.Count > 0) yield break;
        yield return new KuralBulgusu(Kod, Ad, KuralSeviyesi.Engelleyici,
            "Başvuruya hiç ICD-10 tanısı girilmemiş.",
            "En az bir ön ya da kesin tanı ekleyin; tanısız işlemlerin tamamı kesinti riski taşır.",
            KuralYardimci.Kalemler(b.Kalemler));
    }
}

/// <summary>R03 — Endikasyon gerektiren işlemlerde istem gerekçesi yazılmış olmalı.</summary>
public sealed class EndikasyonKurali : IFaturaKurali
{
    public const int MinUzunluk = 10;
    public string Kod => "R03";
    public string Ad => "Endikasyon eksik";

    public IEnumerable<KuralBulgusu> Degerlendir(FaturaBaglami b)
    {
        foreach (var k in b.Kalemler.Where(k => k.Islem.EndikasyonZorunlu))
        {
            if ((k.Endikasyon?.Trim().Length ?? 0) >= MinUzunluk) continue;
            yield return new KuralBulgusu(Kod, Ad, KuralSeviyesi.Engelleyici,
                $"{k.Islem.Kod} {k.Islem.Ad} için endikasyon yazılmamış veya çok kısa.",
                $"İstem gerekçesini (klinik ön tanı, neden istendiği) en az {MinUzunluk} karakterle yazın.",
                KuralYardimci.Kalem(k));
        }
    }
}

/// <summary>R04 — İşlem, hastanın tanılarından en az biriyle uyumlu olmalı.</summary>
public sealed class TaniIslemUyumuKurali : IFaturaKurali
{
    public string Kod => "R04";
    public string Ad => "Tanı-işlem uyumsuzluğu";

    public IEnumerable<KuralBulgusu> Degerlendir(FaturaBaglami b)
    {
        foreach (var k in b.Kalemler.Where(k => k.Islem.UyumluTaniOnekleri.Count > 0))
        {
            var uyumlu = b.TaniKodlari.Any(t =>
                k.Islem.UyumluTaniOnekleri.Any(o => t.StartsWith(o, StringComparison.OrdinalIgnoreCase)));
            if (uyumlu) continue;
            yield return new KuralBulgusu(Kod, Ad, KuralSeviyesi.Uyari,
                $"{k.Islem.Kod} {k.Islem.Ad} girilen tanılarla uyumlu görünmüyor (beklenen: {string.Join(", ", k.Islem.UyumluTaniOnekleri)}).",
                "İşlemi gerektiren tanıyı ekleyin ya da endikasyonda gerekçeyi açıkça belirtin.",
                KuralYardimci.Kalem(k));
        }
    }
}

/// <summary>R05 — Aynı işlem aynı gün izin verilen adetten fazla girilmemeli.</summary>
public sealed class MukerrerIslemKurali : IFaturaKurali
{
    public string Kod => "R05";
    public string Ad => "Mükerrer işlem";

    public IEnumerable<KuralBulgusu> Degerlendir(FaturaBaglami b)
    {
        var gruplar = b.Kalemler.GroupBy(k => (k.Islem.Kod, Gun: k.IstemZamani.Date));
        foreach (var g in gruplar)
        {
            var islem = g.First().Islem;
            var toplam = g.Sum(k => k.Adet);
            if (toplam <= islem.GunlukMaxAdet) continue;
            var fazla = toplam - islem.GunlukMaxAdet;
            yield return new KuralBulgusu(Kod, Ad, KuralSeviyesi.Engelleyici,
                $"{islem.Kod} {islem.Ad} {g.Key.Gun:dd.MM.yyyy} tarihinde {toplam} kez girilmiş (en fazla {islem.GunlukMaxAdet}).",
                "Mükerrer istemi iptal edin; tekrar gerçekten yapıldıysa gerekçesini endikasyona yazın.",
                new Dictionary<int, decimal> { [g.Last().IstemId] = islem.Fiyat * fazla });
        }
    }
}

/// <summary>R06 — SGK'lı hastada MEDULA provizyon takip numarası olmalı.</summary>
public sealed class ProvizyonKurali : IFaturaKurali
{
    public string Kod => "R06";
    public string Ad => "Provizyon yok";

    public IEnumerable<KuralBulgusu> Degerlendir(FaturaBaglami b)
    {
        if (b.Guvence != SosyalGuvence.SGK || !string.IsNullOrWhiteSpace(b.ProvizyonTakipNo)) yield break;
        yield return new KuralBulgusu(Kod, Ad, KuralSeviyesi.Engelleyici,
            "SGK'lı hasta için MEDULA takip numarası alınmamış.",
            "Hasta kabul ekranından provizyonu yeniden deneyin; takip numarası olmadan fatura SGK'ya gönderilemez.",
            KuralYardimci.Kalemler(b.Kalemler));
    }
}

/// <summary>R07 — Cinsiyete özel işlemler (ör. mamografi, PSA) hastanın cinsiyetiyle uyumlu olmalı.</summary>
public sealed class CinsiyetKurali : IFaturaKurali
{
    public string Kod => "R07";
    public string Ad => "Cinsiyet uyumsuzluğu";

    public IEnumerable<KuralBulgusu> Degerlendir(FaturaBaglami b)
    {
        foreach (var k in b.Kalemler.Where(k => k.Islem.CinsiyetKisiti is not null && k.Islem.CinsiyetKisiti != b.HastaCinsiyeti))
        {
            yield return new KuralBulgusu(Kod, Ad, KuralSeviyesi.Engelleyici,
                $"{k.Islem.Kod} {k.Islem.Ad} yalnızca {(k.Islem.CinsiyetKisiti == Cinsiyet.Kadin ? "kadın" : "erkek")} hastalara faturalanabilir.",
                "Hatalı istemi iptal edin veya hasta kimlik bilgisini kontrol edin.",
                KuralYardimci.Kalem(k));
        }
    }
}

/// <summary>R08 — İşlem, tesisin basamağında faturalanabilir olmalı.</summary>
public sealed class BasamakKurali : IFaturaKurali
{
    public string Kod => "R08";
    public string Ad => "Basamak uygunsuzluğu";

    public IEnumerable<KuralBulgusu> Degerlendir(FaturaBaglami b)
    {
        foreach (var k in b.Kalemler.Where(k => k.Islem.MinBasamak > b.TesisBasamagi))
        {
            yield return new KuralBulgusu(Kod, Ad, KuralSeviyesi.Engelleyici,
                $"{k.Islem.Kod} {k.Islem.Ad} en az {k.Islem.MinBasamak}. basamak gerektiriyor; tesis {b.TesisBasamagi}. basamak.",
                "İşlemi tesisin basamağına uygun karşılığıyla değiştirin ya da hastayı sevk edin.",
                KuralYardimci.Kalem(k));
        }
    }
}

/// <summary>R09 — Faturalanan tetkikin sonucu dosyada bulunmalı.</summary>
public sealed class SonucVarKurali : IFaturaKurali
{
    public string Kod => "R09";
    public string Ad => "Tetkik sonucu yok";

    public IEnumerable<KuralBulgusu> Degerlendir(FaturaBaglami b)
    {
        foreach (var k in b.Kalemler.Where(k =>
                     k.Islem.Kategori is IslemKategorisi.Laboratuvar or IslemKategorisi.Goruntuleme && !k.SonucVar))
        {
            yield return new KuralBulgusu(Kod, Ad, KuralSeviyesi.Uyari,
                $"{k.Islem.Kod} {k.Islem.Ad} istenmiş ama sonucu dosyada yok.",
                "Sonuç girilmeden faturalamayın; sonucu olmayan tetkik SGK incelemesinde kesilir.",
                KuralYardimci.Kalem(k));
        }
    }
}
