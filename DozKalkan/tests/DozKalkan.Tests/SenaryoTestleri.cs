using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using DozKalkan.Api.Alan;
using DozKalkan.Api.Guvenlik;
using DozKalkan.Api.Veri;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DozKalkan.Tests;

/// <summary>
/// Gerçek SQL Server üzerinde uçtan uca senaryolar (filtrelenmiş benzersiz indeks, rowversion, ExecuteUpdate
/// bellek içi sağlayıcıda sınanamaz). SQL Server'a ulaşılamazsa testler atlanır.
/// Bağlantı: ortam değişkeni DOZKALKAN_TEST_SQL ya da .\SQLEXPRESS01 üzerinde DozKalkan_Test veritabanı.
/// </summary>
public sealed class SqlFactAttribute : FactAttribute
{
    public SqlFactAttribute() { if (!SenaryoFabrikasi.SqlVar) Skip = "SQL Server'a ulaşılamadı; senaryo testleri atlandı."; }
}

public sealed class SenaryoFabrikasi : WebApplicationFactory<TokenServisi>
{
    public static readonly string Baglanti = Environment.GetEnvironmentVariable("DOZKALKAN_TEST_SQL")
        ?? @"Server=.\SQLEXPRESS01;Database=DozKalkan_Test;Integrated Security=True;TrustServerCertificate=True";

    public static readonly bool SqlVar = Dene();

    private static bool Dene()
    {
        try
        {
            using var c = new SqlConnection(new SqlConnectionStringBuilder(Baglanti) { InitialCatalog = "master", ConnectTimeout = 3 }.ConnectionString);
            c.Open();
            return true;
        }
        catch { return false; }
    }

    public SenaryoFabrikasi()
    {
        if (!SqlVar) return;
        using var db = new DozDbContext(new DbContextOptionsBuilder<DozDbContext>().UseSqlServer(Baglanti).Options);
        db.Database.EnsureDeleted();
    }

    protected override void ConfigureWebHost(Microsoft.AspNetCore.Hosting.IWebHostBuilder b)
    {
        b.UseSetting("Jwt:Anahtar", "test-icin-en-az-otuz-iki-karakterlik-anahtar");
        b.UseSetting("ConnectionStrings:Doz", Baglanti);
    }

    private long _sira;
    public long Sira() => Interlocked.Increment(ref _sira);
}

public class SenaryoTestleri(SenaryoFabrikasi api) : IClassFixture<SenaryoFabrikasi>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() } };

    private sealed record Giris(string Token, int Id, string? OnayAnahtari);
    private sealed record Doz(int Id, int OrderId, int HastaId, string Ilac, int OrderSurum, DateTimeOffset Planlanan, string Durum, string ZamanDurumu);
    private sealed record PaketHasta(int Id, string AdSoyad, string BileklikKodu);
    private sealed record Paket(List<PaketHasta> Hastalar, List<Doz> Dozlar);
    private sealed record IlacEtiketi(string Ilac, string LotNo, string Ham, string Not);
    private sealed record EtiketListesi(List<IlacEtiketi> Ilaclar);

    private async Task<(HttpClient C, Giris G)> GirAsync(string ad)
    {
        var c = api.CreateClient();
        var r = await c.PostAsJsonAsync("/api/auth/giris", new { kullaniciAdi = ad, sifre = BaslangicVerisi.DemoSifre });
        r.EnsureSuccessStatusCode();
        var g = (await r.Content.ReadFromJsonAsync<Giris>(Json))!;
        c.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", g.Token);
        return (c, g);
    }

    private static async Task<Paket> PaketAsync(HttpClient c) => (await c.GetFromJsonAsync<Paket>("/api/paket", Json))!;

    private static async Task<(Doz Doz, string Bileklik)> DozAsync(HttpClient c, string hasta, string ilac)
    {
        var p = await PaketAsync(c);
        var h = p.Hastalar.Single(x => x.AdSoyad == hasta);
        var d = p.Dozlar.Where(x => x.HastaId == h.Id && x.Ilac.StartsWith(ilac) && x.Durum == "Bekliyor").OrderBy(x => x.Planlanan).First();
        return (d, h.BileklikKodu);
    }

    private static async Task<string> KutuAsync(HttpClient c, string ilac, string not = "Uygun kutu")
    {
        var e = (await c.GetFromJsonAsync<EtiketListesi>("/api/etiketler", Json))!;
        return e.Ilaclar.First(x => x.Ilac.StartsWith(ilac) && x.Not == not).Ham;
    }

    private object Olay(Doz d, string bileklik, string karekod, string cihaz = "TEL-A", string? onay = null, string? gerekce = null,
        DateTimeOffset? cihazZamani = null, Guid? id = null, int? surum = null) => new
    {
        id = id ?? Guid.CreateVersion7(), planliDozId = d.Id, orderSurum = surum ?? d.OrderSurum, bileklikKodu = bileklik, karekod, onayQr = onay,
        cihazId = cihaz, cihazSira = api.Sira(), cihazZamani = cihazZamani ?? DateTimeOffset.UtcNow, gerekce,
    };

    private static async Task<OlaySonucu> AnlikAsync(HttpClient c, object olay)
    {
        var r = await c.PostAsJsonAsync("/api/uygulamalar", olay);
        Assert.True(r.IsSuccessStatusCode, await r.Content.ReadAsStringAsync());
        return (await r.Content.ReadFromJsonAsync<OlaySonucu>(Json))!;
    }

    private static async Task<List<OlaySonucu>> SenkronAsync(HttpClient c, params object[] olaylar)
    {
        var r = await c.PostAsJsonAsync("/api/senkron", olaylar);
        Assert.True(r.IsSuccessStatusCode, await r.Content.ReadAsStringAsync());
        return (await r.Content.ReadFromJsonAsync<List<OlaySonucu>>(Json))!;
    }

    [SqlFact]
    public async Task Dogru_uygulama_kabul_edilir_ayni_olay_tekrar_gelirse_ayni_sonuc_doner()
    {
        var (c, _) = await GirAsync("elif");
        var (doz, bileklik) = await DozAsync(c, "Zeynep Arslan", "Parasetamol");
        var olay = Olay(doz, bileklik, await KutuAsync(c, "Parasetamol"));

        var ilk = await AnlikAsync(c, olay);
        Assert.Equal(UygulamaSonucu.Kabul, ilk.Sonuc);
        Assert.False(ilk.Tekrar);
        Assert.Equal(5, ilk.Kontroller!.Count);

        // Ağ koptu, telefon aynı olayı yeniden gönderdi: yeni kayıt açılmaz.
        var tekrar = await AnlikAsync(c, olay);
        Assert.True(tekrar.Tekrar);
        Assert.Equal(ilk.Id, tekrar.Id);
        Assert.Equal(UygulamaSonucu.Kabul, tekrar.Sonuc);

        Assert.Equal("Uygulandi", (await PaketAsync(c)).Dozlar.Single(x => x.Id == doz.Id).Durum);

        // Aynı doz farklı bir olayla ikinci kez: hemşire çevrimiçi, ilaç henüz verilmedi → ret.
        var ikinci = await AnlikAsync(c, Olay(doz, bileklik, await KutuAsync(c, "Parasetamol")));
        Assert.Equal(UygulamaSonucu.Reddedildi, ikinci.Sonuc);
        Assert.Equal("ZATEN_UYGULANDI", ikinci.Neden);
    }

    [SqlFact]
    public async Task Iki_telefon_cevrimdisi_ayni_dozu_uygularsa_ikincisi_karantinaya_dusar()
    {
        var (elif, _) = await GirAsync("elif");
        var (burak, _) = await GirAsync("burak");
        var (doz, bileklik) = await DozAsync(elif, "Hasan Şahin", "Metoprolol");
        var kutu = await KutuAsync(elif, "Metoprolol");
        var t0 = DateTimeOffset.UtcNow.AddMinutes(-1);

        // Burak'ın telefonu cihaz saatine göre daha önce okuttu ama sunucuya ikinci ulaştı.
        var a = await SenkronAsync(elif, Olay(doz, bileklik, kutu, "TEL-ELIF", cihazZamani: t0.AddSeconds(20)));
        var b = await SenkronAsync(burak, Olay(doz, bileklik, kutu, "TEL-BURAK", cihazZamani: t0));

        Assert.Equal(UygulamaSonucu.Kabul, a[0].Sonuc);
        Assert.Equal(UygulamaSonucu.Karantina, b[0].Sonuc);
        Assert.Equal("MUKERRER", b[0].Neden);
        Assert.Contains("Elif Aydın", b[0].Aciklama);

        var (sevgi, _) = await GirAsync("sevgi");
        var liste = await sevgi.GetFromJsonAsync<JsonElement>("/api/incelemeler?durum=Acik", Json);
        var inceleme = liste.EnumerateArray().Single(i => i.GetProperty("uygulama").GetProperty("id").GetGuid() == b[0].Id);
        Assert.Equal("MUKERRER", inceleme.GetProperty("tur").GetString());
        Assert.Equal(2, inceleme.GetProperty("ayniDoz").GetArrayLength());

        var kapat = await sevgi.PostAsJsonAsync($"/api/incelemeler/{inceleme.GetProperty("id").GetInt32()}/kapat",
            new { karar = "Hasta değerlendirildi, nabız 62; hekime bilgi verildi." });
        Assert.Equal(HttpStatusCode.OK, kapat.StatusCode);
    }

    [SqlFact]
    public async Task Hekim_order_degistirince_eski_surumle_anlik_kayit_reddedilir_kuyruktaki_karantinaya_gider()
    {
        var (elif, _) = await GirAsync("elif");
        var (murat, _) = await GirAsync("murat");
        var (doz, bileklik) = await DozAsync(elif, "Ayşe Yılmaz", "Seftriakson");
        var kutu = await KutuAsync(elif, "Seftriakson");

        var r = await murat.PutAsJsonAsync($"/api/orderlar/{doz.OrderId}", new { beklenenSurum = 1, doz = 2000m, iptal = false, neden = "Ağır pnömoni, doz artırıldı" });
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        // Aynı eski sürümle ikinci değişiklik: iyimser eşzamanlılık.
        var cakisma = await murat.PutAsJsonAsync($"/api/orderlar/{doz.OrderId}", new { beklenenSurum = 1, doz = 500m, iptal = false, neden = "x" });
        Assert.Equal(HttpStatusCode.Conflict, cakisma.StatusCode);

        var anlik = await AnlikAsync(elif, Olay(doz, bileklik, kutu, surum: 1));
        Assert.Equal(UygulamaSonucu.Reddedildi, anlik.Sonuc);
        Assert.Equal("ORDER_DEGISTI", anlik.Neden);
        Assert.Contains("2000 mg", anlik.Aciklama);

        var kuyruk = await SenkronAsync(elif, Olay(doz, bileklik, kutu, surum: 1));
        Assert.Equal(UygulamaSonucu.Karantina, kuyruk[0].Sonuc);
        Assert.Equal("ESKI_ORDER", kuyruk[0].Neden);

        var gecmis = await murat.GetFromJsonAsync<JsonElement>($"/api/orderlar/{doz.OrderId}/gecmis", Json);
        Assert.Equal(2, gecmis.GetArrayLength());
    }

    [SqlFact]
    public async Task Yuksek_riskli_ilac_ikinci_hemsirenin_gecerli_QRi_olmadan_uygulanamaz()
    {
        var (elif, e) = await GirAsync("elif");
        var (_, b) = await GirAsync("burak");
        var (doz, bileklik) = await DozAsync(elif, "Ayşe Yılmaz", "İnsülin");
        var kutu = await KutuAsync(elif, "İnsülin");
        var simdi = DateTimeOffset.UtcNow;

        var qrsiz = await AnlikAsync(elif, Olay(doz, bileklik, kutu));
        Assert.Equal("ONAY_GECERSIZ", qrsiz.Neden);

        var kendi = await AnlikAsync(elif, Olay(doz, bileklik, kutu, onay: OnayQr.Uret(Convert.FromBase64String(e.OnayAnahtari!), e.Id, simdi)));
        Assert.Equal("ONAY_GECERSIZ", kendi.Neden);
        Assert.Contains("farklı", kendi.Aciklama);

        var eski = await AnlikAsync(elif, Olay(doz, bileklik, kutu, onay: OnayQr.Uret(Convert.FromBase64String(b.OnayAnahtari!), b.Id, simdi.AddMinutes(-5))));
        Assert.Equal("ONAY_GECERSIZ", eski.Neden);
        Assert.Contains("süresi", eski.Aciklama);

        var gecerli = await AnlikAsync(elif, Olay(doz, bileklik, kutu, onay: OnayQr.Uret(Convert.FromBase64String(b.OnayAnahtari!), b.Id, simdi)));
        Assert.Equal(UygulamaSonucu.Kabul, gecerli.Sonuc);
    }

    [SqlFact]
    public async Task Alerjik_hastaya_order_edilmis_ilac_basucunda_durdurulur()
    {
        var (elif, _) = await GirAsync("elif");
        var (doz, bileklik) = await DozAsync(elif, "Fatma Demir", "Metamizol");
        var s = await AnlikAsync(elif, Olay(doz, bileklik, await KutuAsync(elif, "Metamizol")));
        Assert.Equal(UygulamaSonucu.Reddedildi, s.Sonuc);
        Assert.Equal("ALERJI", s.Neden);
    }

    [SqlFact]
    public async Task Gec_doz_gerekcesiz_reddedilir_gerekceyle_kabul_edilir()
    {
        var (elif, _) = await GirAsync("elif");
        var (doz, bileklik) = await DozAsync(elif, "Mehmet Kaya", "Metoprolol");
        Assert.Equal("GEC", doz.ZamanDurumu);
        var kutu = await KutuAsync(elif, "Metoprolol");
        Assert.Equal("GEREKCE_GEREKLI", (await AnlikAsync(elif, Olay(doz, bileklik, kutu))).Neden);
        Assert.Equal(UygulamaSonucu.Kabul, (await AnlikAsync(elif, Olay(doz, bileklik, kutu, gerekce: "Hasta tetkikteydi"))).Sonuc);
    }

    [SqlFact]
    public async Task Kuyruktaki_kayit_sonradan_geri_cagrilan_partiyse_sunucu_karantinaya_alir()
    {
        var (elif, _) = await GirAsync("elif");
        var (doz, bileklik) = await DozAsync(elif, "Zeynep Arslan", "Seftriakson");
        var kutu = await KutuAsync(elif, "Seftriakson", "Geri çağrılmış parti");
        var s = await SenkronAsync(elif, Olay(doz, bileklik, kutu));
        Assert.Equal(UygulamaSonucu.Karantina, s[0].Sonuc);
        Assert.Equal("SUNUCU_ENGEL", s[0].Neden);
        Assert.Contains("geri çağrıldı", s[0].Aciklama);
    }

    [SqlFact]
    public async Task Cihaz_saati_ileri_alinmissa_karantina()
    {
        var (elif, _) = await GirAsync("elif");
        var (doz, bileklik) = await DozAsync(elif, "Ali Çelik", "Parasetamol");
        var s = await SenkronAsync(elif, Olay(doz, bileklik, await KutuAsync(elif, "Parasetamol"), cihazZamani: DateTimeOffset.UtcNow.AddMinutes(30)));
        Assert.Equal("SAAT_SUPHELI", s[0].Neden);
    }

    [SqlFact]
    public async Task Baska_kullanicinin_olay_kimligi_kullanilamaz()
    {
        var (elif, _) = await GirAsync("elif");
        var (burak, _) = await GirAsync("burak");
        var (doz, bileklik) = await DozAsync(elif, "Ali Çelik", "Parasetamol");
        var id = Guid.CreateVersion7();
        var kutu = await KutuAsync(elif, "Parasetamol", "Miadı geçmiş");
        await AnlikAsync(elif, Olay(doz, bileklik, kutu, id: id));
        var r = await burak.PostAsJsonAsync("/api/uygulamalar", Olay(doz, bileklik, kutu, cihaz: "TEL-B", id: id));
        Assert.Equal(HttpStatusCode.Conflict, r.StatusCode);
    }

    [SqlFact]
    public async Task Hash_zinciri_saglam_bir_satir_degisirse_kirilir()
    {
        var (elif, _) = await GirAsync("elif");
        var (doz, bileklik) = await DozAsync(elif, "Hasan Şahin", "Pantoprazol");
        await AnlikAsync(elif, Olay(doz, bileklik, await KutuAsync(elif, "Pantoprazol"), gerekce: "Endoskopi dönüşü"));

        var z = await elif.GetFromJsonAsync<JsonElement>("/api/denetim/zincir", Json);
        Assert.True(z.GetProperty("saglam").GetBoolean());

        using var scope = api.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DozDbContext>();
        var hedef = await db.Uygulamalar.OrderBy(x => x.SunucuZamani).FirstAsync();
        var asil = hedef.LotNo;
        await db.Uygulamalar.Where(x => x.Id == hedef.Id).ExecuteUpdateAsync(s => s.SetProperty(x => x.LotNo, "SAHTE"));
        try
        {
            var kirik = await elif.GetFromJsonAsync<JsonElement>("/api/denetim/zincir", Json);
            Assert.False(kirik.GetProperty("saglam").GetBoolean());
            Assert.Equal(hedef.Id, kirik.GetProperty("kirikKayit").GetGuid());
        }
        finally
        {
            await db.Uygulamalar.Where(x => x.Id == hedef.Id).ExecuteUpdateAsync(s => s.SetProperty(x => x.LotNo, asil));
        }
    }
}
