using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using MiniStok.Api.Guvenlik;
using MiniStok.Api.Veri;

namespace MiniStok.Tests;

/// <summary>Veritabanına hiç gitmeyen istekler: kimlik/rol/depo kısıtı uç noktaya girmeden reddedilmeli.</summary>
public sealed class StokFabrikasi : WebApplicationFactory<TokenServisi>
{
    protected override void ConfigureWebHost(Microsoft.AspNetCore.Hosting.IWebHostBuilder b)
    {
        b.UseSetting("Veritabani:OtomatikKur", "false");
        b.UseSetting("Jwt:Anahtar", "test-icin-en-az-otuz-iki-karakterlik-anahtar");
        b.UseSetting("ConnectionStrings:Stok", "Server=127.0.0.1,1;Database=yok;Connect Timeout=1;TrustServerCertificate=True");
    }

    public HttpClient Istemci(string? rol = null, int? depo = null)
    {
        var c = CreateClient();
        if (rol is not null)
        {
            var token = Services.GetRequiredService<TokenServisi>()
                .Uret(new Kullanici { Id = 1, KullaniciAdi = "t", AdSoyad = "T", Rol = rol, DepoId = depo }).Token;
            c.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }
        return c;
    }
}

public class YetkiTestleri(StokFabrikasi api) : IClassFixture<StokFabrikasi>
{
    private static HttpRequestMessage Istek(string metot, string yol, object? govde = null) =>
        new(new HttpMethod(metot), yol) { Content = metot == "POST" ? JsonContent.Create(govde ?? new { }) : null };

    [Theory]
    [InlineData("GET", "/api/stok")]
    [InlineData("GET", "/api/skt-risk")]
    [InlineData("POST", "/api/mal-kabul")]
    public async Task Token_olmadan_401(string metot, string yol) =>
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.Istemci().SendAsync(Istek(metot, yol))).StatusCode);

    [Theory]
    [InlineData(Roller.Hemsire, "POST", "/api/mal-kabul")]
    [InlineData(Roller.Hemsire, "POST", "/api/transfer")]
    [InlineData(Roller.Hemsire, "POST", "/api/imha")]
    [InlineData(Roller.Hemsire, "POST", "/api/talepler/1/karsila")]
    [InlineData(Roller.Hemsire, "GET", "/api/raporlar/imha")]
    [InlineData(Roller.Yonetici, "POST", "/api/transfer")]
    [InlineData(Roller.Yonetici, "POST", "/api/sarf")]
    [InlineData(Roller.Yonetici, "POST", "/api/skt-risk/uygula")]
    public async Task Yetkisiz_rol_403(string rol, string metot, string yol) =>
        Assert.Equal(HttpStatusCode.Forbidden, (await api.Istemci(rol, 2).SendAsync(Istek(metot, yol))).StatusCode);

    [Fact]
    public async Task Hemsire_baska_servisin_deposuna_erisemez()
    {
        var c = api.Istemci(Roller.Hemsire, depo: 2);
        Assert.Equal(HttpStatusCode.Forbidden, (await c.GetAsync("/api/stok?depoId=3")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await c.GetAsync("/api/skt-risk?depoId=1")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await c.GetAsync("/api/karekod/ornek?depoId=3&malzemeId=1")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await c.SendAsync(Istek("POST", "/api/sarf",
            new { depoId = 3, malzemeId = 1, miktar = 1, hastaProtokol = "P" }))).StatusCode);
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
