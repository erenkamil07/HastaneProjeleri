using MiniRandevu.Api.Alan;
using MiniRandevu.Api.Veri;

namespace MiniRandevu.Tests;

public class LojistikModelTestleri
{
    /// <summary>Bilinen katsayılarla veri üret; model onları geri bulmalı.</summary>
    private static (List<double[]> X, List<int> y) Uret(int n, double b0, double b1, double b2, int tohum = 7)
    {
        var r = new Random(tohum);
        var X = new List<double[]>(); var y = new List<int>();
        for (var i = 0; i < n; i++)
        {
            var x1 = r.NextDouble() * 4 - 2;      // sürekli
            var x2 = r.Next(2);                    // ikili
            X.Add([x1, x2]);
            y.Add(r.NextDouble() < LojistikModel.Sigmoid(b0 + b1 * x1 + b2 * x2) ? 1 : 0);
        }
        return (X, y);
    }

    [Fact]
    public void Bilinen_katsayilari_geri_bulur()
    {
        var (X, y) = Uret(40000, -1.5, 0.8, 1.2);
        var m = LojistikModel.Egit(["x1", "x2"], X, y, lambda: 0.01);
        // OlasilikOrani(j) = exp(ham ölçekteki katsayı)
        Assert.InRange(Math.Log(m.OlasilikOrani(0)), 0.74, 0.86);
        Assert.InRange(Math.Log(m.OlasilikOrani(1)), 1.12, 1.28);
        Assert.InRange(m.Iterasyon, 2, 15); // Newton birkaç adımda yakınsar
    }

    [Fact]
    public void Katkilar_ve_kesisim_logiti_verir()
    {
        var (X, y) = Uret(3000, -1, 0.5, 0.7);
        var m = LojistikModel.Egit(["x1", "x2"], X, y);
        var x = new[] { 1.3, 1.0 };
        Assert.Equal(m.Logit(x), m.Kesisim + m.Katkilar(x).Sum(), 10);
        Assert.Equal(LojistikModel.Sigmoid(m.Logit(x)), m.Olasilik(x), 12);
    }

    [Fact]
    public void Ayrilabilir_veride_L2_agirliklari_sonlu_tutar()
    {
        var X = Enumerable.Range(0, 200).Select(i => new double[] { i < 100 ? -1 - i * 0.01 : 1 + i * 0.01 }).ToList();
        var y = Enumerable.Range(0, 200).Select(i => i < 100 ? 0 : 1).ToList();
        var m = LojistikModel.Egit(["x"], X, y, lambda: 1);
        Assert.True(double.IsFinite(m.Agirlik[0]) && m.Agirlik[0] > 0 && m.Agirlik[0] < 50);
    }

    [Fact]
    public void Sabit_sutun_hata_vermez_ve_etkisizdir()
    {
        var (X0, y) = Uret(2000, -1, 0.6, 0);
        var X = X0.Select(r => new[] { r[0], 5.0 }).ToList();
        var m = LojistikModel.Egit(["x1", "sabit"], X, y);
        Assert.Equal(0, m.Agirlik[1], 6);
    }

    [Fact]
    public void Belirlenimci_ve_json_ile_ayni_sonucu_verir()
    {
        var (X, y) = Uret(2000, -1, 0.6, 0.4);
        var a = LojistikModel.Egit(["x1", "x2"], X, y);
        var b = LojistikModel.Egit(["x1", "x2"], X, y);
        Assert.Equal(a.Agirlik, b.Agirlik);
        var yuklu = ModelEgitimi.Yukle(System.Text.Json.JsonSerializer.Serialize(a, ModelEgitimi.Json));
        Assert.Equal(a.Olasilik([0.3, 1]), yuklu.Olasilik([0.3, 1]), 12);
    }

    [Fact]
    public void Ozellik_sayisi_uyusmazsa_hata()
    {
        var (X, y) = Uret(500, -1, 0.6, 0.4);
        var m = LojistikModel.Egit(["x1", "x2"], X, y);
        Assert.Throws<ArgumentException>(() => m.Olasilik([1.0]));
        Assert.Throws<ArgumentException>(() => LojistikModel.Egit(["x"], [], []));
    }

    [Fact]
    public void Sigmoid_uc_degerlerde_tasmaz()
    {
        Assert.Equal(1, LojistikModel.Sigmoid(1000), 12);
        Assert.Equal(0, LojistikModel.Sigmoid(-1000), 12);
        Assert.Equal(0.5, LojistikModel.Sigmoid(0));
    }

    [Fact]
    public void Cholesky_cozumu()
    {
        var H = new double[,] { { 4, 2 }, { 2, 3 } };
        var x = LojistikModel.Coz(H, [10, 8]); // 4a+2b=10, 2a+3b=8 → a=1.75, b=1.5
        Assert.Equal(1.75, x[0], 10);
        Assert.Equal(1.5, x[1], 10);
    }
}

public class DegerlendirmeTestleri
{
    [Fact]
    public void Auc_bilinen_ornekler()
    {
        Assert.Equal(1.0, Degerlendirme.Auc([0.1, 0.2, 0.8, 0.9], [0, 0, 1, 1]));
        Assert.Equal(0.0, Degerlendirme.Auc([0.9, 0.8, 0.2, 0.1], [0, 0, 1, 1]));
        Assert.Equal(0.5, Degerlendirme.Auc([0.3, 0.3, 0.3, 0.3], [0, 1, 0, 1])); // eşitlikler yarım sayılır
        Assert.Equal(0.75, Degerlendirme.Auc([0.1, 0.4, 0.35, 0.8], [0, 0, 1, 1]));
        Assert.True(double.IsNaN(Degerlendirme.Auc([0.1, 0.2], [0, 0])));
    }

    [Fact]
    public void Brier_ve_logloss()
    {
        Assert.Equal(0.0, Degerlendirme.Brier([0.0, 1.0], [0, 1]));
        Assert.Equal(0.25, Degerlendirme.Brier([0.5, 0.5], [0, 1]));
        Assert.Equal(Math.Log(2), Degerlendirme.LogLoss([0.5, 0.5], [0, 1]), 10);
    }

    [Fact]
    public void Kalibrasyon_ve_lift()
    {
        var p = Enumerable.Range(0, 100).Select(i => i / 100.0).ToList();
        var y = p.Select(v => v >= 0.5 ? 1 : 0).ToList();
        var k = Degerlendirme.Kalibrasyon(p, y, 10);
        Assert.Equal(10, k.Count);
        Assert.All(k, b => Assert.Equal(10, b.N));
        Assert.Equal(0.045, k[0].OrtTahmin, 6);
        Assert.Equal(1.0, k[^1].GercekOran);
        var lift = Degerlendirme.Lift(p, y, [50]);
        Assert.Equal(100, lift[0].YakalananYuzde); // en riskli yarı tüm gelmeyenleri içerir
    }

    [Fact]
    public void Roc_baslangic_ve_bitis()
    {
        var r = Degerlendirme.Roc([0.1, 0.4, 0.35, 0.8], [0, 0, 1, 1]);
        Assert.Equal((0.0, 0.0), (r[0].Fpr, r[0].Tpr));
        Assert.Equal((1.0, 1.0), (r[^1].Fpr, r[^1].Tpr));
    }
}

public class GecmisVeOzellikTestleri
{
    private static readonly DateTime T = new(2026, 6, 1, 10, 0, 0);

    [Fact]
    public void Gecmis_yalniz_kesimden_oncesini_sayar()
    {
        var g = new GecmisIndeksi([(1, T.AddDays(-10), true), (1, T.AddDays(-5), false), (1, T, true), (1, T.AddDays(3), true)]);
        Assert.Equal(new HastaGecmisi(2, 1, false), g.Oncesi(1, T)); // T anındaki randevu dahil değil
        Assert.Equal(new HastaGecmisi(3, 2, true), g.Oncesi(1, T.AddMinutes(1)));
        Assert.Equal(HastaGecmisi.Bos, g.Oncesi(1, T.AddDays(-30)));
        Assert.Equal(HastaGecmisi.Bos, g.Oncesi(99, T));
    }

    [Fact]
    public void Yumusatilmis_oran_az_gecmiste_onsele_yakindir()
    {
        Assert.Equal(0.15, HastaGecmisi.Bos.YumusakOran(), 10);
        Assert.Equal(0.32, new HastaGecmisi(1, 1, true).YumusakOran(), 10); // ham %100 değil
        Assert.Equal(20.6 / 44, new HastaGecmisi(40, 20, false).YumusakOran(), 10);
    }

    [Fact]
    public void Egitim_girdisi_randevu_alindigi_andaki_gecmisi_kullanir()
    {
        // Hasta randevuyu 20 gün önce aldı; arada gelmediği bir randevu var. Bu bilgi tahmin anında yoktu → sızıntı olmamalı.
        var r = new RandevuKaydi(1, 1, T, T.AddDays(-20), RandevuKanali.Mhrs, false, RandevuDurumu.Geldi, "DAH", new DateOnly(1990, 1, 1), 5);
        var g = new GecmisIndeksi([(1, T.AddDays(-30), false), (1, T.AddDays(-7), true)]);
        Assert.Equal(new HastaGecmisi(1, 0, false), ModelEgitimi.Girdi(r, g).Gecmis);
        Assert.Equal(new HastaGecmisi(2, 1, true), ModelEgitimi.Girdi(r, g, T).Gecmis); // canlı skorlama: şu ana kadarki
    }

    [Fact]
    public void Mudahale_edilen_ve_gise_randevulari_etiket_olarak_kullanilmaz()
    {
        RandevuKaydi K(RandevuKanali k, RandevuDurumu d, bool m = false) => new(1, 1, T, T.AddDays(-3), k, false, d, "DAH", new DateOnly(1990, 1, 1), 5, m);
        Assert.True(ModelEgitimi.EgitimeUygun(K(RandevuKanali.Mhrs, RandevuDurumu.Gelmedi)));
        Assert.False(ModelEgitimi.EgitimeUygun(K(RandevuKanali.Mhrs, RandevuDurumu.Geldi, m: true)));
        Assert.False(ModelEgitimi.EgitimeUygun(K(RandevuKanali.Gise, RandevuDurumu.Geldi)));
        Assert.False(ModelEgitimi.EgitimeUygun(K(RandevuKanali.Ek, RandevuDurumu.Geldi)));
        Assert.False(ModelEgitimi.EgitimeUygun(K(RandevuKanali.Mhrs, RandevuDurumu.IptalHasta)));
    }

    [Fact]
    public void Yas_dogum_gunune_gore()
    {
        Assert.Equal(35, Ozellikler.Yas(new DateOnly(1991, 6, 1), new DateOnly(2026, 6, 1)));
        Assert.Equal(34, Ozellikler.Yas(new DateOnly(1991, 6, 2), new DateOnly(2026, 6, 1)));
    }

    [Fact]
    public void Ozellik_vektoru()
    {
        var pazartesiOgleden = new DateTime(2026, 6, 1, 14, 0, 0); // 1 Haziran 2026 Pazartesi
        var g = new RandevuGirdisi(pazartesiOgleden, pazartesiOgleden.AddDays(-7), new DateOnly(2000, 1, 1), 9, true, RandevuKanali.Kontrol, "PSK", new HastaGecmisi(4, 2, true));
        var x = Ozellikler.Cikar(g);
        var a = Ozellikler.Adlar;
        Assert.Equal(a.Length, x.Length);
        double V(string ad) => x[Array.IndexOf(a, ad)];
        Assert.Equal(1, V("pazartesi")); Assert.Equal(0, V("cuma"));
        Assert.Equal(1, V("ogleden_sonra")); Assert.Equal(0, V("ilk_slot"));
        Assert.Equal(1, V("yas_genc")); Assert.Equal(1, V("son_gelmedi"));
        Assert.Equal(Math.Log(8), V("bekleme"), 10);
        Assert.Equal(1, V("kanal_kontrol")); Assert.Equal(1, V("pol_PSK"));
        // Referans poliklinik (Dahiliye): tüm poliklinik göstergeleri 0
        var dah = Ozellikler.Cikar(g with { PoliklinikKod = "DAH" });
        Assert.All(a.Select((ad, i) => (ad, i)).Where(t => t.ad.StartsWith("pol_")), t => Assert.Equal(0, dah[t.i]));
        Assert.DoesNotContain(a, ad => ad.Contains("cinsiyet"));
    }

    [Fact]
    public void Aciklama_cumleleri()
    {
        var g = new RandevuGirdisi(T, T.AddDays(-34), new DateOnly(1990, 1, 1), 28, false, RandevuKanali.Mhrs, "DAH", new HastaGecmisi(5, 2, true));
        Assert.Equal("Randevu 34 gün önce alınmış", Ozellikler.Aciklama("bekleme", g));
        Assert.Equal("Geçmişte 5 randevunun 2 tanesine gelmemiş", Ozellikler.Aciklama("gecmis_oran", g));
        Assert.Equal("Geçmiş 3 randevusunun hepsine gelmiş", Ozellikler.Aciklama("gecmis_oran", g with { Gecmis = new(3, 0, false) }));
        Assert.Equal("Hastaneye 28 km", Ozellikler.Aciklama("mesafe", g));
    }
}

public class PolitikaVeTakvimTestleri
{
    [Theory]
    [InlineData(0.05, RiskBandi.Dusuk, Aksiyon.Yok)]
    [InlineData(0.15, RiskBandi.Orta, Aksiyon.SmsOnay)]
    [InlineData(0.30, RiskBandi.Yuksek, Aksiyon.Arama)]
    [InlineData(0.75, RiskBandi.CokYuksek, Aksiyon.AramaVeEk)]
    public void Bant_ve_aksiyon(double p, RiskBandi bant, Aksiyon aksiyon)
    {
        Assert.Equal(bant, RiskPolitikasi.Bant(p));
        Assert.Equal(aksiyon, RiskPolitikasi.Oneri(p));
    }

    [Fact]
    public void Aciklama_en_buyuk_artirani_one_koyar()
    {
        var X = new List<double[]>(); var y = new List<int>();
        var r = new Random(3);
        var t0 = new DateTime(2026, 3, 4, 10, 0, 0); // Çarşamba
        for (var i = 0; i < 4000; i++)
        {
            var gecmis = new HastaGecmisi(10, r.Next(11), false);
            var g = new RandevuGirdisi(t0, t0.AddDays(-r.Next(1, 30)), new DateOnly(1970, 1, 1), 5, false, RandevuKanali.Mhrs, "DAH", gecmis);
            X.Add(Ozellikler.Cikar(g));
            y.Add(r.NextDouble() < gecmis.Gelmedi / 10.0 ? 1 : 0);
        }
        var m = LojistikModel.Egit(Ozellikler.Adlar, X, y);
        var riskli = new RandevuGirdisi(t0, t0.AddDays(-3), new DateOnly(1970, 1, 1), 5, false, RandevuKanali.Mhrs, "DAH", new HastaGecmisi(10, 9, true));
        var t = RiskPolitikasi.Acikla(m, riskli);
        Assert.Equal("gecmis_oran", t.Artiran[0].Ozellik);
        Assert.True(t.Risk > 0.6);
        Assert.DoesNotContain(t.Artiran.Concat(t.Azaltan), n => n.Ozellik == "pazartesi"); // olmayan özellik "neden" değildir
    }

    [Fact]
    public void Slotlar_ogle_arasini_atlar()
    {
        var gun = new DateOnly(2026, 6, 1);
        var s20 = Takvim.Slotlar(gun, 20).ToList();
        Assert.Equal(24, s20.Count);
        Assert.Equal(32, Takvim.Slotlar(gun, 15).Count());
        Assert.DoesNotContain(s20, z => z.Hour == 12);
        Assert.Equal(new DateTime(2026, 6, 1, 8, 0, 0), s20[0]);
        Assert.Equal(new DateTime(2026, 6, 1, 16, 40, 0), s20[^1]);
        Assert.True(Takvim.SlotMu(new DateTime(2026, 6, 1, 13, 20, 0), 20));
        Assert.False(Takvim.SlotMu(new DateTime(2026, 6, 1, 13, 10, 0), 20));
    }

    [Fact]
    public void Is_gunleri_hafta_sonunu_atlar()
    {
        var g = Takvim.IsGunleri(new DateOnly(2026, 6, 5), 3).ToList(); // Cuma
        Assert.Equal([new DateOnly(2026, 6, 5), new DateOnly(2026, 6, 8), new DateOnly(2026, 6, 9)], g);
    }

    [Fact]
    public void Telefon_maskelenir() =>
        Assert.Equal("0532 *** ** 67", MiniRandevu.Api.Uclar.RandevuUclari.TelefonMaskele("05321234567"));
}
