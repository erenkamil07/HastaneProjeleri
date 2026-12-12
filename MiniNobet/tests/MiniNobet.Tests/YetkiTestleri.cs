using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using MiniNobet.Api.Guvenlik;
using MiniNobet.Api.Veri;

namespace MiniNobet.Tests;

/// <summary>Veritabanı gerektirmeyen yetki testleri: yetki denetimi veritabanına gitmeden önce yapılır.</summary>
public sealed class NobetFabrikasi : WebApplicationFactory<TokenServisi>
{
    protected override void ConfigureWebHost(Microsoft.AspNetCore.Hosting.IWebHostBuilder b)
    {
        b.UseSetting("Veritabani:OtomatikKur", "false");
        b.UseSetting("Jwt:Anahtar", "test-icin-en-az-otuz-iki-karakterlik-anahtar");
        b.UseSetting("ConnectionStrings:Nobet", "Server=127.0.0.1,1;Database=yok;Connect Timeout=1;TrustServerCertificate=True");
    }

    public HttpClient Istemci(string? rol = null, int? birim = null, int? personel = null)
    {
        var c = CreateClient();
        if (rol is not null)
        {
            var token = Services.GetRequiredService<TokenServisi>()
                .Uret(new Kullanici { Id = 1, KullaniciAdi = "t", AdSoyad = "T", SifreHash = "", Rol = rol, BirimId = birim, PersonelId = personel }).Token;
            c.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }
        return c;
    }
}

public class YetkiTestleri(NobetFabrikasi api) : IClassFixture<NobetFabrikasi>
{
    private static HttpRequestMessage Istek(string metot, string yol, object? govde = null) =>
        new(new HttpMethod(metot), yol) { Content = metot is "POST" or "PUT" ? JsonContent.Create(govde ?? new { }) : null };

    [Theory]
    [InlineData("GET", "/api/cizelge?birimId=1&yil=2027&ay=1")]
    [InlineData("GET", "/api/benim")]
    [InlineData("POST", "/api/cizelgeler/olustur")]
    [InlineData("GET", "/api/raporlar/yuk?yil=2026")]
    public async Task Token_olmadan_401(string metot, string yol) =>
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.Istemci().SendAsync(Istek(metot, yol))).StatusCode);

    [Theory]
    [InlineData("POST", "/api/cizelgeler/olustur")]
    [InlineData("POST", "/api/cizelgeler/1/yayinla")]
    [InlineData("POST", "/api/cizelgeler/1/kapat")]
    [InlineData("PUT", "/api/atamalar/1")]
    [InlineData("GET", "/api/atamalar/1/adaylar")]
    [InlineData("POST", "/api/izinler/1/karar")]
    [InlineData("POST", "/api/degisimler/1/karar")]
    [InlineData("GET", "/api/raporlar/yuk?yil=2026")]
    [InlineData("GET", "/api/raporlar/denetim/1")]
    public async Task Personel_cizelge_yonetemez_ve_rapor_goremez(string metot, string yol) =>
        Assert.Equal(HttpStatusCode.Forbidden, (await api.Istemci(Roller.Personel, 1, 5).SendAsync(Istek(metot, yol))).StatusCode);

    [Theory]
    [InlineData("POST", "/api/cizelgeler/olustur")]
    [InlineData("POST", "/api/cizelgeler/1/yayinla")]
    [InlineData("PUT", "/api/atamalar/1")]
    [InlineData("POST", "/api/degisimler/1/karar")]
    public async Task Yonetici_salt_okur(string metot, string yol) =>
        Assert.Equal(HttpStatusCode.Forbidden, (await api.Istemci(Roller.Yonetici).SendAsync(Istek(metot, yol))).StatusCode);

    [Fact]
    public async Task Baska_birime_erisilemez()
    {
        var sorumlu = api.Istemci(Roller.Sorumlu, birim: 1);
        Assert.Equal(HttpStatusCode.Forbidden, (await sorumlu.GetAsync("/api/cizelge?birimId=2&yil=2027&ay=1")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await sorumlu.GetAsync("/api/personel?birimId=3")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await sorumlu.SendAsync(Istek("POST", "/api/cizelgeler/olustur", new { birimId = 2, yil = 2027, ay = 1 }))).StatusCode);
        var personel = api.Istemci(Roller.Personel, birim: 1, personel: 5);
        Assert.Equal(HttpStatusCode.Forbidden, (await personel.GetAsync("/api/cizelge?birimId=3&yil=2026&ay=12")).StatusCode);
    }

    [Fact]
    public async Task Personel_hesabi_olmadan_kisisel_uclar_403()
    {
        var sorumlu = api.Istemci(Roller.Sorumlu, birim: 1);
        Assert.Equal(HttpStatusCode.Forbidden, (await sorumlu.GetAsync("/api/benim")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await sorumlu.SendAsync(Istek("POST", "/api/degisimler", new { verilenAtamaId = 1, karsiTarafId = 2 }))).StatusCode);
    }

    [Fact]
    public void Anonim_uc_yalnizca_giris_ve_saglik()
    {
        var anonim = api.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Where(e => e.Metadata.GetMetadata<IAllowAnonymous>() is not null)
            .Select(e => e.RoutePattern.RawText).Order().ToList();
        Assert.Equal(["/api/auth/giris", "/api/saglik"], anonim);
    }
}
