using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using DozKalkan.Api.Guvenlik;
using DozKalkan.Api.Veri;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace DozKalkan.Tests;

/// <summary>Veritabanına hiç gitmeyen istekler: kimlik ve rol kısıtı uç noktaya girmeden reddedilmeli.</summary>
public sealed class YetkiFabrikasi : WebApplicationFactory<TokenServisi>
{
    protected override void ConfigureWebHost(Microsoft.AspNetCore.Hosting.IWebHostBuilder b)
    {
        b.UseSetting("Veritabani:OtomatikKur", "false");
        b.UseSetting("Jwt:Anahtar", "test-icin-en-az-otuz-iki-karakterlik-anahtar");
        b.UseSetting("ConnectionStrings:Doz", "Server=127.0.0.1,1;Database=yok;Connect Timeout=1;TrustServerCertificate=True");
    }

    public HttpClient Istemci(string? rol = null)
    {
        var c = CreateClient();
        if (rol is not null)
        {
            var token = Services.GetRequiredService<TokenServisi>().Uret(new Kullanici { Id = 1, KullaniciAdi = "t", AdSoyad = "T", Rol = rol }).Token;
            c.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }
        return c;
    }
}

public class YetkiTestleri(YetkiFabrikasi api) : IClassFixture<YetkiFabrikasi>
{
    private static HttpRequestMessage Istek(string metot, string yol) =>
        new(new HttpMethod(metot), yol) { Content = metot is "POST" or "PUT" ? JsonContent.Create(new { }) : null };

    [Theory]
    [InlineData("GET", "/api/paket")]
    [InlineData("POST", "/api/uygulamalar")]
    [InlineData("POST", "/api/senkron")]
    [InlineData("PUT", "/api/orderlar/1")]
    [InlineData("GET", "/api/incelemeler")]
    [InlineData("GET", "/api/etiketler")]
    public async Task Token_olmadan_401(string metot, string yol) =>
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.Istemci().SendAsync(Istek(metot, yol))).StatusCode);

    [Theory]
    [InlineData(Roller.Hemsire, "PUT", "/api/orderlar/1")]          // hemşire order değiştiremez
    [InlineData(Roller.Hemsire, "POST", "/api/incelemeler/1/kapat")] // kendi karantinasını kapatamaz
    [InlineData(Roller.Hemsire, "POST", "/api/demo/sifirla")]
    [InlineData(Roller.Hekim, "POST", "/api/uygulamalar")]          // hekim başucu kaydı açamaz
    [InlineData(Roller.Hekim, "POST", "/api/senkron")]
    [InlineData(Roller.Hekim, "POST", "/api/incelemeler/1/kapat")]
    [InlineData(Roller.Sorumlu, "POST", "/api/uygulamalar")]
    [InlineData(Roller.Sorumlu, "PUT", "/api/orderlar/1")]
    public async Task Yetkisiz_rol_403(string rol, string metot, string yol) =>
        Assert.Equal(HttpStatusCode.Forbidden, (await api.Istemci(rol).SendAsync(Istek(metot, yol))).StatusCode);

    [Fact]
    public async Task Saglik_ucu_acik()
    {
        var c = api.Istemci();
        Assert.Equal(HttpStatusCode.OK, (await c.GetAsync("/api/saglik")).StatusCode);
    }

    [Fact]
    public void Onay_anahtari_yalnizca_hemsireye_verilir()
    {
        var ts = api.Services.GetRequiredService<TokenServisi>();
        var anahtar = new byte[32];
        Assert.NotNull(ts.Uret(new Kullanici { Id = 1, KullaniciAdi = "h", AdSoyad = "H", Rol = Roller.Hemsire, OnayAnahtari = anahtar }).OnayAnahtari);
        Assert.Null(ts.Uret(new Kullanici { Id = 2, KullaniciAdi = "d", AdSoyad = "D", Rol = Roller.Hekim, OnayAnahtari = anahtar }).OnayAnahtari);
    }
}
