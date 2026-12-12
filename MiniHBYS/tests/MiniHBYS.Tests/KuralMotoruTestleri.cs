using MiniHBYS.Core.Faturalama;

namespace MiniHBYS.Tests;

public class KuralMotoruTestleri
{
    private static readonly DateTime Bugun = new(2026, 12, 6, 10, 0, 0);

    internal static readonly SutIslemTanimi Muayene = new("520030", "Poliklinik muayenesi", IslemKategorisi.Muayene, 150);
    internal static readonly SutIslemTanimi Hemogram = new("901620", "Hemogram", IslemKategorisi.Laboratuvar, 45);
    internal static readonly SutIslemTanimi HbA1c = new("900890", "HbA1c", IslemKategorisi.Laboratuvar, 80,
        EndikasyonZorunlu: true, UyumluTaniOnekleri: ["E11", "R73"]);
    internal static readonly SutIslemTanimi Psa = new("904570", "PSA", IslemKategorisi.Laboratuvar, 70,
        EndikasyonZorunlu: true, CinsiyetKisiti: Cinsiyet.Erkek);
    internal static readonly SutIslemTanimi BeyinMr = new("805110", "Beyin MR", IslemKategorisi.Goruntuleme, 900, MinBasamak: 3);

    private static FaturaKuralMotoru Motor => FaturaKuralMotoru.Varsayilan();

    /// <summary>Hiçbir kurala takılmaması gereken temiz bir başvuru.</summary>
    internal static FaturaBaglami TemizBaglam() => new(
        BasvuruId: 1,
        Guvence: SosyalGuvence.SGK,
        HastaCinsiyeti: Cinsiyet.Erkek,
        ProvizyonTakipNo: "ABC1234",
        TesisBasamagi: 2,
        Muayene: new MuayeneOzeti("Halsizlik", "Genel durum iyi"),
        TaniKodlari: ["E11.9"],
        Kalemler:
        [
            new FaturaKalemi(1, Muayene, 1, null, Bugun, false),
            new FaturaKalemi(2, Hemogram, 1, null, Bugun, true),
            new FaturaKalemi(3, HbA1c, 1, "Tip 2 DM glisemik kontrol takibi", Bugun, true),
        ]);

    private static IReadOnlyList<string> Kodlar(FaturaBaglami b) =>
        Motor.Denetle(b).Bulgular.Select(x => x.KuralKodu).ToList();

    [Fact]
    public void Temiz_basvuru_faturalanabilir_ve_risk_sifir()
    {
        var sonuc = Motor.Denetle(TemizBaglam());
        Assert.Empty(sonuc.Bulgular);
        Assert.True(sonuc.FaturalanabilirMi);
        Assert.Equal(0, sonuc.RiskSkoru);
        Assert.Equal(275m, sonuc.ToplamTutar);
        Assert.Equal(0m, sonuc.RiskliTutar);
    }

    [Fact]
    public void R01_bulgu_bos_ise_muayene_tutari_riskte()
    {
        var b = TemizBaglam() with { Muayene = new MuayeneOzeti("Halsizlik", " ") };
        var sonuc = Motor.Denetle(b);
        var bulgu = Assert.Single(sonuc.Bulgular);
        Assert.Equal("R01", bulgu.KuralKodu);
        Assert.Equal(KuralSeviyesi.Engelleyici, bulgu.Seviye);
        Assert.Equal(150m, sonuc.RiskliTutar);
        Assert.False(sonuc.FaturalanabilirMi);
    }

    [Fact]
    public void R02_tani_yoksa_tum_tutar_riskte()
    {
        var b = TemizBaglam() with { TaniKodlari = [] };
        var sonuc = Motor.Denetle(b);
        Assert.Contains(sonuc.Bulgular, x => x.KuralKodu == "R02");
        // Tanı yokken HbA1c tanı uyumu da bozulur (R04); ama aynı satır iki kez sayılmaz.
        Assert.Equal(sonuc.ToplamTutar, sonuc.RiskliTutar);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("kontrol")] // 10 karakterden kısa
    public void R03_endikasyon_eksik_veya_kisa(string? endikasyon)
    {
        var temiz = TemizBaglam();
        var kalemler = temiz.Kalemler.Select(k => k.IstemId == 3 ? k with { Endikasyon = endikasyon } : k).ToList();
        var sonuc = Motor.Denetle(temiz with { Kalemler = kalemler });
        var bulgu = Assert.Single(sonuc.Bulgular);
        Assert.Equal("R03", bulgu.KuralKodu);
        Assert.Equal(3, bulgu.IstemId);
        Assert.Equal(80m, sonuc.RiskliTutar);
    }

    [Fact]
    public void R04_tani_islem_uyumsuzlugu_uyari_verir_engellemez()
    {
        var b = TemizBaglam() with { TaniKodlari = ["J06.9"] };
        var sonuc = Motor.Denetle(b);
        var bulgu = Assert.Single(sonuc.Bulgular);
        Assert.Equal("R04", bulgu.KuralKodu);
        Assert.Equal(KuralSeviyesi.Uyari, bulgu.Seviye);
        Assert.True(sonuc.FaturalanabilirMi);
        Assert.Equal(10, sonuc.RiskSkoru);
    }

    [Fact]
    public void R05_ayni_gun_mukerrer_islem_sadece_fazlasi_riskte()
    {
        var temiz = TemizBaglam();
        var b = temiz with { Kalemler = [.. temiz.Kalemler, new FaturaKalemi(4, Hemogram, 1, null, Bugun.AddHours(1), true)] };
        var sonuc = Motor.Denetle(b);
        var bulgu = Assert.Single(sonuc.Bulgular);
        Assert.Equal("R05", bulgu.KuralKodu);
        Assert.Equal(45m, sonuc.RiskliTutar);
    }

    [Fact]
    public void R05_farkli_gunlerde_ayni_islem_mukerrer_sayilmaz()
    {
        var temiz = TemizBaglam();
        var b = temiz with { Kalemler = [.. temiz.Kalemler, new FaturaKalemi(4, Hemogram, 1, null, Bugun.AddDays(1), true)] };
        Assert.DoesNotContain("R05", Kodlar(b));
    }

    [Fact]
    public void R06_sgk_hastasinda_provizyon_yoksa_engellenir_ucretlide_engellenmez()
    {
        Assert.Contains("R06", Kodlar(TemizBaglam() with { ProvizyonTakipNo = null }));
        Assert.DoesNotContain("R06", Kodlar(TemizBaglam() with { ProvizyonTakipNo = null, Guvence = SosyalGuvence.Ucretli }));
    }

    [Fact]
    public void R07_kadin_hastaya_psa_faturalanamaz()
    {
        var temiz = TemizBaglam();
        var b = temiz with
        {
            HastaCinsiyeti = Cinsiyet.Kadin,
            Kalemler = [.. temiz.Kalemler, new FaturaKalemi(5, Psa, 1, "Prostat tarama amaçlı istendi", Bugun, true)],
        };
        Assert.Contains("R07", Kodlar(b));
        Assert.DoesNotContain("R07", Kodlar(b with { HastaCinsiyeti = Cinsiyet.Erkek }));
    }

    [Fact]
    public void R08_ikinci_basamakta_ucuncu_basamak_islemi_engellenir()
    {
        var temiz = TemizBaglam();
        var b = temiz with { Kalemler = [.. temiz.Kalemler, new FaturaKalemi(6, BeyinMr, 1, null, Bugun, true)] };
        Assert.Contains("R08", Kodlar(b));
        Assert.DoesNotContain("R08", Kodlar(b with { TesisBasamagi = 3 }));
    }

    [Fact]
    public void R09_sonucu_olmayan_tetkik_uyari()
    {
        var temiz = TemizBaglam();
        var kalemler = temiz.Kalemler.Select(k => k.IstemId == 2 ? k with { SonucVar = false } : k).ToList();
        var bulgu = Assert.Single(Motor.Denetle(temiz with { Kalemler = kalemler }).Bulgular);
        Assert.Equal("R09", bulgu.KuralKodu);
        Assert.Equal(KuralSeviyesi.Uyari, bulgu.Seviye);
    }

    [Fact]
    public void Risk_skoru_100_ile_sinirli()
    {
        var b = TemizBaglam() with { Muayene = null, TaniKodlari = [], ProvizyonTakipNo = null };
        var sonuc = Motor.Denetle(b);
        Assert.True(sonuc.Bulgular.Count >= 4);
        Assert.Equal(100, sonuc.RiskSkoru);
    }

    [Fact]
    public void Yeni_kural_motora_eklenebilir()
    {
        var motor = new FaturaKuralMotoru([new HerZamanUyar()]);
        Assert.Equal("X01", Assert.Single(motor.Denetle(TemizBaglam()).Bulgular).KuralKodu);
    }

    private sealed class HerZamanUyar : IFaturaKurali
    {
        public string Kod => "X01";
        public string Ad => "Test kuralı";
        public IEnumerable<KuralBulgusu> Degerlendir(FaturaBaglami b)
        {
            yield return new KuralBulgusu(Kod, Ad, KuralSeviyesi.Uyari, "test", "test", new Dictionary<int, decimal>());
        }
    }
}

public class KuralMotoruKenarDurumTestleri
{
    [Fact]
    public void Kaydedilmemis_satirlar_ayni_id_ile_gelse_de_motor_cokmez()
    {
        var temiz = KuralMotoruTestleri.TemizBaglam();
        var b = temiz with { TaniKodlari = [], Kalemler = temiz.Kalemler.Select(k => k with { IstemId = 0 }).ToList() };
        var sonuc = MiniHBYS.Core.Faturalama.FaturaKuralMotoru.Varsayilan().Denetle(b);
        Assert.Contains(sonuc.Bulgular, x => x.KuralKodu == "R02");
        Assert.Equal(sonuc.ToplamTutar, sonuc.RiskliTutar);
    }
}
