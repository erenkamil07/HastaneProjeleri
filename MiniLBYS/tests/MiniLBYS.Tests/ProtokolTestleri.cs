using System.Net;
using System.Net.Sockets;
using MiniLBYS.Protokol.Astm;
using MiniLBYS.Protokol.Hl7;

namespace MiniLBYS.Tests;

/// <summary>Gerçek TCP soketi çifti (loopback). Protokolü bellekte değil, gerçek ağ akışında test eder.</summary>
public sealed class SoketCifti : IAsyncDisposable
{
    public required TcpClient Istemci { get; init; }
    public required TcpClient Sunucu { get; init; }
    public NetworkStream A => Istemci.GetStream();
    public NetworkStream B => Sunucu.GetStream();

    public static async Task<SoketCifti> AcAsync()
    {
        var dinleyici = new TcpListener(IPAddress.Loopback, 0);
        dinleyici.Start();
        var istemci = new TcpClient();
        var kabul = dinleyici.AcceptTcpClientAsync();
        await istemci.ConnectAsync(IPAddress.Loopback, ((IPEndPoint)dinleyici.LocalEndpoint).Port);
        var sunucu = await kabul;
        dinleyici.Stop();
        return new SoketCifti { Istemci = istemci, Sunucu = sunucu };
    }

    public ValueTask DisposeAsync()
    {
        Istemci.Dispose();
        Sunucu.Dispose();
        return ValueTask.CompletedTask;
    }
}

public class AstmCerceveTestleri
{
    [Fact]
    public void Saglama_toplami_standarttaki_ornekle_ayni()
    {
        // "1H|\^&" + ETX: baytların toplamı mod 256
        var cerceve = AstmCerceve.Olustur(1, "H|\\^&\r", son: true);
        var govde = cerceve[1..^4];
        var toplam = govde.Sum(b => b) % 256;
        Assert.Equal(toplam.ToString("X2"), AstmCerceve.Kodlama.GetString(cerceve[^4..^2]));
        Assert.Equal(Kontrol.STX, cerceve[0]);
        Assert.Equal(Kontrol.ETX, cerceve[^5]);
    }

    [Fact]
    public void Cozulen_cerceve_ayni_metni_verir()
    {
        var c = AstmCerceve.Coz(AstmCerceve.Olustur(3, "R|1|^^^GLU|105|mg/dL\r", son: true));
        Assert.True(c.Gecerli);
        Assert.Equal(3, c.Numara);
        Assert.Equal("R|1|^^^GLU|105|mg/dL\r", c.Metin);
        Assert.True(c.Son);
    }

    [Fact]
    public void Bozuk_bayt_saglama_toplamina_takilir()
    {
        var cerceve = AstmCerceve.Olustur(1, "R|1|^^^GLU|105\r", son: true);
        cerceve[8] ^= 0x01; // tek bit değişimi
        var c = AstmCerceve.Coz(cerceve);
        Assert.False(c.Gecerli);
        Assert.Contains("Sağlama", c.Hata);
    }

    [Fact]
    public void Uzun_kayit_240_karakterlik_ETB_cercevelerine_bolunur()
    {
        var uzun = "C|1|I|" + new string('x', 600);
        var cerceveler = AstmCerceve.Cercevele([uzun]);
        Assert.Equal(3, cerceveler.Count); // 607 karakter (CR dahil) → 240 + 240 + 127
        Assert.Equal(Kontrol.ETB, cerceveler[0][^5]);
        Assert.Equal(Kontrol.ETB, cerceveler[1][^5]);
        Assert.Equal(Kontrol.ETX, cerceveler[2][^5]);
        Assert.All(cerceveler, c => Assert.True(c.Length <= 247));
    }

    [Fact]
    public void Cerceve_numarasi_7den_sonra_0a_doner()
    {
        var kayitlar = Enumerable.Range(1, 10).Select(i => $"R|{i}|^^^T{i}|1").ToList();
        var numaralar = AstmCerceve.Cercevele(kayitlar).Select(c => c[1] - '0').ToList();
        Assert.Equal([1, 2, 3, 4, 5, 6, 7, 0, 1, 2], numaralar);
    }

    [Fact]
    public void Gorunur_kontrol_karakterlerini_adlandirir() =>
        Assert.Equal("<ENQ><STX>1H<CR><ETX>", Kontrol.Gorunur("\u0005\u00021H\r\u0003"));
}

public class AstmAktarimTestleri
{
    private static readonly List<string> Mesaj = AstmMesajlari.SonucMesaji("BIOKIM-1", "26120600017",
        [new AstmSonuc("", "GLU", "105", 105, "mg/dL", "70^100", "H", 'F', new DateTime(2026, 12, 6, 10, 0, 0), null)],
        new DateTime(2026, 12, 6, 10, 0, 0));

    [Fact]
    public async Task Mesaj_soket_uzerinden_el_sikisarak_iletilir()
    {
        await using var s = await SoketCifti.AcAsync();
        var alici = new AstmBaglanti(s.B);
        var alma = alici.AlAsync();
        await new AstmBaglanti(s.A).GonderAsync(Mesaj);
        var gelen = await alma;
        Assert.Equal(Mesaj, gelen);
    }

    [Fact]
    public async Task Bozuk_cerceve_NAK_alir_ve_yeniden_gonderilir()
    {
        await using var s = await SoketCifti.AcAsync();
        var hat = new List<string>();
        var alici = new AstmBaglanti(s.B) { Gozlemci = (yon, m) => { lock (hat) hat.Add(yon + m); } };
        var alma = alici.AlAsync();

        // İkinci çerçevenin ilk denemesinde bir bayt bozulur.
        var gonderen = new AstmBaglanti(s.A)
        {
            CerceveFiltresi = (deneme, c) =>
            {
                if (deneme > 1 || c[1] != (byte)'2') return c;
                var b = (byte[])c.Clone();
                b[5] ^= 0x20;
                return b;
            },
        };
        await gonderen.GonderAsync(Mesaj);
        Assert.Equal(Mesaj, await alma);
        Assert.Contains("→<NAK>", hat);
        Assert.Contains(hat, x => x.StartsWith("!Sağlama"));
    }

    [Fact]
    public async Task Hep_bozuk_giden_cerceve_6_denemeden_sonra_iptal_edilir()
    {
        await using var s = await SoketCifti.AcAsync();
        var alici = new AstmBaglanti(s.B);
        var alma = alici.AlAsync();
        var gonderen = new AstmBaglanti(s.A) { CerceveFiltresi = (_, c) => { var b = (byte[])c.Clone(); b[3] ^= 0x01; return b; } };
        var hata = await Assert.ThrowsAsync<AstmProtokolHatasi>(() => gonderen.GonderAsync(Mesaj));
        Assert.Contains("6 denemede", hata.Message);
        Assert.Empty((await alma)!); // alıcı EOT gördü, hiçbir kayıt kabul edilmedi
    }

    [Fact]
    public async Task Cevap_gelmezse_gonderen_zaman_asimina_duser()
    {
        await using var s = await SoketCifti.AcAsync();
        var gonderen = new AstmBaglanti(s.A) { CevapZamanAsimi = TimeSpan.FromMilliseconds(300) };
        var hata = await Assert.ThrowsAsync<AstmProtokolHatasi>(() => gonderen.GonderAsync(Mesaj));
        Assert.Contains("zamanında", hata.Message);
    }
}

public class AstmMesajTestleri
{
    [Fact]
    public void Sorgu_mesaji_barkodu_tasir()
    {
        var m = AstmMesajlari.Yorumla(AstmMesajlari.Sorgu("BIOKIM-1", "26120600017", DateTime.Now));
        Assert.Equal("BIOKIM-1", m.Gonderen);
        Assert.Equal(["26120600017"], m.SorguBarkodlari);
    }

    [Fact]
    public void Siparis_cevabi_hasta_ve_testleri_tasir()
    {
        var hasta = new AstmHasta("H42", "IŞIK", "Şükrü", new DateOnly(1980, 3, 1), 'M');
        var kayitlar = AstmMesajlari.SiparisCevabi("MINILBYS", new AstmSiparis("26120600017", ["GLU", "CREA", "ALT"], "Serum", hasta), DateTime.Now);
        var m = AstmMesajlari.Yorumla(kayitlar);
        var s = Assert.Single(m.Siparisler);
        Assert.Equal("26120600017", s.Barkod);
        Assert.Equal(["GLU", "CREA", "ALT"], s.TestKodlari);
        Assert.Equal("Serum", s.NumuneTipi);
        Assert.Equal("ISIK", s.Hasta!.Soyad); // Türkçe karakter ASCII'ye indirgenir
        Assert.Equal("Sukru", s.Hasta.Ad);
        Assert.Equal(new DateOnly(1980, 3, 1), s.Hasta.DogumTarihi);
    }

    [Fact]
    public void Sonuc_mesaji_deger_bayrak_ve_yorumla_cozulur()
    {
        var zaman = new DateTime(2026, 12, 6, 10, 15, 0);
        var kayitlar = AstmMesajlari.SonucMesaji("BIOKIM-1", "26120600017",
        [
            new AstmSonuc("", "GLU", "412", 412, "mg/dL", "70^100", "HH", 'F', zaman, null),
            new AstmSonuc("", "K", "5.9", 5.9m, "mmol/L", "3.5^5.1", "H", 'F', zaman, "Hemoliz indeksi yüksek"),
        ], zaman);
        var m = AstmMesajlari.Yorumla(kayitlar);
        Assert.Equal(2, m.Sonuclar.Count);
        Assert.All(m.Sonuclar, x => Assert.Equal("26120600017", x.Barkod));
        Assert.Equal(412m, m.Sonuclar[0].Deger);
        Assert.Equal("HH", m.Sonuclar[0].Bayrak);
        Assert.Equal(5.9m, m.Sonuclar[1].Deger);
        Assert.Equal("Hemoliz indeksi yüksek", m.Sonuclar[1].CihazNotu);
        Assert.Equal(zaman, m.Sonuclar[1].Zaman);
    }

    [Fact]
    public void Ayrac_iceren_deger_kacis_ile_bozulmadan_tasinir()
    {
        var k = AstmMesajlari.SonucMesaji("C", "B1", [new AstmSonuc("", "X", ">1000|a^b", null, "U", "", "A", 'F', null, null)], DateTime.Now);
        Assert.Equal(">1000|a^b", AstmMesajlari.Yorumla(k).Sonuclar[0].HamDeger);
    }
}

public class Hl7Testleri
{
    private static readonly DateTime Zaman = new(2026, 12, 6, 11, 0, 0);

    private static string Ornek() => Hl7Mesajlari.Oru("HEMATO-1", "MSG0001", "26120600018", Zaman,
    [
        new Hl7Gozlem("718-7", "Hemoglobin", "LN", "6.4", 6.4m, "g/dL", "12.0-16.0", "LL", "F"),
        new Hl7Gozlem("6690-2", "WBC", "LN", "7.2", 7.2m, "10*3/uL", "4.0-10.0", "N", "F"),
    ]);

    [Fact]
    public void Oru_mesaji_yorumlanir()
    {
        var m = Hl7Mesajlari.OruYorumla(Hl7Mesaj.Coz(Ornek()));
        Assert.Equal("MSG0001", m.KontrolNo);
        Assert.Equal("HEMATO-1", m.GonderenUygulama);
        Assert.Equal("26120600018", m.Barkod);
        Assert.Equal(Zaman, m.GozlemZamani);
        Assert.Equal(2, m.Gozlemler.Count);
        Assert.Equal(("718-7", 6.4m, "LL"), (m.Gozlemler[0].TestKodu, m.Gozlemler[0].Deger!.Value, m.Gozlemler[0].Bayrak));
    }

    [Fact]
    public void Msh_alan_numaralari_standarda_uyar()
    {
        var m = Hl7Mesaj.Coz(Ornek());
        Assert.Equal("|", m.Msh[1]);
        Assert.Equal("^~\\&", m.Msh[2]);
        Assert.Equal("HEMATO-1", m.Msh[3]);
        Assert.Equal("ORU^R01", m.MesajTipi);
        Assert.Equal("2.5", m.Msh[12]);
    }

    [Fact]
    public void Ack_gelen_mesajin_kontrol_numarasini_doner()
    {
        var ack = Hl7Mesaj.Coz(Hl7Mesajlari.Ack(Hl7Mesaj.Coz(Ornek()), "AA", null, "ACK1", Zaman));
        var msa = ack.Segment("MSA")!.Value;
        Assert.Equal("AA", msa[1]);
        Assert.Equal("MSG0001", msa[2]);
        Assert.Equal("HEMATO-1", ack.Msh[5]);
    }

    [Fact]
    public void Oru_olmayan_mesaj_reddedilir() =>
        Assert.Throws<FormatException>(() => Hl7Mesajlari.OruYorumla(Hl7Mesaj.Coz("MSH|^~\\&|A|B|C|D|20261206||ADT^A01|1|P|2.5\r")));

    [Fact]
    public async Task Mllp_cercevesi_soket_uzerinden_tasinir()
    {
        await using var s = await SoketCifti.AcAsync();
        var okuma = Mllp.OkuAsync(s.B);
        await Mllp.YazAsync(s.A, Ornek());
        Assert.Equal(Ornek(), await okuma);
    }
}
