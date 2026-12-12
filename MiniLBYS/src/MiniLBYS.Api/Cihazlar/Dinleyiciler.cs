using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using Microsoft.EntityFrameworkCore;
using MiniLBYS.Api.Alan;
using MiniLBYS.Api.Veri;
using MiniLBYS.Protokol.Astm;
using MiniLBYS.Protokol.Hl7;

namespace MiniLBYS.Api.Cihazlar;

public sealed record HatSatiri(long No, DateTime Zaman, string Cihaz, string Yon, string Metin);

/// <summary>
/// Cihaz hatlarının canlı durumu ve son 2000 satırlık hat günlüğü (bellekte).
/// Ekrandaki "cihaz monitörü" buradan beslenir; kalıcı kayıt CihazMesaji tablosundadır.
/// </summary>
public sealed class CihazHatlari
{
    private long _no;
    private readonly ConcurrentQueue<HatSatiri> _gunluk = new();
    private readonly ConcurrentDictionary<string, HatDurumu> _durum = new();

    public sealed class HatDurumu
    {
        public bool Dinliyor { get; set; }
        public string? BagliIstemci { get; set; }
        public DateTime? SonMesaj { get; set; }
        public int MesajSayisi { get; set; }
        public int HataSayisi { get; set; }
        public string? SonHata { get; set; }
    }

    public HatDurumu Durum(string cihaz) => _durum.GetOrAdd(cihaz, _ => new HatDurumu());

    public void Yaz(string cihaz, string yon, string metin)
    {
        _gunluk.Enqueue(new HatSatiri(Interlocked.Increment(ref _no), DateTime.Now, cihaz, yon, metin));
        while (_gunluk.Count > 2000) _gunluk.TryDequeue(out _);
    }

    public IEnumerable<HatSatiri> Gunluk(long sonra, string? cihaz) =>
        _gunluk.Where(x => x.No > sonra && (cihaz is null || x.Cihaz == cihaz));
}

/// <summary>Bir cihaz portunu dinleyen temel servis: bağlantı kabulü, durum, hata yönetimi.</summary>
public abstract class CihazDinleyici(Cihaz cihaz, IServiceScopeFactory kapsam, CihazHatlari hatlar, ILogger log) : BackgroundService
{
    protected Cihaz Cihaz => cihaz;
    protected CihazHatlari.HatDurumu Durum => hatlar.Durum(cihaz.Kod);
    protected void Yaz(string yon, string metin) => hatlar.Yaz(cihaz.Kod, yon, metin);

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        var dinleyici = new TcpListener(IPAddress.Any, cihaz.Port);
        try
        {
            dinleyici.Start();
        }
        catch (SocketException ex)
        {
            Durum.SonHata = $"Port {cihaz.Port} açılamadı: {ex.Message}";
            log.LogError(ex, "{Cihaz} portu açılamadı", cihaz.Kod);
            return;
        }
        Durum.Dinliyor = true;
        log.LogInformation("{Cihaz} ({Protokol}) {Port} portunu dinliyor", cihaz.Kod, cihaz.Protokol, cihaz.Port);
        try
        {
            while (!ct.IsCancellationRequested)
            {
                var istemci = await dinleyici.AcceptTcpClientAsync(ct);
                _ = Task.Run(() => IstemciAsync(istemci, ct), ct);
            }
        }
        catch (OperationCanceledException) { }
        finally
        {
            dinleyici.Stop();
            Durum.Dinliyor = false;
        }
    }

    private async Task IstemciAsync(TcpClient istemci, CancellationToken ct)
    {
        var adres = istemci.Client.RemoteEndPoint?.ToString();
        Durum.BagliIstemci = adres;
        Yaz("•", $"Cihaz bağlandı: {adres}");
        try
        {
            using (istemci)
                await OturumAsync(istemci.GetStream(), ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { }
        catch (Exception ex) when (ex is IOException or SocketException or AstmProtokolHatasi or ObjectDisposedException)
        {
            // Yarım kalan mesaj: hiçbir şey kaydedilmedi (sonuçlar mesaj bütün gelince tek transaction'da yazılır).
            HataKaydet(ex.Message);
        }
        finally
        {
            if (Durum.BagliIstemci == adres) Durum.BagliIstemci = null;
            Yaz("•", $"Bağlantı kapandı: {adres}");
        }
    }

    protected void HataKaydet(string hata)
    {
        Durum.HataSayisi++;
        Durum.SonHata = hata;
        Yaz("!", hata);
    }

    protected abstract Task OturumAsync(NetworkStream akis, CancellationToken ct);

    protected async Task<T> KapsamdaAsync<T>(Func<CihazIsleyici, Task<T>> is_)
    {
        await using var s = kapsam.CreateAsyncScope();
        return await is_(s.ServiceProvider.GetRequiredService<CihazIsleyici>());
    }

    /// <summary>Ham mesajı ayrı bir kapsamda kalıcı günlüğe yazar (iş transaction'ı başarısız olsa da iz kalsın).</summary>
    protected async Task MesajGunlukleAsync(string yon, string tur, string? barkod, string ham, bool basarili = true, string? hata = null)
    {
        try
        {
            await KapsamdaAsync(async i => { await i.MesajKaydetAsync(cihaz.Kod, yon, tur, barkod, ham, basarili, hata); return 0; });
        }
        catch (Exception ex)
        {
            log.LogError(ex, "Cihaz mesajı günlüğe yazılamadı");
        }
    }
}

/// <summary>ASTM E1381/E1394 cihazı: sorgu (Q) gelirse iş listesiyle cevap verir, sonuç (R) gelirse kaydeder.</summary>
public sealed class AstmDinleyici(Cihaz cihaz, IServiceScopeFactory kapsam, CihazHatlari hatlar, ILogger<AstmDinleyici> log)
    : CihazDinleyici(cihaz, kapsam, hatlar, log)
{
    protected override async Task OturumAsync(NetworkStream akis, CancellationToken ct)
    {
        var hat = new AstmBaglanti(akis) { Gozlemci = Yaz };
        while (!ct.IsCancellationRequested)
        {
            var kayitlar = await hat.AlAsync(ct);
            if (kayitlar is null) return;
            if (kayitlar.Count == 0) continue;

            Durum.SonMesaj = DateTime.Now;
            Durum.MesajSayisi++;
            var ham = string.Join('\n', kayitlar);
            var mesaj = AstmMesajlari.Yorumla(kayitlar);

            foreach (var barkod in mesaj.SorguBarkodlari)
            {
                await MesajGunlukleAsync("Gelen", "Sorgu", barkod, ham);
                var siparis = await KapsamdaAsync(i => i.SiparisHazirlaAsync(Cihaz.Kod, barkod, ct));
                var cevap = AstmMesajlari.SiparisCevabi("MINILBYS", siparis, DateTime.Now);
                Yaz("•", siparis.TestKodlari.Count > 0
                    ? $"{barkod} için iş listesi: {string.Join(", ", siparis.TestKodlari)}"
                    : $"{barkod}: bu cihazda çalışılacak istem yok");
                await hat.GonderAsync(cevap, ct);
                await MesajGunlukleAsync("Giden", "Siparis", barkod, string.Join('\n', cevap));
            }

            if (mesaj.Sonuclar.Count > 0)
            {
                var barkod = mesaj.Sonuclar[0].Barkod;
                try
                {
                    var rapor = await KapsamdaAsync(i => i.SonuclariKaydetAsync(Cihaz.Kod, mesaj.Sonuclar.Select(s =>
                        new GelenSonuc(s.Barkod, s.TestKodu, s.HamDeger, s.Deger, s.Bayrak, s.CihazNotu, s.Zaman)).ToList(), ct));
                    Yaz("•", $"{barkod}: {rapor.Kaydedilen} sonuç kaydedildi, {rapor.OtomatikOnaylanan} otomatik onay, {rapor.Panik} panik");
                    foreach (var u in rapor.Uyarilar) Yaz("!", u);
                    await MesajGunlukleAsync("Gelen", "Sonuc", barkod, ham, rapor.Kaydedilen > 0, rapor.Uyarilar.Count > 0 ? string.Join(" | ", rapor.Uyarilar) : null);
                }
                catch (Exception ex) when (ex is DbUpdateException or InvalidOperationException)
                {
                    HataKaydet($"{barkod}: sonuçlar kaydedilemedi: {ex.GetBaseException().Message}");
                    await MesajGunlukleAsync("Gelen", "Sonuc", barkod, ham, false, ex.GetBaseException().Message);
                }
            }
        }
    }
}

/// <summary>
/// HL7 v2 / MLLP cihazı: ORU^R01 alır, kaydeder, ACK döner.
/// AA: kabul. AE: içerik hatası (barkod yok vb.) — cihaz tekrar göndermemeli. AR: geçici sorun (veritabanı) — cihaz tekrar dener.
/// </summary>
public sealed class Hl7Dinleyici(Cihaz cihaz, IServiceScopeFactory kapsam, CihazHatlari hatlar, ILogger<Hl7Dinleyici> log)
    : CihazDinleyici(cihaz, kapsam, hatlar, log)
{
    private int _ackNo;

    protected override async Task OturumAsync(NetworkStream akis, CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            var metin = await Mllp.OkuAsync(akis, ct);
            if (metin is null) return;
            Yaz("←", Kontrol.Gorunur(metin));
            Durum.SonMesaj = DateTime.Now;
            Durum.MesajSayisi++;

            Hl7Mesaj mesaj;
            try { mesaj = Hl7Mesaj.Coz(metin); }
            catch (FormatException ex)
            {
                HataKaydet($"Çözümlenemeyen HL7: {ex.Message}");
                await MesajGunlukleAsync("Gelen", "Sonuc", null, metin, false, ex.Message);
                continue; // MSH yoksa ACK bile üretilemez
            }

            string kod, aciklama;
            string? barkod = null;
            try
            {
                var oru = Hl7Mesajlari.OruYorumla(mesaj);
                barkod = oru.Barkod;
                var rapor = await KapsamdaAsync(i => i.SonuclariKaydetAsync(Cihaz.Kod, oru.Gozlemler.Select(g =>
                    new GelenSonuc(oru.Barkod, g.TestKodu, g.HamDeger, g.Deger, g.Bayrak, null, oru.GozlemZamani)).ToList(), ct));
                (kod, aciklama) = rapor.BarkodBulunamadi ? ("AE", $"Barkod bulunamadi: {oru.Barkod}") : ("AA", "");
                Yaz("•", $"{oru.Barkod}: {rapor.Kaydedilen} sonuç kaydedildi, {rapor.OtomatikOnaylanan} otomatik onay, {rapor.Panik} panik");
                foreach (var u in rapor.Uyarilar.Where(u => !u.Contains("istenmemiş"))) Yaz("!", u);
                await MesajGunlukleAsync("Gelen", "Sonuc", barkod, metin, kod == "AA", rapor.Uyarilar.Count > 0 ? string.Join(" | ", rapor.Uyarilar) : null);
            }
            catch (FormatException ex)
            {
                (kod, aciklama) = ("AE", ex.Message);
                HataKaydet(ex.Message);
                await MesajGunlukleAsync("Gelen", "Sonuc", barkod, metin, false, ex.Message);
            }
            catch (Exception ex) when (ex is DbUpdateException or InvalidOperationException)
            {
                (kod, aciklama) = ("AR", "Gecici hata, tekrar gonderin");
                HataKaydet($"{barkod}: kaydedilemedi: {ex.GetBaseException().Message}");
                await MesajGunlukleAsync("Gelen", "Sonuc", barkod, metin, false, ex.GetBaseException().Message);
            }

            var ack = Hl7Mesajlari.Ack(mesaj, kod, aciklama, $"ACK{Interlocked.Increment(ref _ackNo):D6}", DateTime.Now);
            await Mllp.YazAsync(akis, ack, ct);
            Yaz("→", Kontrol.Gorunur(ack));
        }
    }
}

/// <summary>Veritabanındaki aktif cihazlar için dinleyicileri başlatır.</summary>
public sealed class DinleyiciYoneticisi(IServiceProvider sp, IServiceScopeFactory kapsam, ILogger<DinleyiciYoneticisi> log) : IHostedService
{
    private readonly List<CihazDinleyici> _dinleyiciler = [];

    public async Task StartAsync(CancellationToken ct)
    {
        List<Cihaz> cihazlar;
        await using (var s = kapsam.CreateAsyncScope())
            cihazlar = await s.ServiceProvider.GetRequiredService<LbysDbContext>().Cihazlar.AsNoTracking().Where(c => c.Aktif).ToListAsync(ct);

        foreach (var c in cihazlar)
        {
            CihazDinleyici d = c.Protokol == "HL7"
                ? ActivatorUtilities.CreateInstance<Hl7Dinleyici>(sp, c)
                : ActivatorUtilities.CreateInstance<AstmDinleyici>(sp, c);
            _dinleyiciler.Add(d);
            await d.StartAsync(ct);
        }
        log.LogInformation("{Sayi} cihaz dinleyicisi başlatıldı", _dinleyiciler.Count);
    }

    public Task StopAsync(CancellationToken ct) => Task.WhenAll(_dinleyiciler.Select(d => d.StopAsync(ct)));
}
