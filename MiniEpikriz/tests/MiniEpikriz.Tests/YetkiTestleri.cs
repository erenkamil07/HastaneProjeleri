using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using MiniEpikriz.Api.Guvenlik;
using MiniEpikriz.Api.Veri;

namespace MiniEpikriz.Tests;

/// <summary>Veritabanı gerektirmeyen yetki testleri: politika denetimi veritabanına gitmeden önce yapılır.</summary>
public sealed class EpikrizFabrikasi : WebApplicationFactory<TokenServisi>
{
    protected override void ConfigureWebHost(Microsoft.AspNetCore.Hosting.IWebHostBuilder b)
    {
        b.UseSetting("Veritabani:OtomatikKur", "false");
        b.UseSetting("Jwt:Anahtar", "test-icin-en-az-otuz-iki-karakterlik-anahtar");
        b.UseSetting("Claude:Etkin", "false");
        b.UseSetting("ConnectionStrings:Epikriz", "Server=127.0.0.1,1;Database=yok;Connect Timeout=1;TrustServerCertificate=True");
    }

    public HttpClient Istemci(string? rol = null, int? servis = null)
    {
        var c = CreateClient();
        if (rol is not null)
        {
            var token = Services.GetRequiredService<TokenServisi>()
                .Uret(new Kullanici { Id = 1, KullaniciAdi = "t", AdSoyad = "T", SifreHash = "", Rol = rol, ServisId = servis }).Token;
            c.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }
        return c;
    }
}

public class YetkiTestleri(EpikrizFabrikasi api) : IClassFixture<EpikrizFabrikasi>
{
    private static HttpRequestMessage Istek(string metot, string yol) =>
        new(new HttpMethod(metot), yol) { Content = metot is "POST" or "PUT" ? JsonContent.Create(new { surumNo = 1, uretici = "Kural", bolumler = Array.Empty<object>(), gerekce = "x" }) : null };

    [Theory]
    [InlineData("GET", "/api/yatislar")]
    [InlineData("GET", "/api/yatislar/1/epikriz")]
    [InlineData("POST", "/api/yatislar/1/epikriz/uret")]
    [InlineData("GET", "/api/raporlar/ozet")]
    public async Task Token_olmadan_401(string metot, string yol) =>
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.Istemci().SendAsync(Istek(metot, yol))).StatusCode);

    [Theory]
    [InlineData("POST", "/api/epikriz/1/onayla")]
    [InlineData("POST", "/api/epikriz/1/onay-geri-al")]
    [InlineData("GET", "/api/raporlar/ozet")]
    [InlineData("GET", "/api/raporlar/duzenleme")]
    public async Task Asistan_onaylayamaz_ve_rapor_goremez(string metot, string yol) =>
        Assert.Equal(HttpStatusCode.Forbidden, (await api.Istemci(Roller.Asistan, 1).SendAsync(Istek(metot, yol))).StatusCode);

    [Theory]
    [InlineData("POST", "/api/yatislar/1/epikriz/uret")]
    [InlineData("PUT", "/api/epikriz/1")]
    [InlineData("POST", "/api/epikriz/1/onayla")]
    public async Task Kalite_birimi_epikriz_yazamaz(string metot, string yol) =>
        Assert.Equal(HttpStatusCode.Forbidden, (await api.Istemci(Roller.Yonetici).SendAsync(Istek(metot, yol))).StatusCode);

    [Fact]
    public async Task Baska_servisin_listesi_istenemez() =>
        Assert.Equal(HttpStatusCode.Forbidden, (await api.Istemci(Roller.Hekim, 1).GetAsync("/api/yatislar?servisId=2")).StatusCode);

    [Fact]
    public async Task Claude_kapaliyken_uretici_durumu_bildirilir()
    {
        var d = await api.Istemci(Roller.Hekim, 1).GetFromJsonAsync<Dictionary<string, object>>("/api/uretici");
        Assert.Equal("False", d!["claude"].ToString());
        Assert.Equal("claude-opus-5-5", d["model"].ToString());
    }

    [Fact]
    public async Task Saglik_ucu_anonim() =>
        Assert.Equal(HttpStatusCode.OK, (await api.Istemci().GetAsync("/api/saglik")).StatusCode);
}
