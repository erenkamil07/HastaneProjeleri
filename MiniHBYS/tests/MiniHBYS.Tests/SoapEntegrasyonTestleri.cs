using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using MiniHBYS.Api.Entegrasyon;
using MiniHBYS.Contracts.Medula;
using MiniHBYS.MockServices;

namespace MiniHBYS.Tests;

/// <summary>Mock servisleri gerçek bir Kestrel portunda çalıştırır; HBYS'nin WCF istemcileri gerçek SOAP çağrısı yapar.</summary>
public sealed class MockSunucu : IAsyncLifetime
{
    private WebApplicationFactory<MockDurumu> _fabrika = null!;
    public string Adres { get; private set; } = "";

    public Task InitializeAsync()
    {
        _fabrika = new WebApplicationFactory<MockDurumu>().WithWebHostBuilder(b =>
        {
            b.UseSetting("Mock:KesintiOrani", "0");
            b.UseSetting("Mock:ZamanAsimiOrani", "0");
            b.UseSetting("Mock:IsKuraliHataOrani", "0");
            b.UseSetting("Mock:MinGecikmeMs", "0");
            b.UseSetting("Mock:MaxGecikmeMs", "0");
        });
        _fabrika.UseKestrel(0);
        _fabrika.StartServer();
        Adres = _fabrika.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();
        return Task.CompletedTask;
    }

    public MockDurumu Durum => _fabrika.Services.GetRequiredService<MockDurumu>();

    public Task DisposeAsync() => _fabrika.DisposeAsync().AsTask();
}

public class SoapEntegrasyonTestleri(MockSunucu sunucu) : IClassFixture<MockSunucu>
{
    private MedulaIstemcisi Medula(string sifre = "test-sifre-123") => new(Options.Create(new MedulaAyarlari
    {
        Adres = $"{sunucu.Adres}/medula/HastaKabulIslemleri", Kullanici = "minihbys-test", Sifre = sifre, ZamanAsimiSn = 5,
    }));

    private ENabizIstemcisi ENabiz() => new(
        Options.Create(new ENabizAyarlari { Adres = $"{sunucu.Adres}/enabiz/SYSServis", ZamanAsimiSn = 5 }),
        Options.Create(new TesisAyarlari { Kodu = "99000001" }));

    private static ProvizyonGirisDVO Giris(string tckn) => new() { hastaTCKimlikNo = tckn, bransKodu = "1100", saglikTesisKodu = "99000001" };

    [Fact]
    public async Task Gecerli_hasta_icin_provizyon_ve_takip_numarasi_alinir()
    {
        using var istemci = Medula();
        var sonuc = await istemci.ProvizyonAlAsync(Giris(MedulaSabitleri.TestTckn));
        Assert.True(sonuc.Basarili, sonuc.Mesaj);
        Assert.Equal("0000", sonuc.Kod);
        Assert.Matches("^[A-Z0-9]{7}$", sonuc.TakipNo!);
    }

    [Fact]
    public async Task Gecersiz_tckn_kalici_is_kurali_hatasi_doner()
    {
        using var istemci = Medula();
        var sonuc = await istemci.ProvizyonAlAsync(Giris("12345678901"));
        Assert.False(sonuc.Basarili);
        Assert.Equal("1001", sonuc.Kod);
        Assert.False(sonuc.GeciciHata);
    }

    [Fact]
    public async Task Mustehak_olmayan_hasta_reddedilir()
    {
        using var istemci = Medula();
        var tckn = Core.Tckn.Uret("912345670"); // 9. hane 0 → mock "müstehaklık yok" der
        var sonuc = await istemci.ProvizyonAlAsync(Giris(tckn));
        Assert.Equal("1201", sonuc.Kod);
    }

    [Fact]
    public async Task Yanlis_sifre_kalici_yetki_hatasi_olarak_doner()
    {
        using var istemci = Medula("yanlis");
        var sonuc = await istemci.ProvizyonAlAsync(Giris(MedulaSabitleri.TestTckn));
        Assert.False(sonuc.Basarili);
        Assert.Equal("YETKI", sonuc.Kod);
        Assert.False(sonuc.GeciciHata);
    }

    [Fact]
    public async Task Servis_503_donerse_kisa_mesajli_gecici_hata_olur()
    {
        var ayar = sunucu.Durum.Ayarlar;
        ayar.KesintiOrani = 1;
        try
        {
            using var istemci = Medula();
            var sonuc = await istemci.ProvizyonAlAsync(Giris(MedulaSabitleri.TestTckn));
            Assert.Equal("ILETISIM", sonuc.Kod);
            Assert.True(sonuc.GeciciHata);
            Assert.Contains("503", sonuc.Mesaj);
        }
        finally { ayar.KesintiOrani = 0; }
    }

    [Fact]
    public async Task Ulasilamayan_servis_gecici_hata_olarak_doner()
    {
        using var istemci = new MedulaIstemcisi(Options.Create(new MedulaAyarlari
        {
            Adres = "http://127.0.0.1:1/medula/HastaKabulIslemleri", Kullanici = "x", Sifre = "y", ZamanAsimiSn = 2,
        }));
        var sonuc = await istemci.ProvizyonAlAsync(Giris(MedulaSabitleri.TestTckn));
        Assert.False(sonuc.Basarili);
        Assert.True(sonuc.GeciciHata);
    }

    [Fact]
    public async Task ENabiz_gecerli_muayene_paketini_kabul_eder()
    {
        using var istemci = ENabiz();
        var xml = $"<SYSPaket kod=\"103\"><Hasta><HastaTCKimlikNo>{MedulaSabitleri.TestTckn}</HastaTCKimlikNo></Hasta><Tanilar><Tani><Icd10Kodu>J06.9</Icd10Kodu></Tani></Tanilar></SYSPaket>";
        var sonuc = await istemci.PaketGonderAsync("103", xml);
        Assert.True(sonuc.Basarili, sonuc.Mesaj);
        Assert.StartsWith("SYS", sonuc.TakipNo);
    }

    [Fact]
    public async Task ENabiz_tanisiz_muayene_paketini_kalici_hatayla_reddeder()
    {
        using var istemci = ENabiz();
        var xml = $"<SYSPaket kod=\"103\"><Hasta><HastaTCKimlikNo>{MedulaSabitleri.TestTckn}</HastaTCKimlikNo></Hasta></SYSPaket>";
        var sonuc = await istemci.PaketGonderAsync("103", xml);
        Assert.False(sonuc.Basarili);
        Assert.Equal("E301", sonuc.Kod);
        Assert.False(sonuc.GeciciHata);
    }

    [Theory]
    [InlineData(1, 5)]
    [InlineData(2, 10)]
    [InlineData(3, 20)]
    [InlineData(6, 160)]
    [InlineData(10, 300)] // 5 dakika tavan
    public void Yeniden_deneme_suresi_her_seferinde_ikiye_katlanir(int deneme, int beklenenSn) =>
        Assert.Equal(TimeSpan.FromSeconds(beklenenSn), ENabizGonderimServisi.BeklemeSuresi(deneme));
}
