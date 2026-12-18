using DozKalkan.Api.Alan;

namespace DozKalkan.Tests;

public class OnayQrTestleri
{
    private static readonly byte[] Anahtar = Enumerable.Range(1, 32).Select(i => (byte)i).ToArray();
    private static readonly DateTimeOffset An = new(2026, 12, 18, 9, 0, 0, TimeSpan.Zero); // dilim başı

    [Fact]
    public void Uretilen_qr_ayni_dilimde_gecerli()
    {
        var qr = OnayQr.Coz(OnayQr.Uret(Anahtar, 7, An))!;
        Assert.Equal(7, qr.KullaniciId);
        Assert.Equal(OnayQrDurumu.Gecerli, OnayQr.Dogrula(qr, Anahtar, An, An));
    }

    [Fact]
    public void Bicim_DKO1_id_dilim_16_hex()
    {
        var metin = OnayQr.Uret(Anahtar, 7, An);
        Assert.Matches(@"^DKO1\.7\.\d+\.[0-9a-f]{16}$", metin);
    }

    [Fact]
    public void Bilinen_vektor_mobil_uygulamayla_ayni_imzayi_uretir()
    {
        // Mobil taraf (mobile/src/alan/onayQr.ts) aynı vektörle test edilir; ikisi uyuşmazsa çift onay çalışmaz.
        Assert.Equal(BilinenImza, OnayQr.Imza(Anahtar, 2, 59_000_000));
    }

    /// <summary>HMAC-SHA256(anahtar = 0x01..0x20, "DKO1.2.59000000") ilk 16 hex; Node crypto ile bağımsız hesaplandı.</summary>
    public const string BilinenImza = "c04aebf038c35152";

    [Fact]
    public void Baska_anahtarla_imza_hatali()
    {
        var qr = OnayQr.Coz(OnayQr.Uret(Anahtar, 7, An))!;
        var baska = new byte[32];
        Assert.Equal(OnayQrDurumu.ImzaHatali, OnayQr.Dogrula(qr, baska, An, An));
    }

    [Fact]
    public void Kimligi_degistirilen_qr_imza_hatali()
    {
        var p = OnayQr.Uret(Anahtar, 7, An).Split('.');
        var sahte = OnayQr.Coz($"{p[0]}.8.{p[2]}.{p[3]}")!;
        Assert.Equal(OnayQrDurumu.ImzaHatali, OnayQr.Dogrula(sahte, Anahtar, An, An));
    }

    [Theory]
    [InlineData(29, OnayQrDurumu.Gecerli)]   // bir sonraki dilim: tolerans
    [InlineData(59, OnayQrDurumu.Gecerli)]
    [InlineData(61, OnayQrDurumu.SuresiGecmis)]
    [InlineData(300, OnayQrDurumu.SuresiGecmis)] // ekran görüntüsü beş dakika sonra
    public void Okuma_ani_dilimden_uzaksa_suresi_gecmis(int saniyeSonra, OnayQrDurumu beklenen)
    {
        var qr = OnayQr.Coz(OnayQr.Uret(Anahtar, 7, An))!;
        var okuma = An.AddSeconds(saniyeSonra);
        Assert.Equal(beklenen, OnayQr.Dogrula(qr, Anahtar, okuma, okuma));
    }

    [Fact]
    public void Sunucu_saatine_gore_gelecekten_gelen_qr_reddedilir()
    {
        // Telefonun saati ileri alınıp QR üretilmiş, okuma anı da aynı ileri saatle beyan edilmiş.
        var ileri = An.AddMinutes(10);
        var qr = OnayQr.Coz(OnayQr.Uret(Anahtar, 7, ileri))!;
        Assert.Equal(OnayQrDurumu.Gelecekten, OnayQr.Dogrula(qr, Anahtar, ileri, An));
    }

    [Theory]
    [InlineData("")]
    [InlineData("DKO1.7.123")]
    [InlineData("XXX1.7.123.0123456789abcdef")]
    [InlineData("DKO1.a.123.0123456789abcdef")]
    [InlineData("DKO1.7.123.0123456789abcdeg")]
    [InlineData("DKO1.7.123.0123456789abcde")]
    [InlineData("DKO1.-7.123.0123456789abcdef")]
    public void Bicimsiz_metin_cozulmez(string metin) => Assert.Null(OnayQr.Coz(metin));
}
