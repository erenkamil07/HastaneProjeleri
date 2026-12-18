using DozKalkan.Api.Alan;

namespace DozKalkan.Tests;

public class KarekodTestleri
{
    private const string Gtin = "08699991000018"; // 0869999100001 + kontrol basamağı 8
    private const char GS = KarekodCozucu.GS;

    [Fact]
    public void Gtin_kontrol_basamagi_GS1_mod10()
    {
        Assert.Equal(8, KarekodCozucu.KontrolBasamagi("0869999100001"));
        Assert.True(KarekodCozucu.GtinGecerliMi(Gtin));
        Assert.False(KarekodCozucu.GtinGecerliMi("08699991000012"));
        // Bilinen GS1 örneği: 0950110153000 → 3
        Assert.Equal(3, KarekodCozucu.KontrolBasamagi("0950110153000"));
    }

    [Fact]
    public void Its_sirasi_ham_metin_GS_ile()
    {
        var k = KarekodCozucu.Coz($"01{Gtin}21ABC123{GS}17270630" + "10LOT-77");
        Assert.Equal(Gtin, k.Gtin);
        Assert.Equal("ABC123", k.SeriNo);
        Assert.Equal(new DateOnly(2027, 6, 30), k.Skt);
        Assert.Equal("LOT-77", k.LotNo);
    }

    [Fact]
    public void Sabit_uzunluklu_alandan_sonra_ayirici_gerekmez()
    {
        // 17 sabit (6) olduğu için hemen ardından 10 gelebilir; değişken 10 metin sonunda biter.
        var k = KarekodCozucu.Coz($"01{Gtin}17280131" + "10AB12");
        Assert.Equal("AB12", k.LotNo);
        Assert.Null(k.SeriNo);
    }

    [Fact]
    public void Parantezli_ve_sembol_tanimlayicili_bicimler()
    {
        var a = KarekodCozucu.Coz($"(01){Gtin}(21)X1(17)270630(10)L9");
        var b = KarekodCozucu.Coz($"]d201{Gtin}21X1{GS}17270630" + "10L9");
        var c = KarekodCozucu.Coz($"01{Gtin}21X1<GS>17270630" + "10L9");
        Assert.Equal(a, b);
        Assert.Equal(a, c);
    }

    [Fact]
    public void Gun_00_ayin_son_gunu_demektir()
    {
        Assert.Equal(new DateOnly(2028, 2, 29), KarekodCozucu.Tarih("280200", "17")); // artık yıl
        Assert.Equal(new DateOnly(2027, 2, 28), KarekodCozucu.Tarih("270200", "17"));
    }

    [Theory]
    [InlineData("0108699991000012", "kontrol basamağı")]
    [InlineData("10LOT", "GTIN (01) alanı yok")]
    [InlineData("0108699991000018992X", "Desteklenmeyen")]
    [InlineData("010869999100001817271332", "ay geçersiz")]
    [InlineData("010869999100001817270231", "gün geçersiz")]
    [InlineData("01086999910000181727", "6 karakter")]
    [InlineData("(01)08699991000018(10)A(10)B", "iki kez")]
    [InlineData("", "boş")]
    public void Hatali_karekod_anlamli_mesaj(string metin, string beklenen)
    {
        var e = Assert.Throws<KarekodHatasi>(() => KarekodCozucu.Coz(metin));
        Assert.Contains(beklenen, e.Message);
    }

    [Fact]
    public void Lot_20_karakteri_asamaz()
    {
        Assert.Throws<KarekodHatasi>(() => KarekodCozucu.Coz($"01{Gtin}10{new string('A', 21)}"));
    }

    [Fact]
    public void Olustur_ve_coz_gidis_donus()
    {
        var skt = new DateOnly(2029, 11, 30);
        var metin = KarekodCozucu.Olustur(Gtin, "SN0001", skt, "P-42");
        var k = KarekodCozucu.Coz(metin);
        Assert.Equal(new Karekod(Gtin, "SN0001", skt, "P-42", null), k);
        Assert.Equal($"(01){Gtin}(21)SN0001(17)291130(10)P-42", k.InsanOkunur());
    }
}
