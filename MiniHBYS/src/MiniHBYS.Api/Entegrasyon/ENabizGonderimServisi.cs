using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using MiniHBYS.Api.Veri;

namespace MiniHBYS.Api.Entegrasyon;

/// <summary>
/// Outbox kuyruğunu işleyen arka plan servisi. Zamanı gelen paketleri e-Nabız'a gönderir:
///  - Başarılı           → Gonderildi (+ SYS takip no)
///  - Geçici hata         → TekrarDenenecek, bekleme süresi her denemede ikiye katlanır (exponential backoff)
///  - Kalıcı hata / limit → Basarisiz (elle düzeltip yeniden kuyruğa almak gerekir)
/// Not: Tek API örneği varsayılmıştır. Birden fazla örnekte paketleri "kiralamak" için
/// UPDLOCK/READPAST ya da bir kilit kolonu gerekir (README'de anlatıldı).
/// </summary>
public sealed class ENabizGonderimServisi(
    IServiceScopeFactory scopeFabrikasi,
    IOptions<ENabizAyarlari> ayarlar,
    ILogger<ENabizGonderimServisi> log) : BackgroundService
{
    public const int PartiBoyutu = 20;
    private static readonly TimeSpan IlkBekleme = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan MaxBekleme = TimeSpan.FromMinutes(5);

    public static TimeSpan BeklemeSuresi(int denemeSayisi)
    {
        var us = Math.Min(denemeSayisi - 1, 10);
        var sure = TimeSpan.FromTicks(IlkBekleme.Ticks * (1L << Math.Max(0, us)));
        return sure > MaxBekleme ? MaxBekleme : sure;
    }

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        var aralik = TimeSpan.FromSeconds(ayarlar.Value.YoklamaAraligiSn);
        while (!ct.IsCancellationRequested)
        {
            var islenen = 0;
            try
            {
                islenen = await BirPartiIsleAsync(ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                log.LogError(ex, "e-Nabız kuyruğu işlenirken beklenmeyen hata");
            }

            // Parti doluysa hemen devam et, kuyruk boşsa yoklama aralığı kadar bekle.
            try { await Task.Delay(islenen >= PartiBoyutu ? TimeSpan.FromMilliseconds(100) : aralik, ct); }
            catch (OperationCanceledException) { break; }
        }
    }

    public async Task<int> BirPartiIsleAsync(CancellationToken ct)
    {
        await using var scope = scopeFabrikasi.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<HbysDbContext>();
        var istemci = scope.ServiceProvider.GetRequiredService<IENabizIstemcisi>();

        var simdi = DateTime.Now;
        var paketler = await db.ENabizPaketleri
            .Where(p => (p.Durum == PaketDurumu.Bekliyor || p.Durum == PaketDurumu.TekrarDenenecek)
                        && p.SonrakiDenemeZamani <= simdi)
            .OrderBy(p => p.Id)
            .Take(PartiBoyutu)
            .ToListAsync(ct);

        foreach (var p in paketler)
        {
            var sonuc = await istemci.PaketGonderAsync(p.PaketKodu, p.Icerik, ct);
            p.DenemeSayisi++;

            if (sonuc.Basarili)
            {
                p.Durum = PaketDurumu.Gonderildi;
                p.SysTakipNo = sonuc.TakipNo;
                p.GonderimZamani = DateTime.Now;
                p.SonHata = null;
            }
            else if (!sonuc.GeciciHata || p.DenemeSayisi >= ayarlar.Value.MaxDeneme)
            {
                p.Durum = PaketDurumu.Basarisiz;
                p.SonHata = $"[{sonuc.Kod}] {sonuc.Mesaj}";
                log.LogWarning("e-Nabız paketi {Id} ({Kod}) başarısız: {Hata}", p.Id, p.PaketKodu, p.SonHata);
            }
            else
            {
                p.Durum = PaketDurumu.TekrarDenenecek;
                p.SonHata = $"[{sonuc.Kod}] {sonuc.Mesaj}";
                p.SonrakiDenemeZamani = DateTime.Now + BeklemeSuresi(p.DenemeSayisi);
            }

            // Her paketten sonra kaydet: servis yarıda kesilirse gönderilmiş paket tekrar gönderilmesin.
            await db.SaveChangesAsync(ct);
        }

        return paketler.Count;
    }
}
