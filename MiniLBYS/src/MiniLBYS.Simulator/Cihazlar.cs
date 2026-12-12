using System.Collections.Concurrent;
using System.Net.Sockets;
using System.Threading.Channels;
using MiniLBYS.Protokol.Astm;
using MiniLBYS.Protokol.Hl7;

namespace MiniLBYS.Simulator;

public sealed class CihazAyari
{
    public string Kod { get; set; } = "";
    public string Ad { get; set; } = "";
    public string Protokol { get; set; } = "ASTM"; // ASTM | HL7
    public string Sunucu { get; set; } = "localhost";
    public int Port { get; set; }
    /// <summary>Analiz süresi (ms): cihaz numuneyi "işlerken" geçen süre.</summary>
    public int AnalizSuresiMs { get; set; } = 2500;
}

/// <summary>Arıza enjeksiyonu: sunumda "cihaz hattı bozulursa ne olur?" sorusunu canlı göstermek için.</summary>
public sealed class ArizaAyarlari
{
    /// <summary>Giden ASTM çerçevesinin ilk denemede bozulma olasılığı (alıcı NAK dönmeli, cihaz tekrar göndermeli).</summary>
    public double CerceveBozmaOrani { get; set; }
    /// <summary>Sonuç gönderimi ortasında bağlantının kopma olasılığı (LBYS yarım mesajı kaydetmemeli).</summary>
    public double KopmaOrani { get; set; }
}

public sealed record LogSatiri(long No, DateTime Zaman, string Cihaz, string Yon, string Metin);

public sealed class SimDurumu
{
    private long _no;
    private readonly ConcurrentQueue<LogSatiri> _log = new();
    public ArizaAyarlari Ariza { get; } = new();

    public void Yaz(string cihaz, string yon, string metin)
    {
        _log.Enqueue(new LogSatiri(Interlocked.Increment(ref _no), DateTime.Now, cihaz, yon, metin));
        while (_log.Count > 1000) _log.TryDequeue(out _);
    }

    public IEnumerable<LogSatiri> Log(long sonra) => _log.Where(x => x.No > sonra);
}

public sealed record NumuneIsi(string Barkod, Senaryo Senaryo, int Deneme = 1);

/// <summary>Sanal analizör ortak kısmı: iş kuyruğu, bağlantı yönetimi, durum.</summary>
public abstract class SanalCihaz(CihazAyari ayar, SimDurumu durum, ILogger log) : BackgroundService
{
    protected readonly Channel<NumuneIsi> Kuyruk = Channel.CreateUnbounded<NumuneIsi>();
    protected readonly Random R = new();
    protected TcpClient? Baglanti;
    private int _bekleyen;

    public CihazAyari Ayar => ayar;
    public string Durum { get; protected set; } = "Başlatılıyor";
    public bool Bagli => Baglanti?.Connected == true;
    public bool Kapali { get; set; }
    public int Bekleyen => _bekleyen;
    public int Islenen { get; protected set; }
    public string? SonHata { get; protected set; }
    public abstract IReadOnlyList<CihazTesti> Testler { get; }

    public void NumuneYukle(NumuneIsi is_)
    {
        Interlocked.Increment(ref _bekleyen);
        Kuyruk.Writer.TryWrite(is_);
        Yaz("•", $"Numune yüklendi: {is_.Barkod} ({is_.Senaryo})");
    }

    protected void Yaz(string yon, string metin) => durum.Yaz(ayar.Kod, yon, metin);
    protected ArizaAyarlari Ariza => durum.Ariza;

    protected async Task<NetworkStream> BaglanAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            if (Kapali) { Durum = "Kapalı"; BaglantiyiKapat(); await Task.Delay(1000, ct); continue; }
            if (Bagli) return Baglanti!.GetStream();
            try
            {
                Durum = "Bağlanıyor";
                Baglanti?.Dispose();
                Baglanti = new TcpClient { NoDelay = true };
                await Baglanti.ConnectAsync(ayar.Sunucu, ayar.Port, ct);
                Durum = "Bağlı";
                Yaz("•", $"LBYS'ye bağlandı ({ayar.Sunucu}:{ayar.Port}, {ayar.Protokol})");
                return Baglanti.GetStream();
            }
            catch (SocketException)
            {
                Durum = "LBYS'ye ulaşılamıyor";
                await Task.Delay(3000, ct);
            }
        }
        throw new OperationCanceledException(ct);
    }

    protected void BaglantiyiKapat()
    {
        Baglanti?.Dispose();
        Baglanti = null;
    }

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        await foreach (var is_ in Kuyruk.Reader.ReadAllAsync(ct))
        {
            try
            {
                var akis = await BaglanAsync(ct);
                Durum = $"Çalışıyor: {is_.Barkod}";
                await IsleAsync(akis, is_, ct);
                Islenen++;
                SonHata = null;
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { break; }
            catch (Exception ex) when (ex is AstmProtokolHatasi or IOException or SocketException or ObjectDisposedException or TimeoutException)
            {
                SonHata = ex.Message;
                Yaz("!", $"{is_.Barkod}: {ex.Message}");
                BaglantiyiKapat();
                if (is_.Deneme < 3)
                {
                    Yaz("•", $"{is_.Barkod} yeniden kuyruğa alındı (deneme {is_.Deneme + 1}/3)");
                    Interlocked.Increment(ref _bekleyen);
                    Kuyruk.Writer.TryWrite(is_ with { Deneme = is_.Deneme + 1 });
                }
            }
            catch (Exception ex)
            {
                log.LogError(ex, "{Cihaz} beklenmeyen hata", ayar.Kod);
                SonHata = ex.Message;
            }
            finally
            {
                Interlocked.Decrement(ref _bekleyen);
                Durum = Bagli ? "Bağlı" : Durum;
            }
        }
    }

    protected abstract Task IsleAsync(NetworkStream akis, NumuneIsi is_, CancellationToken ct);

    /// <summary>Kopma arızası: çerçevenin yarısını gönderip bağlantıyı keser.</summary>
    protected byte[] KopmaUygula(byte[] veri)
    {
        var b = Baglanti;
        _ = Task.Delay(150).ContinueWith(_ => b?.Dispose());
        Yaz("!", "ARIZA: bağlantı mesajın ortasında koparıldı");
        return veri[..(veri.Length / 2)];
    }
}

/// <summary>
/// Biyokimya analizörü, ASTM, çift yönlü (host query):
/// barkodu okur → LBYS'ye Q ile sorar → gelen O kaydındaki testleri çalışır → R kayıtlarıyla sonuç gönderir.
/// </summary>
public sealed class AstmCihazi(CihazAyari ayar, SimDurumu durum, ILogger<AstmCihazi> log) : SanalCihaz(ayar, durum, log)
{
    public override IReadOnlyList<CihazTesti> Testler => Katalog.Biyokimya;

    protected override async Task IsleAsync(NetworkStream akis, NumuneIsi is_, CancellationToken ct)
    {
        var hat = new AstmBaglanti(akis) { Gozlemci = Yaz, CevapZamanAsimi = TimeSpan.FromSeconds(10) };
        await hat.GonderAsync(AstmMesajlari.Sorgu(Ayar.Kod, is_.Barkod, DateTime.Now), ct);

        using var zaman = CancellationTokenSource.CreateLinkedTokenSource(ct);
        zaman.CancelAfter(TimeSpan.FromSeconds(15));
        IReadOnlyList<string>? cevap;
        try { cevap = await hat.AlAsync(zaman.Token); }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { throw new TimeoutException("LBYS sorguya cevap vermedi."); }
        if (cevap is null) throw new IOException("LBYS bağlantıyı kapattı.");

        var siparis = AstmMesajlari.Yorumla(cevap).Siparisler.FirstOrDefault(s => s.Barkod == is_.Barkod);
        if (siparis is null || siparis.TestKodlari.Count == 0)
        {
            Yaz("•", $"{is_.Barkod}: bu cihaz için istem yok, numune atlandı");
            return;
        }

        var testler = siparis.TestKodlari.Select(k => Testler.FirstOrDefault(t => t.Kod == k)).ToList();
        foreach (var k in siparis.TestKodlari.Where(k => Testler.All(t => t.Kod != k)))
            Yaz("!", $"Cihaz '{k}' testini tanımıyor (test menüsünde yok)");

        await Task.Delay(Ayar.AnalizSuresiMs, ct);

        var uretici = new DegerUretici(R);
        var panikTesti = siparis.TestKodlari.Contains("K") && R.Next(2) == 0 ? "K" : siparis.TestKodlari.FirstOrDefault(k => k is "GLU" or "K" or "NA") ?? siparis.TestKodlari[0];
        var simdi = DateTime.Now;
        var sonuclar = testler.OfType<CihazTesti>().Select(t =>
        {
            var (ham, deger, bayrak, not) = uretici.Uret(t, is_.Senaryo, t.Kod == panikTesti);
            return new AstmSonuc(is_.Barkod, t.Kod, ham, deger, t.Birim,
                $"{t.RefAlt.ToString(System.Globalization.CultureInfo.InvariantCulture)}^{t.RefUst.ToString(System.Globalization.CultureInfo.InvariantCulture)}",
                bayrak, 'F', simdi, not);
        }).ToList();

        var bozuldu = false;
        var koptu = false;
        var sonucHatti = new AstmBaglanti(akis)
        {
            Gozlemci = Yaz,
            CevapZamanAsimi = TimeSpan.FromSeconds(10),
            CerceveFiltresi = (deneme, c) =>
            {
                if (!koptu && deneme == 1 && c[1] == (byte)'4' && R.NextDouble() < Ariza.KopmaOrani) { koptu = true; return KopmaUygula(c); }
                if (!bozuldu && deneme == 1 && R.NextDouble() < Ariza.CerceveBozmaOrani)
                {
                    bozuldu = true;
                    var b = (byte[])c.Clone();
                    b[3] ^= 0x01;
                    Yaz("!", "ARIZA: çerçevede bir bit bozuldu (sağlama toplamı tutmayacak)");
                    return b;
                }
                return c;
            },
        };
        await sonucHatti.GonderAsync(AstmMesajlari.SonucMesaji(Ayar.Kod, is_.Barkod, sonuclar, simdi), ct);
        Yaz("•", $"{is_.Barkod}: {sonuclar.Count} sonuç gönderildi");
    }
}

/// <summary>
/// Hemogram analizörü, HL7 v2.5 / MLLP, tek yönlü: sorgu yapmaz, tüm paneli çalışır, ORU^R01 gönderir, ACK bekler.
/// </summary>
public sealed class Hl7Cihazi(CihazAyari ayar, SimDurumu durum, ILogger<Hl7Cihazi> log) : SanalCihaz(ayar, durum, log)
{
    private int _kontrolNo;
    public override IReadOnlyList<CihazTesti> Testler => Katalog.Hemogram;

    protected override async Task IsleAsync(NetworkStream akis, NumuneIsi is_, CancellationToken ct)
    {
        await Task.Delay(Ayar.AnalizSuresiMs, ct);
        var uretici = new DegerUretici(R);
        var panikTesti = R.Next(2) == 0 ? "HGB" : "PLT";
        var simdi = DateTime.Now;
        var gozlemler = Testler.Select(t =>
        {
            var (ham, deger, bayrak, _) = uretici.Uret(t, is_.Senaryo, t.Kod == panikTesti);
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            return new Hl7Gozlem(t.Kod, t.Ad, "99HEM", ham, deger, t.Birim, $"{t.RefAlt.ToString(inv)}-{t.RefUst.ToString(inv)}", bayrak, "F");
        }).ToList();

        var kontrol = $"{Ayar.Kod}-{Interlocked.Increment(ref _kontrolNo):D6}";
        var mesaj = Hl7Mesajlari.Oru(Ayar.Kod, kontrol, is_.Barkod, simdi, gozlemler);
        var cerceve = Mllp.Cercevele(mesaj);
        if (R.NextDouble() < Ariza.KopmaOrani) cerceve = KopmaUygula(cerceve);

        await akis.WriteAsync(cerceve, ct);
        await akis.FlushAsync(ct);
        Yaz("→", Kontrol.Gorunur(System.Text.Encoding.UTF8.GetString(cerceve)));

        using var zaman = CancellationTokenSource.CreateLinkedTokenSource(ct);
        zaman.CancelAfter(TimeSpan.FromSeconds(10));
        string? ack;
        try { ack = await Mllp.OkuAsync(akis, zaman.Token); }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { throw new TimeoutException("ACK gelmedi."); }
        if (ack is null) throw new IOException("LBYS bağlantıyı kapattı.");
        Yaz("←", Kontrol.Gorunur(ack));

        var msa = Hl7Mesaj.Coz(ack).Segment("MSA");
        var kod = msa?[1];
        if (kod == "AA") Yaz("•", $"{is_.Barkod}: hemogram sonucu kabul edildi");
        else if (kod == "AR") throw new IOException($"LBYS mesajı reddetti (AR): {msa?[3]}"); // tekrar denenir
        else Yaz("!", $"{is_.Barkod}: LBYS hata bildirdi ({kod}): {msa?[3]} — tekrar gönderilmeyecek");
    }
}
