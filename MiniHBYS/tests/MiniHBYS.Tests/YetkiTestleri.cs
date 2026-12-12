using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using MiniHBYS.Api.Guvenlik;
using MiniHBYS.Api.Veri;

namespace MiniHBYS.Tests;

/// <summary>
/// API'yi veritabanına dokunmadan ayağa kaldırır. Yetki kontrolü uç koduna girmeden çalıştığı için
/// 401/403 senaryoları veritabanı olmadan test edilebilir.
/// </summary>
public sealed class ApiFabrikasi : WebApplicationFactory<TokenServisi>
{
    public const string TestAnahtari = "test-icin-en-az-otuz-iki-karakterlik-anahtar";

    protected override void ConfigureWebHost(Microsoft.AspNetCore.Hosting.IWebHostBuilder b)
    {
        b.UseSetting("Veritabani:OtomatikKur", "false");
        b.UseSetting("ENabiz:KuyrukAktif", "false");
        b.UseSetting("Jwt:Anahtar", TestAnahtari);
        b.UseSetting("ConnectionStrings:Hbys", "Server=127.0.0.1,1;Database=yok;Connect Timeout=1;TrustServerCertificate=True");
    }

    public string Token(string rol, int? hekimId = null) =>
        Services.GetRequiredService<TokenServisi>().Uret(new Kullanici
        {
            Id = 1, KullaniciAdi = "test." + rol.ToLowerInvariant(), AdSoyad = "Test", Rol = rol, HekimId = hekimId,
        }).Token;

    public HttpClient Istemci(string? rol = null, int? hekimId = null)
    {
        var c = CreateClient();
        if (rol is not null) c.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", Token(rol, hekimId));
        return c;
    }
}

public class YetkiTestleri(ApiFabrikasi api) : IClassFixture<ApiFabrikasi>
{
    private static HttpRequestMessage Istek(string metot, string yol) =>
        new(new HttpMethod(metot), yol) { Content = metot is "POST" or "PUT" ? JsonContent.Create(new { }) : null };

    [Theory]
    [InlineData("GET", "/api/hastalar?q=ab")]
    [InlineData("GET", "/api/referans/branslar")]
    [InlineData("GET", "/api/basvurular")]
    [InlineData("POST", "/api/basvurular/1/faturala")]
    [InlineData("GET", "/api/denetim")]
    [InlineData("GET", "/api/auth/ben")]
    public async Task Token_olmadan_401(string metot, string yol)
    {
        var cevap = await api.Istemci().SendAsync(Istek(metot, yol));
        Assert.Equal(HttpStatusCode.Unauthorized, cevap.StatusCode);
    }

    [Fact]
    public async Task Saglik_ucu_girissiz_acik()
    {
        var cevap = await api.Istemci().GetAsync("/api/saglik");
        Assert.Equal(HttpStatusCode.OK, cevap.StatusCode);
    }

    [Theory]
    // Sekreter: klinik kayıt, fatura, yönetim yok
    [InlineData(Roller.Sekreter, "PUT", "/api/basvurular/1/muayene")]
    [InlineData(Roller.Sekreter, "POST", "/api/basvurular/1/faturala")]
    [InlineData(Roller.Sekreter, "GET", "/api/basvurular/1/fatura-denetimi")]
    [InlineData(Roller.Sekreter, "GET", "/api/denetim")]
    [InlineData(Roller.Sekreter, "GET", "/api/raporlar/kesinti-riski")]
    // Hekim: hasta kaydı, faturalama, yönetim yok
    [InlineData(Roller.Hekim, "POST", "/api/hastalar")]
    [InlineData(Roller.Hekim, "POST", "/api/basvurular")]
    [InlineData(Roller.Hekim, "POST", "/api/basvurular/1/faturala")]
    [InlineData(Roller.Hekim, "GET", "/api/enabiz/ozet")]
    [InlineData(Roller.Hekim, "GET", "/api/raporlar/gunluk-ozet")]
    // Faturacı: hasta bilgisi ve klinik kayıt yok
    [InlineData(Roller.Faturaci, "GET", "/api/hastalar?q=ab")]
    [InlineData(Roller.Faturaci, "POST", "/api/basvurular/1/tanilar")]
    [InlineData(Roller.Faturaci, "POST", "/api/istemler/1/sonuclar")]
    [InlineData(Roller.Faturaci, "GET", "/api/denetim/dogrula")]
    // Yönetici: klinik kayıt değiştiremez (yalnız hekim)
    [InlineData(Roller.Yonetici, "PUT", "/api/basvurular/1/muayene")]
    [InlineData(Roller.Yonetici, "POST", "/api/basvurular/1/muayene-tamamla")]
    [InlineData(Roller.Yonetici, "DELETE", "/api/basvurular/1/istemler/1")]
    public async Task Yetkisiz_rol_403_alir(string rol, string metot, string yol)
    {
        var cevap = await api.Istemci(rol, rol == Roller.Hekim ? 1 : null).SendAsync(Istek(metot, yol));
        Assert.Equal(HttpStatusCode.Forbidden, cevap.StatusCode);
    }

    [Fact]
    public async Task Ben_ucu_token_bilgilerini_doner()
    {
        var cevap = await api.Istemci(Roller.Hekim, 7).GetFromJsonAsync<Dictionary<string, object>>("/api/auth/ben");
        Assert.Equal("test.hekim", cevap!["kullaniciAdi"].ToString());
        Assert.Equal("Hekim", cevap["rol"].ToString());
        Assert.Equal("7", cevap["hekimId"].ToString());
    }

    [Fact]
    public async Task Baska_anahtarla_imzalanmis_token_reddedilir()
    {
        var sahte = new TokenServisi(Options.Create(new JwtAyarlari { Anahtar = "baska-bir-anahtar-ile-imzalanmis-sahte-token-123" }), TimeProvider.System)
            .Uret(new Kullanici { Id = 1, KullaniciAdi = "saldirgan", Rol = Roller.Yonetici }).Token;
        var c = api.CreateClient();
        c.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", sahte);
        Assert.Equal(HttpStatusCode.Unauthorized, (await c.GetAsync("/api/denetim")).StatusCode);
    }

    [Fact]
    public async Task Suresi_dolmus_token_reddedilir()
    {
        var gecmis = new FakeTimeProvider(DateTimeOffset.UtcNow.AddHours(-10));
        var eski = new TokenServisi(Options.Create(new JwtAyarlari { Anahtar = ApiFabrikasi.TestAnahtari, SureSaat = 8 }), gecmis)
            .Uret(new Kullanici { Id = 1, KullaniciAdi = "eski", Rol = Roller.Yonetici }).Token;
        var c = api.CreateClient();
        c.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", eski);
        Assert.Equal(HttpStatusCode.Unauthorized, (await c.GetAsync("/api/auth/ben")).StatusCode);
    }

    [Fact]
    public async Task Bos_kullanici_adiyla_giris_400()
    {
        var cevap = await api.Istemci().PostAsJsonAsync("/api/auth/giris", new { kullaniciAdi = "", sifre = "" });
        Assert.Equal(HttpStatusCode.BadRequest, cevap.StatusCode);
    }

    /// <summary>
    /// Güvenlik ağı: yeni bir uç eklenip yetki unutulursa bu test kırılır.
    /// Yalnızca giriş ve sağlık uçları anonim olabilir.
    /// </summary>
    [Fact]
    public void Anonim_uc_yalnizca_giris_ve_saglik()
    {
        var anonim = api.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Where(e => e.Metadata.GetMetadata<IAllowAnonymous>() is not null)
            .Select(e => e.RoutePattern.RawText!.TrimEnd('/'))
            .Order().ToList();
        Assert.Equal(["/api/auth/giris", "/api/saglik"], anonim);
    }

    [Fact]
    public void Klinik_yazma_uclari_hekim_politikasi_ister()
    {
        var klinik = api.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Where(e => e.Metadata.GetOrderedMetadata<IAuthorizeData>().Any(a => a.Policy == Politikalar.Klinik))
            .Select(e => e.RoutePattern.RawText!)
            .ToList();
        Assert.Equal(8, klinik.Count);
        Assert.Contains(klinik, x => x.EndsWith("/muayene"));
        Assert.Contains(klinik, x => x.EndsWith("/sonuclar"));
    }
}

public class GirisKilitTestleri
{
    [Fact]
    public void Sifre_duz_metin_saklanmaz_ve_her_seferinde_farkli_tuzlanir()
    {
        var k = new Kullanici { KullaniciAdi = "x" };
        var h1 = GirisServisi.SifreHashle(k, "Demo.2026!");
        var h2 = GirisServisi.SifreHashle(k, "Demo.2026!");
        Assert.DoesNotContain("Demo.2026!", h1);
        Assert.NotEqual(h1, h2);
    }
}
