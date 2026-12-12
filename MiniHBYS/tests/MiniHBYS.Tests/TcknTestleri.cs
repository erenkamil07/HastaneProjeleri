using MiniHBYS.Core;

namespace MiniHBYS.Tests;

public class TcknTestleri
{
    [Theory]
    [InlineData("99999999990")] // MEDULA test belgelerindeki test numarası
    [InlineData("10000000146")]
    public void Gecerli_numaralar_kabul_edilir(string tckn) => Assert.True(Tckn.GecerliMi(tckn));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("1234567890")]    // 10 hane
    [InlineData("01234567890")]   // 0 ile başlıyor
    [InlineData("99999999991")]   // 11. hane yanlış
    [InlineData("99999999980")]   // 10. hane yanlış
    [InlineData("9999999999a")]   // rakam değil
    public void Gecersiz_numaralar_reddedilir(string? tckn) => Assert.False(Tckn.GecerliMi(tckn));

    [Fact]
    public void Uretilen_numaralar_her_zaman_gecerlidir()
    {
        var r = new Random(1);
        for (var i = 0; i < 1000; i++)
        {
            var ilk9 = r.Next(100_000_000, 999_999_999).ToString();
            Assert.True(Tckn.GecerliMi(Tckn.Uret(ilk9)));
        }
    }
}
