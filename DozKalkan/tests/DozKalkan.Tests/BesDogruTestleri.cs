using DozKalkan.Api.Alan;

namespace DozKalkan.Tests;

public class BesDogruTestleri
{
    private static readonly DateTimeOffset Simdi = new(2026, 12, 18, 9, 0, 0, TimeSpan.Zero); // TR 12:00
    private static readonly HastaBilgi Ayse = new(1, "2026120401", "Ayşe Yılmaz", []);
    private static readonly HastaBilgi Fatma = new(3, "2026120403", "Fatma Demir", ["Metamizol"]);
    private static readonly IlacBilgi Parasetamol = new(1, KarekodCozucu.GtinTamamla("8690000100015"), "Parasetamol 500 mg tablet", "Parasetamol", "Tablet", 500, "mg", ["PO"], false);
    private static readonly IlacBilgi Metamizol = new(2, KarekodCozucu.GtinTamamla("8690000100022"), "Metamizol 1 g ampul", "Metamizol", "Ampul", 1000, "mg", ["IV", "IM"], false);
    private static readonly IlacBilgi Insulin = new(3, KarekodCozucu.GtinTamamla("8690000100039"), "İnsülin lispro kalem", "İnsülin lispro", "Kalem", 300, "IU", ["SC"], true);

    private static Karekod Kutu(IlacBilgi i, string lot = "L01", int sktGun = 400) =>
        new(i.Gtin, "SERI1", DateOnly.FromDateTime(Simdi.UtcDateTime).AddDays(sktGun), lot, null);

    private static DenetimGirdisi Girdi(
        HastaBilgi? bileklik = null, HastaBilgi? hasta = null, IlacBilgi? ilac = null, Karekod? kutu = null,
        decimal doz = 1000, string birim = "mg", string yol = "PO", bool iptal = false, int dakikaFark = 0,
        bool geriCagrili = false, bool uygulandi = false)
    {
        var h = hasta ?? Ayse;
        var i = ilac ?? Parasetamol;
        return new DenetimGirdisi(bileklik ?? h, h, new OrderBilgi(10, h.Id, 1, doz, birim, yol, iptal), i, kutu ?? Kutu(i),
            Simdi.AddMinutes(-dakikaFark), Simdi, geriCagrili, uygulandi);
    }

    private static Kontrol Adimi(DenetimSonucu s, Adim a) => s.Kontroller.Single(k => k.Adim == a);

    [Fact]
    public void Her_sey_dogruysa_bes_adim_da_gecer()
    {
        var s = BesDogruDenetcisi.Denetle(Girdi());
        Assert.Equal([Adim.Hasta, Adim.Ilac, Adim.Doz, Adim.Yol, Adim.Zaman], s.Kontroller.Select(k => k.Adim));
        Assert.All(s.Kontroller, k => Assert.Equal(KontrolDurumu.Gecti, k.Durum));
        Assert.False(s.Engelli);
        Assert.False(s.CiftOnayGerekli);
        Assert.Equal(2m, s.Adet);
        Assert.Contains("2 tablet", Adimi(s, Adim.Doz).Mesaj);
    }

    [Fact]
    public void Baska_hastanin_bilekligi_yanlis_hasta_engeli()
    {
        var s = BesDogruDenetcisi.Denetle(Girdi(bileklik: Fatma));
        Assert.Equal("YANLIS_HASTA", s.IlkEngel!.Kod);
        Assert.Equal(Adim.Hasta, s.IlkEngel.Adim);
    }

    [Fact]
    public void Kayitli_alerji_etken_maddeyle_eslesirse_engel()
    {
        var s = BesDogruDenetcisi.Denetle(Girdi(hasta: Fatma, ilac: Metamizol, yol: "IV"));
        Assert.Equal("ALERJI", s.IlkEngel!.Kod);
        Assert.Contains("Metamizol", s.IlkEngel.Mesaj);
    }

    [Fact]
    public void Alerji_buyuk_kucuk_harf_ve_bosluk_duyarsiz()
    {
        var hasta = Fatma with { Alerjiler = [" metamizol "] };
        Assert.Equal("ALERJI", BesDogruDenetcisi.Denetle(Girdi(hasta: hasta, ilac: Metamizol, yol: "IV")).IlkEngel!.Kod);
    }

    [Fact]
    public void Order_disi_ilac_okutulursa_yanlis_ilac()
    {
        var s = BesDogruDenetcisi.Denetle(Girdi(kutu: Kutu(Metamizol)));
        Assert.Equal("YANLIS_ILAC", s.IlkEngel!.Kod);
    }

    [Fact]
    public void Geri_cagrilmis_parti_engel()
    {
        var s = BesDogruDenetcisi.Denetle(Girdi(geriCagrili: true));
        Assert.Equal("GERI_CAGRILI", s.IlkEngel!.Kod);
    }

    [Theory]
    [InlineData(-1, KontrolDurumu.Engel, "SKT_GECTI")]
    [InlineData(0, KontrolDurumu.Gecti, "DOGRU_ILAC")]   // SKT günü hâlâ kullanılabilir
    [InlineData(30, KontrolDurumu.Gecti, "DOGRU_ILAC")]
    public void Son_kullanma_tarihi(int sktGun, KontrolDurumu beklenen, string kod)
    {
        var k = Adimi(BesDogruDenetcisi.Denetle(Girdi(kutu: Kutu(Parasetamol, sktGun: sktGun))), Adim.Ilac);
        Assert.Equal(beklenen, k.Durum);
        Assert.Equal(kod, k.Kod);
    }

    [Fact]
    public void SKT_yoksa_uyari()
    {
        var kutu = Kutu(Parasetamol) with { Skt = null };
        Assert.Equal("SKT_YOK", Adimi(BesDogruDenetcisi.Denetle(Girdi(kutu: kutu)), Adim.Ilac).Kod);
    }

    [Fact]
    public void Tablet_bolunuyorsa_uyari()
    {
        var k = Adimi(BesDogruDenetcisi.Denetle(Girdi(doz: 250)), Adim.Doz);
        Assert.Equal(KontrolDurumu.Uyari, k.Durum);
        Assert.Equal("BOLUNMUS_DOZ", k.Kod);
        Assert.Contains("0,5", k.Mesaj.Replace('.', ','));
    }

    [Fact]
    public void Kalemde_kesirli_miktar_olagan_ama_yuksek_risk_cift_onay_ister()
    {
        var s = BesDogruDenetcisi.Denetle(Girdi(ilac: Insulin, doz: 6, birim: "IU", yol: "SC"));
        Assert.False(s.Engelli);
        Assert.True(s.CiftOnayGerekli);
        Assert.Equal("YUKSEK_RISK", Adimi(s, Adim.Doz).Kod);
    }

    [Fact]
    public void Birim_uyusmazsa_elle_dogrulama_uyarisi()
    {
        var k = Adimi(BesDogruDenetcisi.Denetle(Girdi(doz: 1, birim: "g")), Adim.Doz);
        Assert.Equal("BIRIM_UYUSMAZ", k.Kod);
        Assert.Equal(KontrolDurumu.Uyari, k.Durum);
    }

    [Fact]
    public void Ilacin_uygun_olmadigi_yol_engel()
    {
        var s = BesDogruDenetcisi.Denetle(Girdi(yol: "IV"));
        Assert.Equal("YANLIS_YOL", s.IlkEngel!.Kod);
    }

    [Theory]
    [InlineData(0, KontrolDurumu.Gecti, "ZAMANINDA")]
    [InlineData(30, KontrolDurumu.Gecti, "ZAMANINDA")]
    [InlineData(-30, KontrolDurumu.Gecti, "ZAMANINDA")]
    [InlineData(-31, KontrolDurumu.Uyari, "ERKEN")]
    [InlineData(-60, KontrolDurumu.Uyari, "ERKEN")]
    [InlineData(-61, KontrolDurumu.Engel, "COK_ERKEN")]
    [InlineData(31, KontrolDurumu.Uyari, "GEC")]
    [InlineData(120, KontrolDurumu.Uyari, "GEC")]
    [InlineData(121, KontrolDurumu.Uyari, "KACIRILDI")]
    public void Zaman_penceresi(int dakikaGec, KontrolDurumu beklenen, string kod)
    {
        var s = BesDogruDenetcisi.Denetle(Girdi(dakikaFark: dakikaGec));
        var k = Adimi(s, Adim.Zaman);
        Assert.Equal(beklenen, k.Durum);
        Assert.Equal(kod, k.Kod);
        Assert.Equal(beklenen == KontrolDurumu.Uyari, s.GerekceGerekli);
    }

    [Fact]
    public void Planlanan_saat_turkiye_saatiyle_yazilir()
    {
        // 09:00 UTC = 12:00 TR
        Assert.Contains("12:00", Adimi(BesDogruDenetcisi.Denetle(Girdi()), Adim.Zaman).Mesaj);
    }

    [Fact]
    public void Iptal_order_engel()
    {
        Assert.Equal("ORDER_IPTAL", BesDogruDenetcisi.Denetle(Girdi(iptal: true)).IlkEngel!.Kod);
    }

    [Fact]
    public void Ayni_doz_ikinci_kez_okutulursa_engel()
    {
        Assert.Equal("ZATEN_UYGULANDI", BesDogruDenetcisi.Denetle(Girdi(uygulandi: true)).IlkEngel!.Kod);
    }

    [Fact]
    public void Birden_fazla_engelde_ilk_adimdaki_gosterilir()
    {
        // Yanlış hasta + yanlış ilaç + yanlış yol: hemşireye önce "yanlış hasta" söylenir.
        var s = BesDogruDenetcisi.Denetle(Girdi(bileklik: Fatma, kutu: Kutu(Metamizol), yol: "IV"));
        Assert.Equal("YANLIS_HASTA", s.IlkEngel!.Kod);
        Assert.Equal(3, s.Kontroller.Count(k => k.Durum == KontrolDurumu.Engel));
    }
}
