using System.Net;
using System.Net.Sockets;
using Microsoft.Extensions.Logging.Abstractions;
using MiniLBYS.Protokol.Astm;
using MiniLBYS.Protokol.Hl7;
using MiniLBYS.Simulator;

namespace MiniLBYS.Tests;

/// <summary>
/// Gerçek sanal cihazları (simülatör kodu) sahte bir LBYS sunucusuna karşı çalıştırır:
/// cihazın protokol davranışı (sorgu → iş listesi → sonuç, ACK/yeniden deneme) uçtan uca doğrulanır.
/// </summary>
public class SimulatorTestleri
{
    private static (TcpListener Dinleyici, int Port) Dinle()
    {
        var d = new TcpListener(IPAddress.Loopback, 0);
        d.Start();
        return (d, ((IPEndPoint)d.LocalEndpoint).Port);
    }

    private static CihazAyari Ayar(string protokol, int port) =>
        new() { Kod = protokol == "HL7" ? "HEMATO-T" : "BIOKIM-T", Protokol = protokol, Sunucu = "127.0.0.1", Port = port, AnalizSuresiMs = 0 };

    private static CancellationToken Zaman(int sn = 10) => new CancellationTokenSource(TimeSpan.FromSeconds(sn)).Token;

    [Fact]
    public async Task Astm_cihazi_barkodu_sorar_yalnizca_istenen_testleri_calisir()
    {
        var (dinleyici, port) = Dinle();
        var cihaz = new AstmCihazi(Ayar("ASTM", port), new SimDurumu(), NullLogger<AstmCihazi>.Instance);
        await cihaz.StartAsync(default);
        try
        {
            cihaz.NumuneYukle(new NumuneIsi("26120600099", Senaryo.Normal));
            using var istemci = await dinleyici.AcceptTcpClientAsync(Zaman());
            var hat = new AstmBaglanti(istemci.GetStream());

            var sorgu = AstmMesajlari.Yorumla((await hat.AlAsync(Zaman()))!);
            Assert.Equal(["26120600099"], sorgu.SorguBarkodlari);

            await hat.GonderAsync(AstmMesajlari.SiparisCevabi("LBYS", new AstmSiparis("26120600099", ["GLU", "K"], "Serum", null), DateTime.Now));

            var sonuc = AstmMesajlari.Yorumla((await hat.AlAsync(Zaman()))!);
            Assert.Equal(["GLU", "K"], sonuc.Sonuclar.Select(s => s.TestKodu));
            Assert.All(sonuc.Sonuclar, s => Assert.Equal("26120600099", s.Barkod));
            Assert.All(sonuc.Sonuclar, s => Assert.NotNull(s.Deger));
        }
        finally
        {
            await cihaz.StopAsync(default);
            dinleyici.Stop();
        }
    }

    [Fact]
    public async Task Panik_senaryosunda_cihaz_kritik_bayrak_gonderir()
    {
        var (dinleyici, port) = Dinle();
        var cihaz = new Hl7Cihazi(Ayar("HL7", port), new SimDurumu(), NullLogger<Hl7Cihazi>.Instance);
        await cihaz.StartAsync(default);
        try
        {
            cihaz.NumuneYukle(new NumuneIsi("B1", Senaryo.Panik));
            using var istemci = await dinleyici.AcceptTcpClientAsync(Zaman());
            var akis = istemci.GetStream();
            var mesaj = Hl7Mesaj.Coz((await Mllp.OkuAsync(akis, Zaman()))!);
            await Mllp.YazAsync(akis, Hl7Mesajlari.Ack(mesaj, "AA", null, "A1", DateTime.Now));

            var oru = Hl7Mesajlari.OruYorumla(mesaj);
            Assert.Equal("B1", oru.Barkod);
            Assert.Equal(6, oru.Gozlemler.Count);
            Assert.Contains(oru.Gozlemler, g => g.Bayrak is "LL" or "HH");
            Assert.Equal("g/L", oru.Gozlemler.Single(g => g.TestKodu == "HGB").Birim);
        }
        finally
        {
            await cihaz.StopAsync(default);
            dinleyici.Stop();
        }
    }

    [Fact]
    public async Task Hl7_cihazi_AR_alirsa_ayni_numuneyi_tekrar_gonderir_AE_alirsa_gondermez()
    {
        var (dinleyici, port) = Dinle();
        var durum = new SimDurumu();
        var cihaz = new Hl7Cihazi(Ayar("HL7", port), durum, NullLogger<Hl7Cihazi>.Instance);
        await cihaz.StartAsync(default);
        try
        {
            cihaz.NumuneYukle(new NumuneIsi("B2", Senaryo.Normal));

            // 1. gönderim: AR (geçici hata) → cihaz bağlantıyı kapatıp yeniden dener
            using (var i1 = await dinleyici.AcceptTcpClientAsync(Zaman()))
            {
                var m1 = Hl7Mesaj.Coz((await Mllp.OkuAsync(i1.GetStream(), Zaman()))!);
                await Mllp.YazAsync(i1.GetStream(), Hl7Mesajlari.Ack(m1, "AR", "veritabani mesgul", "A1", DateTime.Now));
            }
            // 2. gönderim: aynı barkod tekrar gelir; bu kez AE → cihaz vazgeçer
            using var i2 = await dinleyici.AcceptTcpClientAsync(Zaman());
            var m2 = Hl7Mesaj.Coz((await Mllp.OkuAsync(i2.GetStream(), Zaman()))!);
            Assert.Equal("B2", Hl7Mesajlari.OruYorumla(m2).Barkod);
            await Mllp.YazAsync(i2.GetStream(), Hl7Mesajlari.Ack(m2, "AE", "Barkod bulunamadi", "A2", DateTime.Now));

            await Task.Delay(500);
            Assert.Equal(0, cihaz.Bekleyen);
            Assert.Contains(durum.Log(0), l => l.Metin.Contains("tekrar gönderilmeyecek"));
        }
        finally
        {
            await cihaz.StopAsync(default);
            dinleyici.Stop();
        }
    }
}
