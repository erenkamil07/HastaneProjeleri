using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using MiniRandevu.Api.Alan;
using MiniRandevu.Api.Guvenlik;
using MiniRandevu.Api.Veri;

namespace MiniRandevu.Tests;

public class EkRandevuTestleri
{
    [Fact]
    public void Poisson_binom_esit_olasilikta_binom_verir()
    {
        var d = EkRandevu.PoissonBinom([0.5, 0.5, 0.5]);
        Assert.Equal([0.125, 0.375, 0.375, 0.125], d);
        Assert.Equal(1, EkRandevu.PoissonBinom([0.1, 0.7, 0.33, 0.9]).Sum(), 12);
    }

    [Fact]
    public void Herkes_gelecekse_ek_onerilmez()
    {
        var a = EkRandevu.Hesapla(10, Enumerable.Repeat(0.0, 10).ToList());
        Assert.Equal(0, a.Onerilen);
        Assert.Equal(0, a.Secenekler[0].BeklenenBosSlot);
    }

    [Fact]
    public void Yuksek_riskte_ek_onerir_ve_secilen_en_dusuk_maliyettir()
    {
        var a = EkRandevu.Hesapla(20, Enumerable.Repeat(0.3, 20).ToList(), tasmaMaliyet: 3.0);
        Assert.InRange(a.KapasiteUstu, 1, 5);
        Assert.Equal(a.Secenekler.Min(s => s.Maliyet), a.Secenekler[a.Onerilen].Maliyet);
        Assert.Equal(6.0, a.BeklenenGelmeme, 6);
        // "Beklenen gelmeme (6) kadar ek ver" safça olurdu: taşma boş slottan pahalıyken öneri daha azdır
        Assert.True(a.Secenekler[a.Onerilen].Maliyet < a.Secenekler[6].Maliyet);
    }

    [Fact]
    public void Tasma_pahalilastikca_daha_az_ek_onerilir()
    {
        var riskler = Enumerable.Repeat(0.25, 24).ToList();
        var ucuz = EkRandevu.Hesapla(24, riskler, tasmaMaliyet: 1.0);
        var pahali = EkRandevu.Hesapla(24, riskler, tasmaMaliyet: 4.0);
        Assert.True(pahali.Onerilen < ucuz.Onerilen);
    }

    [Fact]
    public void Bos_slot_kapasite_ustunden_ayrilir()
    {
        var a = EkRandevu.Hesapla(10, Enumerable.Repeat(0.4, 7).ToList());
        Assert.Equal(3, a.BosSlot);
        Assert.Equal(Math.Max(0, a.Onerilen - 3), a.KapasiteUstu);
        Assert.Contains("boş slot", a.Gerekce);
    }
}

/// <summary>Veritabanına hiç gitmeyen istekler: kimlik/rol/poliklinik kısıtı uca girmeden reddedilmeli.</summary>
public sealed class RandevuFabrikasi : WebApplicationFactory<TokenServisi>
{
    protected override void ConfigureWebHost(Microsoft.AspNetCore.Hosting.IWebHostBuilder b)
    {
        b.UseSetting("Veritabani:OtomatikKur", "false");
        b.UseSetting("Jwt:Anahtar", "test-icin-en-az-otuz-iki-karakterlik-anahtar");
        b.UseSetting("ConnectionStrings:Randevu", "Server=127.0.0.1,1;Database=yok;Connect Timeout=1;TrustServerCertificate=True");
    }

    public HttpClient Istemci(string? rol = null, int? pol = null)
    {
        var c = CreateClient();
        if (rol is not null)
        {
            var token = Services.GetRequiredService<TokenServisi>()
                .Uret(new Kullanici { Id = 1, KullaniciAdi = "t", AdSoyad = "T", Rol = rol, PoliklinikId = pol }).Token;
            c.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }
        return c;
    }
}

public class YetkiTestleri(RandevuFabrikasi api) : IClassFixture<RandevuFabrikasi>
{
    private static HttpRequestMessage Istek(string metot, string yol, object? govde = null) =>
        new(new HttpMethod(metot), yol) { Content = metot == "POST" ? JsonContent.Create(govde ?? new { }) : null };

    [Theory]
    [InlineData("GET", "/api/gunluk")]
    [InlineData("GET", "/api/ozet")]
    [InlineData("POST", "/api/randevular")]
    [InlineData("GET", "/api/model/surumler")]
    public async Task Token_olmadan_401(string metot, string yol) =>
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.Istemci().SendAsync(Istek(metot, yol))).StatusCode);

    [Theory]
    [InlineData("GET", "/api/model/surumler")]
    [InlineData("GET", "/api/model/1")]
    [InlineData("POST", "/api/model/egit")]
    [InlineData("POST", "/api/model/1/aktiflestir")]
    [InlineData("POST", "/api/simulasyon/gunu-kapat")]
    [InlineData("GET", "/api/raporlar/kirilim")]
    [InlineData("GET", "/api/raporlar/izleme")]
    [InlineData("GET", "/api/raporlar/grup-kalibrasyon")]
    public async Task Sekreter_model_ve_rapora_erisemez(string metot, string yol) =>
        Assert.Equal(HttpStatusCode.Forbidden, (await api.Istemci(Roller.Sekreter, 1).SendAsync(Istek(metot, yol))).StatusCode);

    [Fact]
    public async Task Sekreter_baska_poliklinige_erisemez()
    {
        var c = api.Istemci(Roller.Sekreter, pol: 1);
        Assert.Equal(HttpStatusCode.Forbidden, (await c.GetAsync("/api/gunluk?poliklinikId=2")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await c.GetAsync("/api/hatirlatma-listesi?poliklinikId=2")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await c.GetAsync("/api/ozet?poliklinikId=3")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await c.GetAsync("/api/bos-slotlar?hastaId=1&poliklinikId=2")).StatusCode);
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
