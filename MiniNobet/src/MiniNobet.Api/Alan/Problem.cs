using MiniNobet.Api.Veri;

namespace MiniNobet.Api.Alan;

/// <summary>Gün ve görev türüne göre nöbet puanı. Yük adaleti nöbet sayısıyla değil puanla ölçülür.</summary>
public static class Puanlama
{
    public const decimal HaftaIci = 1.0m, Cuma = 1.25m, HaftaSonu = 1.5m, Tatil = 2.0m, Arife = 1.5m, IcapCarpani = 0.5m;

    public static decimal GunPuani(DateOnly g, Tatil? t) =>
        t is { YarimGun: false } ? Tatil
        : Math.Max(t is not null ? Arife : 0, g.DayOfWeek switch
        {
            DayOfWeek.Saturday or DayOfWeek.Sunday => HaftaSonu,
            DayOfWeek.Friday => Cuma,
            _ => HaftaIci,
        });

    public static decimal Puan(DateOnly g, Tatil? t, NobetTuru tur) => GunPuani(g, t) * (tur == NobetTuru.Icap ? IcapCarpani : 1);

    /// <summary>"Özel gün": hafta sonu veya tam gün resmî tatil. Ayrıca sayıca da adil dağıtılır.</summary>
    public static bool OzelGun(DateOnly g, Tatil? t) => g.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday || t is { YarimGun: false };

    public static int Adet(Gereksinim r, DateOnly g, Tatil? t) => OzelGun(g, t) ? r.HaftaSonuAdet : r.HaftaIciAdet;
}

public sealed record SlotTanimi(int Gun, int SlotNo, NobetTuru Tur, Unvan Unvan, double Puan, bool OzelGun);

public sealed record KisiTanimi(
    int Id, string Ad, Unvan Unvan, int Kidem, double YukKatsayisi, bool Muaf, int AylikEnFazla,
    /// <summary>Önceki kapanmış aylarda hedefin üstünde (+) / altında (−) tutulan toplam puan.</summary>
    double Bakiye = 0,
    /// <summary>Önceki ayın son günü 24 saat nöbet tuttu mu? (ayın 1'i nöbet sonrası izin)</summary>
    bool OncekiAySonGunNobet = false,
    /// <summary>Önceki ayın son günlerindeki nöbet günleri (0 = son gün, 1 = sondan bir önceki); sık nöbet kuralı için.</summary>
    int? OncekiAySonNobetUzakligi = null);

public sealed record Agirliklar(double Acik = 1000, double KidemEksik = 400, double Puan = 10, double OzelGun = 6,
    double Istemiyor = 12, double Istiyor = 3, double SikNobet = 4);

/// <summary>Bir birimin bir aylık nöbet problemi. Çözücü ve doğrulayıcı yalnızca bunu görür (veritabanından bağımsız).</summary>
public sealed class Problem
{
    public const int KidemEsigi = 2;
    public required DateOnly Baslangic { get; init; }
    public required int GunSayisi { get; init; }
    public required IReadOnlyList<KisiTanimi> Kisiler { get; init; }
    /// <summary>Gün, sonra SlotNo sırasında.</summary>
    public required IReadOnlyList<SlotTanimi> Slotlar { get; init; }
    public bool KidemliGerekli { get; init; }
    /// <summary>(kişi indeksi, gün) – onaylı izin.</summary>
    public HashSet<(int Kisi, int Gun)> Izinli { get; init; } = [];
    public Dictionary<(int Kisi, int Gun), TercihTuru> Tercihler { get; init; } = [];
    /// <summary>slot indeksi → kişi indeksi (sorumlunun sabitlediği).</summary>
    public Dictionary<int, int> Kilitli { get; init; } = [];
    public Agirliklar Agirlik { get; init; } = new();

    private double[]? _hedef, _ozHedef;
    public double[] HedefPuan => _hedef ??= Hedefleri(s => s.Puan);
    public double[] OzelGunHedef => _ozHedef ??= Hedefleri(s => s.OzelGun ? 1 : 0, bakiyeli: false);

    public DateOnly Tarih(int gun) => Baslangic.AddDays(gun);
    public int KisiIndeksi(int id) { for (var i = 0; i < Kisiler.Count; i++) if (Kisiler[i].Id == id) return i; return -1; }

    /// <summary>
    /// Adil pay: aynı unvandaki toplam iş, kişilerin (yük katsayısı × uygun gün oranı) ağırlığıyla paylaştırılır.
    /// Devreden bakiye: önceki aylarda fazla tutan kişinin hedefi farkın yarısı kadar düşer (iki ayda dengelenir).
    /// </summary>
    private double[] Hedefleri(Func<SlotTanimi, double> deger, bool bakiyeli = true)
    {
        var h = new double[Kisiler.Count];
        foreach (var unvan in Enum.GetValues<Unvan>())
        {
            var grup = Enumerable.Range(0, Kisiler.Count).Where(i => Kisiler[i].Unvan == unvan && !Kisiler[i].Muaf).ToList();
            if (grup.Count == 0) continue;
            var toplam = Slotlar.Where(s => s.Unvan == unvan).Sum(deger);
            var w = grup.ToDictionary(i => i, i => Kisiler[i].YukKatsayisi * Enumerable.Range(0, GunSayisi).Count(g => !Izinli.Contains((i, g))) / GunSayisi);
            var ws = w.Values.Sum();
            if (ws <= 0) continue;
            var ortBakiye = grup.Average(i => Kisiler[i].Bakiye);
            foreach (var i in grup)
                h[i] = toplam * w[i] / ws - (bakiyeli ? 0.5 * (Kisiler[i].Bakiye - ortBakiye) * (w[i] > 0 ? 1 : 0) : 0);
            // Kırpma sonrası toplamı koru
            var negatif = grup.Where(i => h[i] < 0).ToList();
            if (negatif.Count > 0)
            {
                foreach (var i in negatif) h[i] = 0;
                var fark = toplam - grup.Sum(i => h[i]);
                var pozitif = grup.Where(i => h[i] > 0).ToList();
                foreach (var i in pozitif) h[i] += fark / pozitif.Count;
            }
        }
        return h;
    }
}

public sealed record Ihlal(string Kod, bool Sert, string Mesaj, int? Gun = null, int? KisiId = null, int? SlotIndeksi = null);

/// <summary>
/// Bağımsız kural denetçisi. Çözücünün hızlı kontrollerinden ayrı yazılmıştır: çözücü çıktısı, elle düzenleme,
/// nöbet değişimi ve yayın aynı denetimden geçer. Sert kural ihlali olan çizelge yayınlanamaz.
/// </summary>
public static class Kurallar
{
    public static IReadOnlyDictionary<string, string> Aciklamalar { get; } = new Dictionary<string, string>
    {
        ["ACIK_SLOT"] = "Doldurulamayan görev",
        ["UNVAN_UYUMSUZ"] = "Görevin unvanı kişininkiyle uyuşmuyor",
        ["MUAF"] = "Nöbetten muaf personele görev",
        ["IZINLI"] = "Onaylı izin gününde görev",
        ["AYNI_GUN"] = "Aynı gün iki görev",
        ["NOBET_SONRASI"] = "24 saat nöbetin ertesi günü görev (nöbet sonrası izin)",
        ["AYLIK_SINIR"] = "Aylık en fazla nöbet sayısı aşıldı",
        ["KIDEMLI_YOK"] = "Asistan nöbet ekibinde kıdemli asistan yok",
        ["ISTEMEDIGI_GUN"] = "Kişinin istemediği gün",
        ["SIK_NOBET"] = "İki nöbet arasında yalnızca bir gün",
        ["HEDEF_SAPMASI"] = "Nöbet puanı adil paydan 1,5 puandan fazla sapıyor",
    };

    /// <summary>atamalar[slotIndeksi] = kişi indeksi ya da -1.</summary>
    public static List<Ihlal> Denetle(Problem p, IReadOnlyList<int> atamalar)
    {
        var l = new List<Ihlal>();
        var gunluk = new Dictionary<(int Kisi, int Gun), List<int>>();
        for (var s = 0; s < p.Slotlar.Count; s++)
        {
            var slot = p.Slotlar[s];
            var k = atamalar[s];
            var tarih = p.Tarih(slot.Gun).ToString("dd.MM");
            if (k < 0) { l.Add(new("ACIK_SLOT", true, $"{tarih}: {slot.Unvan} {slot.Tur} görevi boş.", slot.Gun, null, s)); continue; }
            var kisi = p.Kisiler[k];
            if (kisi.Unvan != slot.Unvan) l.Add(new("UNVAN_UYUMSUZ", true, $"{tarih}: {kisi.Ad} ({kisi.Unvan}) {slot.Unvan} görevine yazılmış.", slot.Gun, kisi.Id, s));
            if (kisi.Muaf) l.Add(new("MUAF", true, $"{tarih}: {kisi.Ad} nöbetten muaf.", slot.Gun, kisi.Id, s));
            if (p.Izinli.Contains((k, slot.Gun))) l.Add(new("IZINLI", true, $"{tarih}: {kisi.Ad} izinli.", slot.Gun, kisi.Id, s));
            if (p.Tercihler.TryGetValue((k, slot.Gun), out var tercih) && tercih == TercihTuru.Istemiyor)
                l.Add(new("ISTEMEDIGI_GUN", false, $"{tarih}: {kisi.Ad} bu gün nöbet istemediğini bildirmişti.", slot.Gun, kisi.Id, s));
            (gunluk.TryGetValue((k, slot.Gun), out var g) ? g : gunluk[(k, slot.Gun)] = []).Add(s);
        }

        for (var k = 0; k < p.Kisiler.Count; k++)
        {
            var kisi = p.Kisiler[k];
            var gunler = Enumerable.Range(0, p.GunSayisi).Where(g => gunluk.ContainsKey((k, g))).ToList();
            foreach (var g in gunler.Where(g => gunluk[(k, g)].Count > 1))
                l.Add(new("AYNI_GUN", true, $"{p.Tarih(g):dd.MM}: {kisi.Ad} aynı gün {gunluk[(k, g)].Count} göreve yazılmış.", g, kisi.Id));
            bool NobetVar(int g) => g < 0 ? kisi.OncekiAySonGunNobet && g == -1 : gunluk.TryGetValue((k, g), out var s) && s.Any(x => p.Slotlar[x].Tur == NobetTuru.Nobet);
            foreach (var g in gunler.Where(g => NobetVar(g - 1)))
                l.Add(new("NOBET_SONRASI", true, $"{p.Tarih(g):dd.MM}: {kisi.Ad} bir önceki gün 24 saat nöbetteydi.", g, kisi.Id));
            var sayi = gunler.Sum(g => gunluk[(k, g)].Count);
            if (sayi > kisi.AylikEnFazla) l.Add(new("AYLIK_SINIR", true, $"{kisi.Ad}: {sayi} görev (sınır {kisi.AylikEnFazla}).", null, kisi.Id));

            var nobetGunleri = gunler.Where(NobetVar).ToList();
            if (kisi.OncekiAySonNobetUzakligi is { } u) nobetGunleri.Insert(0, -1 - u);
            for (var i = 1; i < nobetGunleri.Count; i++)
                if (nobetGunleri[i] - nobetGunleri[i - 1] == 2 && nobetGunleri[i] >= 0)
                    l.Add(new("SIK_NOBET", false, $"{p.Tarih(nobetGunleri[i]):dd.MM}: {kisi.Ad} iki gün önce de nöbetteydi.", nobetGunleri[i], kisi.Id));

            if (!kisi.Muaf)
            {
                var puan = gunler.SelectMany(g => gunluk[(k, g)]).Sum(s => p.Slotlar[s].Puan);
                if (Math.Abs(puan - p.HedefPuan[k]) > 1.5)
                    l.Add(new("HEDEF_SAPMASI", false, $"{kisi.Ad}: {puan:0.##} puan, adil pay {p.HedefPuan[k]:0.##}.", null, kisi.Id));
            }
        }

        if (p.KidemliGerekli)
            for (var g = 0; g < p.GunSayisi; g++)
            {
                var ekip = Enumerable.Range(0, p.Slotlar.Count).Where(s => p.Slotlar[s].Gun == g && p.Slotlar[s].Tur == NobetTuru.Nobet && p.Slotlar[s].Unvan == Unvan.Asistan).ToList();
                if (ekip.Count == 0 || ekip.Any(s => atamalar[s] < 0)) continue; // açık slot zaten raporlandı
                if (!ekip.Any(s => p.Kisiler[atamalar[s]].Kidem >= Problem.KidemEsigi))
                    l.Add(new("KIDEMLI_YOK", true, $"{p.Tarih(g):dd.MM}: asistan ekibinde {Problem.KidemEsigi}. yılını doldurmuş asistan yok.", g));
            }
        return l.OrderByDescending(i => i.Sert).ThenBy(i => i.Gun ?? -1).ToList();
    }
}
