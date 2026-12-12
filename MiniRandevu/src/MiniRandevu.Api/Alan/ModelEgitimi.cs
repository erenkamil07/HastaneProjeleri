using System.Text.Json;
using MiniRandevu.Api.Veri;

namespace MiniRandevu.Api.Alan;

/// <summary>Modelin ihtiyaç duyduğu randevu bilgisi (EF'den bağımsız; tohum verisi ve servis aynı yolu kullanır).</summary>
public sealed record RandevuKaydi(
    int Id, int HastaId, DateTime Zaman, DateTime OlusturmaZamani, RandevuKanali Kanal, bool IlkMuayene,
    RandevuDurumu Durum, string PoliklinikKod, DateOnly DogumTarihi, double MesafeKm, bool Mudahale = false);

/// <summary>Hasta başına sonuçlanmış randevuların zaman sıralı listesi + önek toplamları: "t anına kadarki geçmiş" O(log n).</summary>
public sealed class GecmisIndeksi
{
    private readonly Dictionary<int, (DateTime[] Zaman, int[] GelmediOnek, bool[] Gelmedi)> _h = [];

    public GecmisIndeksi(IEnumerable<(int HastaId, DateTime Zaman, bool Gelmedi)> sonuclanan)
    {
        foreach (var g in sonuclanan.GroupBy(s => s.HastaId))
        {
            var s = g.OrderBy(x => x.Zaman).ToArray();
            var onek = new int[s.Length + 1];
            for (var i = 0; i < s.Length; i++) onek[i + 1] = onek[i] + (s[i].Gelmedi ? 1 : 0);
            _h[g.Key] = (s.Select(x => x.Zaman).ToArray(), onek, s.Select(x => x.Gelmedi).ToArray());
        }
    }

    /// <summary>Zamanı kesinlikle 'once'den küçük sonuçlanmış randevular.</summary>
    public HastaGecmisi Oncesi(int hastaId, DateTime once)
    {
        if (!_h.TryGetValue(hastaId, out var h)) return HastaGecmisi.Bos;
        int lo = 0, hi = h.Zaman.Length; // ilk Zaman >= once
        while (lo < hi) { var m = (lo + hi) / 2; if (h.Zaman[m] < once) lo = m + 1; else hi = m; }
        return lo == 0 ? HastaGecmisi.Bos : new HastaGecmisi(lo, h.GelmediOnek[lo], h.Gelmedi[lo - 1]);
    }
}

/// <summary>Agirlik: standart ölçekte (karşılaştırılabilir). OlasilikOrani: anlamlı bir birim değişimde gelmeme odds'unun çarpanı.</summary>
public sealed record KatsayiOzeti(string Ad, string Etiket, double Agirlik, double OlasilikOrani, string Birim);

public sealed record EgitimSonucu(
    LojistikModel Model, DegerlendirmeSonucu Test, double BasitKuralAuc,
    DateOnly VeriBaslangic, DateOnly TestBaslangic, DateOnly VeriBitis, int EgitimOrnek, int TestOrnek,
    IReadOnlyList<KatsayiOzeti> Katsayilar, int MudahaleHaric);

public static class ModelEgitimi
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>Gişe (aynı gün, hasta zaten kapıda) ve ek randevular farklı süreçler; risk yönetimi planlı randevular içindir.</summary>
    public static bool Modellenir(RandevuKanali k) => k is RandevuKanali.Mhrs or RandevuKanali.Telefon or RandevuKanali.Kontrol;

    /// <summary>
    /// Hatırlatma yapılmış randevunun etiketi müdahaleyle değişmiştir (aranan riskli hasta geldi → model "yanıldı" sanılır).
    /// Bu randevular eğitim ve test ETİKETİ olarak kullanılmaz; hastanın geçmişini hesaplarken ise kullanılır.
    /// </summary>
    public static bool EgitimeUygun(RandevuKaydi r) => Modellenir(r.Kanal) && !r.Mudahale && r.Durum is RandevuDurumu.Geldi or RandevuDurumu.Gelmedi;

    public static GecmisIndeksi Indeks(IEnumerable<RandevuKaydi> kayitlar) => new(kayitlar
        .Where(r => r.Durum is RandevuDurumu.Geldi or RandevuDurumu.Gelmedi)
        .Select(r => (r.HastaId, r.Zaman, r.Durum == RandevuDurumu.Gelmedi)));

    /// <summary>Geçmiş, varsayılan olarak randevunun ALINDIĞI ana kadar (eğitimde sızıntıyı önler).</summary>
    public static RandevuGirdisi Girdi(RandevuKaydi r, GecmisIndeksi g, DateTime? gecmisKesim = null) =>
        new(r.Zaman, r.OlusturmaZamani, r.DogumTarihi, r.MesafeKm, r.IlkMuayene, r.Kanal, r.PoliklinikKod,
            g.Oncesi(r.HastaId, gecmisKesim ?? r.OlusturmaZamani));

    /// <summary>
    /// Zaman bazlı doğrulama: son %testOrani dönem test. Rastgele bölme geleceği geçmişle karıştırır ve iyimser sonuç verir.
    /// Raporlanan metrikler test döneminden; yayınlanan model ise tüm veriyle yeniden eğitilir.
    /// </summary>
    public static EgitimSonucu Egit(IReadOnlyList<RandevuKaydi> tumKayitlar, double testOrani = 0.2, double lambda = 2.0)
    {
        var indeks = Indeks(tumKayitlar);
        var veri = tumKayitlar.Where(EgitimeUygun).OrderBy(r => r.Zaman).ToList();
        if (veri.Count < 200) throw new InvalidOperationException($"Eğitim için yeterli sonuçlanmış randevu yok ({veri.Count}).");

        var testBas = DateOnly.FromDateTime(veri[(int)(veri.Count * (1 - testOrani))].Zaman);
        var X = veri.Select(r => Ozellikler.Cikar(Girdi(r, indeks))).ToList();
        var y = veri.Select(r => r.Durum == RandevuDurumu.Gelmedi ? 1 : 0).ToList();
        var egitimIdx = Enumerable.Range(0, veri.Count).Where(i => DateOnly.FromDateTime(veri[i].Zaman) < testBas).ToList();
        var testIdx = Enumerable.Range(0, veri.Count).Where(i => DateOnly.FromDateTime(veri[i].Zaman) >= testBas).ToList();

        var adlar = Ozellikler.Adlar;
        var deneme = LojistikModel.Egit(adlar, egitimIdx.Select(i => X[i]).ToList(), egitimIdx.Select(i => y[i]).ToList(), lambda);
        var testY = testIdx.Select(i => y[i]).ToList();
        var test = Degerlendirme.Hesapla(testIdx.Select(i => deneme.Olasilik(X[i])).ToList(), testY);
        // Kıyas: yalnız "geçmiş gelmeme oranı"na bakan basit kural
        var basit = Degerlendirme.Auc(testIdx.Select(i => X[i][0]).ToList(), testY);

        var model = LojistikModel.Egit(adlar, X, y, lambda);
        var katsayilar = Ozellikler.Tanimlar.Select((t, j) =>
        {
            var (carpan, birim) = t.Ad switch
            {
                "gecmis_oran" => (0.1, "+10 puan"),
                "gecmis_sayi" or "bekleme" or "mesafe" => (Math.Log(2), "2 katına çıkınca"),
                _ => (1.0, "var / yok"),
            };
            return new KatsayiOzeti(t.Ad, t.Etiket, Math.Round(model.Agirlik[j], 4), Math.Round(Math.Pow(model.OlasilikOrani(j), carpan), 3), birim);
        }).ToList();

        return new EgitimSonucu(model, test, Math.Round(basit, 4),
            DateOnly.FromDateTime(veri[0].Zaman), testBas, DateOnly.FromDateTime(veri[^1].Zaman),
            egitimIdx.Count, testIdx.Count, katsayilar,
            tumKayitlar.Count(r => r.Mudahale && ModelEgitimi.Modellenir(r.Kanal) && r.Durum is RandevuDurumu.Geldi or RandevuDurumu.Gelmedi));
    }

    public static ModelSurumu Surume(EgitimSonucu s, string ad, string egiten, DateTime zaman) => new()
    {
        Ad = ad, Egiten = egiten, EgitimZamani = zaman,
        VeriBaslangic = s.VeriBaslangic, TestBaslangic = s.TestBaslangic, VeriBitis = s.VeriBitis,
        EgitimOrnek = s.EgitimOrnek, TestOrnek = s.TestOrnek,
        TabanOran = s.Test.TabanOran, Auc = s.Test.Auc, Brier = s.Test.Brier, TabanBrier = s.Test.TabanBrier, LogLoss = s.Test.LogLoss,
        ParametreJson = JsonSerializer.Serialize(s.Model, Json),
        DegerlendirmeJson = JsonSerializer.Serialize(new { s.Test, s.BasitKuralAuc, s.Katsayilar, s.Model.Iterasyon, s.Model.Lambda, s.MudahaleHaric }, Json),
    };

    public static LojistikModel Yukle(string parametreJson) =>
        JsonSerializer.Deserialize<LojistikModel>(parametreJson, Json) ?? throw new InvalidOperationException("Model parametreleri okunamadı.");
}
