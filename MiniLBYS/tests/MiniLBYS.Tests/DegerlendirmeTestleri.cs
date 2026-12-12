using MiniLBYS.Api.Alan;
using MiniLBYS.Api.Veri;
using K = MiniLBYS.Api.Alan.SonucDegerlendirici.Kural;

namespace MiniLBYS.Tests;

public class DegerlendirmeTestleri
{
    private static readonly DateTime Simdi = new(2026, 12, 6, 10, 0, 0);

    private static Test Potasyum(bool otomatik = true) => new()
    {
        LoincKodu = "2823-3", KisaAd = "K", Birim = "mmol/L", RefAlt = 3.5m, RefUst = 5.1m, PanikAlt = 2.8m, PanikUst = 6.2m,
        DeltaEsikYuzde = 20, OtomatikOnay = otomatik,
    };

    private static Degerlendirme D(decimal? v, OncekiSonuc? onceki = null, string bayrak = "N", string? not = null, Test? t = null) =>
        SonucDegerlendirici.Degerlendir(t ?? Potasyum(), v, bayrak, not, onceki, Simdi);

    [Fact]
    public void Normal_sonuc_otomatik_onaylanir()
    {
        var d = D(4.2m);
        Assert.Equal("N", d.Bayrak);
        Assert.True(d.OtomatikOnay);
        Assert.Empty(d.Engeller);
    }

    [Theory]
    [InlineData(3.2, "L")]
    [InlineData(5.5, "H")]
    public void Referans_disi_bayraklanir_ve_onaya_kalir(decimal v, string bayrak)
    {
        var d = D(v);
        Assert.Equal(bayrak, d.Bayrak);
        Assert.False(d.Panik);
        Assert.Equal([K.ReferansDisi], d.Engeller);
    }

    [Theory]
    [InlineData(2.8, "LL")] // sınır dahil
    [InlineData(2.1, "LL")]
    [InlineData(6.2, "HH")]
    [InlineData(7.9, "HH")]
    public void Panik_deger_yakalanir(decimal v, string bayrak)
    {
        var d = D(v);
        Assert.True(d.Panik);
        Assert.Equal(bayrak, d.Bayrak);
        Assert.Contains(K.PanikDeger, d.Engeller);
        Assert.DoesNotContain(K.ReferansDisi, d.Engeller); // panik zaten referans dışıdır, iki kez sayılmaz
    }

    [Fact]
    public void Lbys_bayragi_cihazin_bayragindan_bagimsizdir()
    {
        // Cihaz kendi aralığına göre "N" dese de LBYS'nin aralığında yüksek.
        Assert.Equal("H", D(5.4m, bayrak: "N").Bayrak);
    }

    [Fact]
    public void Delta_esigi_asilinca_onaya_kalir()
    {
        var d = D(5.0m, new OncekiSonuc(3.6m, Simdi.AddDays(-2)));
        Assert.Equal(38.9m, d.DeltaYuzde);
        Assert.False(d.DeltaAsildi); // 3.6 ve 5.0 ikisi de referans içinde → klinik olarak anlamsız, uyarı yok

        var d2 = D(5.6m, new OncekiSonuc(4.0m, Simdi.AddDays(-2)));
        Assert.True(d2.DeltaAsildi);
        Assert.Contains(K.Delta, d2.Engeller);
    }

    [Fact]
    public void Eski_onceki_sonuc_delta_kontrolune_girmez()
    {
        var d = D(5.6m, new OncekiSonuc(4.0m, Simdi.AddDays(-45)));
        Assert.Null(d.DeltaYuzde);
        Assert.DoesNotContain(K.Delta, d.Engeller);
    }

    [Fact]
    public void Sayisal_olmayan_sonuc_ve_cihaz_notu()
    {
        var d = D(null, not: "Numune hacmi yetersiz", bayrak: "A");
        Assert.Equal("A", d.Bayrak);
        Assert.False(d.OtomatikOnay);
        Assert.Contains(K.SayisalDegil, d.Engeller);
        Assert.Contains(K.CihazUyarisi, d.Engeller);
    }

    [Fact]
    public void Hemoliz_notu_normal_degeri_de_onaya_birakir()
    {
        var d = D(4.9m, not: "HEMOLIZ: H-indeksi yüksek");
        Assert.Equal("N", d.Bayrak);
        Assert.Equal([K.CihazUyarisi], d.Engeller);
    }

    [Fact]
    public void Otomatik_onaya_kapali_test_her_zaman_teknisyene_gider() =>
        Assert.Equal([K.TestKapali], D(4.2m, t: Potasyum(otomatik: false)).Engeller);
}
