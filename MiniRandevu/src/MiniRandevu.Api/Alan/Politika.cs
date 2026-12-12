using MiniRandevu.Api.Veri;

namespace MiniRandevu.Api.Alan;

public enum RiskBandi { Dusuk, Orta, Yuksek, CokYuksek }
public enum Aksiyon { Yok, SmsOnay, Arama, AramaVeEk }

public sealed record Neden(string Ozellik, string Metin, double Katki);
public sealed record Tahmin(double Risk, RiskBandi Bant, Aksiyon Aksiyon, IReadOnlyList<Neden> Artiran, IReadOnlyList<Neden> Azaltan);

/// <summary>
/// Model yalnız EK DESTEK için kullanılır (hatırlatma, arama, ek randevu yeri). Riskli hastanın randevusu
/// iptal edilmez, ertelenmez, ondan randevu esirgenmez: tahmin hizmeti kısıtlamak için değil, artırmak için.
/// </summary>
public static class RiskPolitikasi
{
    public const double Orta = 0.15, Yuksek = 0.30, CokYuksek = 0.50;

    public static RiskBandi Bant(double p) => p >= CokYuksek ? RiskBandi.CokYuksek : p >= Yuksek ? RiskBandi.Yuksek : p >= Orta ? RiskBandi.Orta : RiskBandi.Dusuk;

    public static Aksiyon Oneri(double p) => Bant(p) switch
    {
        RiskBandi.Orta => Aksiyon.SmsOnay,       // standart SMS'e ek olarak "gelecek misiniz? E/H" onayı
        RiskBandi.Yuksek => Aksiyon.Arama,       // bir gün önce sekreter arar
        RiskBandi.CokYuksek => Aksiyon.AramaVeEk, // arama + bu slot ek randevu için ilk aday
        _ => Aksiyon.Yok,
    };

    public static Tahmin Acikla(LojistikModel m, RandevuGirdisi g, int adet = 3, double esik = 0.05)
    {
        var x = Ozellikler.Cikar(g);
        var p = m.Olasilik(x);
        var k = m.Katkilar(x);
        var liste = k.Select((v, j) => (j, v)).ToList();
        Neden N((int j, double v) t) => new(m.Ozellikler[t.j], Ozellikler.Aciklama(m.Ozellikler[t.j], g), Math.Round(t.v, 3));
        // Bilgi taşımayan "değil" durumlarını (ör. Pazartesi değil → hafif düşüş) gösterme
        bool Anlamli((int j, double v) t) => x[t.j] != 0 || m.Ozellikler[t.j] is "gecmis_oran" or "gecmis_sayi" or "bekleme" or "mesafe" or "ilk_muayene";
        return new Tahmin(Math.Round(p, 4), Bant(p), Oneri(p),
            liste.Where(t => t.v > esik && Anlamli(t)).OrderByDescending(t => t.v).Take(adet).Select(N).ToList(),
            liste.Where(t => t.v < -esik && Anlamli(t)).OrderBy(t => t.v).Take(2).Select(N).ToList());
    }
}

/// <summary>
/// YALNIZ SİMÜLASYON. Sentetik dünyanın "gerçek" davranışı: model bu formülü görmez, yalnız sonuçlarını görür.
/// Hastanın gizli eğilimi (SimEgilim) modelde yoktur; model onu geçmiş gelmeme oranından tahmin etmeye çalışır.
/// Cinsiyetin gerçek etkisi sıfırdır. Hatırlatmalar riski düşürür; bu, müdahale etkisinin ölçülebilmesini sağlar.
/// </summary>
public static class Simulasyon
{
    private static readonly Dictionary<string, double> PolEtkisi = new()
    {
        ["DAH"] = 0, ["KBB"] = 0.1, ["GOZ"] = -0.2, ["ORT"] = 0.05, ["PSK"] = 0.7, ["DRM"] = 0.3,
    };

    public static double GercekLogit(double egilim, RandevuGirdisi g, IEnumerable<HatirlatmaSonucu>? hatirlatmalar = null)
    {
        var yas = g.Yas;
        var s = -3.45 + egilim
            + 0.40 * Math.Log(1 + g.BeklemeGunu)
            + (yas < 18 ? 0.15 : 0) + (yas is >= 18 and < 35 ? 0.5 : 0) + (yas >= 65 ? -0.4 : 0)
            + (g.Zaman.DayOfWeek == DayOfWeek.Monday ? 0.25 : 0) + (g.Zaman.DayOfWeek == DayOfWeek.Friday ? 0.3 : 0)
            + (g.Zaman.Hour == 8 ? 0.25 : 0) + (g.Zaman.Hour >= 13 ? 0.15 : 0)
            + 0.25 * Math.Log(1 + g.MesafeKm)
            + (g.IlkMuayene ? 0.25 : 0)
            + g.Kanal switch { RandevuKanali.Telefon => 0.15, RandevuKanali.Kontrol => -0.7, RandevuKanali.Gise => -2.5, RandevuKanali.Ek => -0.3, _ => 0 }
            + PolEtkisi.GetValueOrDefault(g.PoliklinikKod);
        foreach (var h in hatirlatmalar ?? [])
            s += h switch { HatirlatmaSonucu.Onayladi => -1.3, HatirlatmaSonucu.Gonderildi => -0.25, _ => 0 };
        return s;
    }

    public static bool GelmediMi(double egilim, RandevuGirdisi g, IEnumerable<HatirlatmaSonucu>? h, Random r) =>
        r.NextDouble() < LojistikModel.Sigmoid(GercekLogit(egilim, g, h));
}
