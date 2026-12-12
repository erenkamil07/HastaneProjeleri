using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using MiniLBYS.Api.Guvenlik;
using MiniLBYS.Api.Veri;

namespace MiniLBYS.Tests;

public sealed class LbysFabrikasi : WebApplicationFactory<TokenServisi>
{
    protected override void ConfigureWebHost(Microsoft.AspNetCore.Hosting.IWebHostBuilder b)
    {
        b.UseSetting("Veritabani:OtomatikKur", "false");
        b.UseSetting("Cihazlar:DinleyiciAktif", "false");
        b.UseSetting("Jwt:Anahtar", "test-icin-en-az-otuz-iki-karakterlik-anahtar");
        b.UseSetting("ConnectionStrings:Lbys", "Server=127.0.0.1,1;Database=yok;Connect Timeout=1;TrustServerCertificate=True");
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

public class YetkiTestleri(LbysFabrikasi api) : IClassFixture<LbysFabrikasi>
{
    private static HttpRequestMessage Istek(string metot, string yol) =>
        new(new HttpMethod(metot), yol) { Content = metot == "POST" ? JsonContent.Create(new { }) : null };

    [Theory]
    [InlineData("GET", "/api/numuneler")]
    [InlineData("GET", "/api/cihazlar")]
    [InlineData("POST", "/api/numuneler/1/uzman-onay")]
    public async Task Token_olmadan_401(string metot, string yol) =>
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.Istemci().SendAsync(Istek(metot, yol))).StatusCode);

    [Theory]
    [InlineData(Roller.Kabul, "POST", "/api/numuneler/1/uzman-onay")]
    [InlineData(Roller.Kabul, "POST", "/api/numuneler/1/teknik-onay")]
    [InlineData(Roller.Kabul, "GET", "/api/cihazlar")]
    [InlineData(Roller.Kabul, "GET", "/api/panik/bekleyen")]
    [InlineData(Roller.Teknisyen, "POST", "/api/numuneler/1/uzman-onay")]
    [InlineData(Roller.Teknisyen, "POST", "/api/numuneler")]
    [InlineData(Roller.Teknisyen, "GET", "/api/raporlar/tat")]
    public async Task Yetkisiz_rol_403(string rol, string metot, string yol) =>
        Assert.Equal(HttpStatusCode.Forbidden, (await api.Istemci(rol).SendAsync(Istek(metot, yol))).StatusCode);

    [Fact]
    public void Anonim_uc_yalnizca_giris_ve_saglik()
    {
        var anonim = api.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Where(e => e.Metadata.GetMetadata<IAllowAnonymous>() is not null)
            .Select(e => e.RoutePattern.RawText!).Order().ToList();
        Assert.Equal(["/api/auth/giris", "/api/saglik"], anonim);
    }
}
