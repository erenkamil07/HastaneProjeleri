using MiniRandevu.Api.Veri;

namespace MiniRandevu.Api.Alan;

/// <summary>Hastanın randevu alındığı ana kadarki geçmişi (sızıntı yok: sonradan olan hiçbir şey girmez).</summary>
public sealed record HastaGecmisi(int Toplam, int Gelmedi, bool SonGelmedi)
{
    public static readonly HastaGecmisi Bos = new(0, 0, false);

    /// <summary>Az geçmişi olan hastada ham oran yanıltır (1/1 = %100). Bayes yumuşatma: önsel oranla harmanla.</summary>
    public double YumusakOran(double onsel = 0.15, double agirlik = 4) => (Gelmedi + onsel * agirlik) / (Toplam + agirlik);
}

public sealed record RandevuGirdisi(
    DateTime Zaman, DateTime OlusturmaZamani, DateOnly DogumTarihi, double MesafeKm,
    bool IlkMuayene, RandevuKanali Kanal, string PoliklinikKod, HastaGecmisi Gecmis)
{
    public int BeklemeGunu => Math.Max(0, (Zaman.Date - OlusturmaZamani.Date).Days);
    public int Yas => Ozellikler.Yas(DogumTarihi, DateOnly.FromDateTime(Zaman));
}

public sealed record OzellikTanimi(string Ad, string Etiket);

/// <summary>
/// Özellik mühendisliği. Bilerek DIŞARIDA bırakılanlar: cinsiyet (ayrımcılık riski, açıklama gücü yok),
/// hatırlatma/SMS durumu (tahminden SONRA yapılan müdahale; modele girerse etkisini kendisi ölçemez).
/// </summary>
public static class Ozellikler
{
    public const string ReferansPoliklinik = "DAH";
    public static readonly string[] Poliklinikler = ["KBB", "GOZ", "ORT", "PSK", "DRM"];

    public static readonly OzellikTanimi[] Tanimlar =
    [
        new("gecmis_oran", "Geçmiş gelmeme oranı (yumuşatılmış)"),
        new("gecmis_sayi", "Geçmiş randevu sayısı (log)"),
        new("son_gelmedi", "Son randevusuna gelmedi"),
        new("bekleme", "Bekleme süresi (log gün)"),
        new("yas_cocuk", "Yaş < 18"),
        new("yas_genc", "Yaş 18–34"),
        new("yas_ileri", "Yaş 65+"),
        new("pazartesi", "Pazartesi"),
        new("cuma", "Cuma"),
        new("ilk_slot", "Günün ilk saati (08:00–09:00)"),
        new("ogleden_sonra", "Öğleden sonra"),
        new("mesafe", "Hastaneye uzaklık (log km)"),
        new("ilk_muayene", "Bu poliklinikte ilk muayene"),
        new("kanal_telefon", "Telefonla alınmış"),
        new("kanal_kontrol", "Hekimin verdiği kontrol randevusu"),
        .. Poliklinikler.Select(p => new OzellikTanimi("pol_" + p, p + " polikliniği")),
    ];

    public static string[] Adlar => Tanimlar.Select(t => t.Ad).ToArray();

    public static int Yas(DateOnly dogum, DateOnly gun)
    {
        var y = gun.Year - dogum.Year;
        return dogum > gun.AddYears(-y) ? y - 1 : y;
    }

    public static double[] Cikar(RandevuGirdisi g)
    {
        var yas = g.Yas;
        var saat = g.Zaman.Hour;
        double B(bool b) => b ? 1 : 0;
        return
        [
            g.Gecmis.YumusakOran(),
            Math.Log(1 + g.Gecmis.Toplam),
            B(g.Gecmis.SonGelmedi),
            Math.Log(1 + g.BeklemeGunu),
            B(yas < 18),
            B(yas is >= 18 and < 35),
            B(yas >= 65),
            B(g.Zaman.DayOfWeek == DayOfWeek.Monday),
            B(g.Zaman.DayOfWeek == DayOfWeek.Friday),
            B(saat == 8),
            B(saat >= 13),
            Math.Log(1 + Math.Max(0, g.MesafeKm)),
            B(g.IlkMuayene),
            B(g.Kanal == RandevuKanali.Telefon),
            B(g.Kanal == RandevuKanali.Kontrol),
            .. Poliklinikler.Select(p => B(g.PoliklinikKod == p)),
        ];
    }

    /// <summary>Bir katkıyı sekreterin anlayacağı cümleye çevirir.</summary>
    public static string Aciklama(string ad, RandevuGirdisi g) => ad switch
    {
        "gecmis_oran" => g.Gecmis.Toplam == 0 ? "Geçmiş randevusu yok"
            : g.Gecmis.Gelmedi == 0 ? $"Geçmiş {g.Gecmis.Toplam} randevusunun hepsine gelmiş"
            : $"Geçmişte {g.Gecmis.Toplam} randevunun {g.Gecmis.Gelmedi} tanesine gelmemiş",
        "gecmis_sayi" => g.Gecmis.Toplam == 0 ? "Hastanede ilk randevusu" : $"{g.Gecmis.Toplam} geçmiş randevu",
        "son_gelmedi" => g.Gecmis.SonGelmedi ? "Son randevusuna gelmemiş" : "Son randevusuna gelmiş",
        "bekleme" => g.BeklemeGunu == 0 ? "Aynı gün alınmış" : $"Randevu {g.BeklemeGunu} gün önce alınmış",
        "yas_cocuk" => "Çocuk hasta (veli getiriyor)",
        "yas_genc" => $"Genç yetişkin ({g.Yas} yaş)",
        "yas_ileri" => $"{g.Yas} yaş",
        "pazartesi" => "Pazartesi randevusu",
        "cuma" => "Cuma randevusu",
        "ilk_slot" => "Günün ilk saati",
        "ogleden_sonra" => "Öğleden sonra",
        "mesafe" => $"Hastaneye {g.MesafeKm:0} km",
        "ilk_muayene" => g.IlkMuayene ? "Bu poliklinikte ilk muayene" : "Bu poliklinikte daha önce muayene olmuş",
        "kanal_telefon" => "Telefonla alınmış",
        "kanal_kontrol" => g.Kanal == RandevuKanali.Kontrol ? "Hekimin verdiği kontrol randevusu" : "Kontrol randevusu değil",
        _ when ad.StartsWith("pol_") => Tanimlar.First(t => t.Ad == ad).Etiket,
        _ => ad,
    };
}
