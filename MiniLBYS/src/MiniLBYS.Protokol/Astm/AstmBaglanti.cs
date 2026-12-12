namespace MiniLBYS.Protokol.Astm;

public class AstmProtokolHatasi(string mesaj) : Exception(mesaj);

/// <summary>
/// ASTM E1381 aktarım katmanı: bir mesajı (kayıt listesini) el sıkışmalı olarak gönderir / alır.
/// Gönderen: ENQ → (ACK) → çerçeveler, her biri için ACK beklenir; NAK gelirse aynı çerçeve en fazla 6 kez tekrarlanır → EOT.
/// Alan: ENQ'ya ACK; her çerçevenin sağlama toplamını ve numarasını doğrular, ACK/NAK döner; EOT'de mesaj tamamdır.
/// Akış (stream) üzerinden çalışır; TCP soketi de, testte bellek içi bağlantı da olabilir.
/// </summary>
public sealed class AstmBaglanti(Stream akis)
{
    public const int MaxDeneme = 6;

    /// <summary>Gönderici ACK bekleme süresi (standart: 15 sn).</summary>
    public TimeSpan CevapZamanAsimi { get; init; } = TimeSpan.FromSeconds(15);
    /// <summary>Alıcının bir sonraki çerçeveyi bekleme süresi (standart: 30 sn).</summary>
    public TimeSpan CerceveZamanAsimi { get; init; } = TimeSpan.FromSeconds(30);

    /// <summary>Hat üzerindeki her şey için kayıt kancası: (yön "→"/"←", okunur metin).</summary>
    public Action<string, string>? Gozlemci { get; init; }

    /// <summary>
    /// Hata enjeksiyonu (simülatör için): (deneme no, çerçeve) → gönderilecek baytlar.
    /// Örn. ilk denemede bir baytı bozup alıcının NAK dönmesini ve yeniden gönderimi göstermek.
    /// </summary>
    public Func<int, byte[], byte[]>? CerceveFiltresi { get; init; }

    private readonly byte[] _tek = new byte[1];

    // ---------------- Gönderme ----------------

    public async Task GonderAsync(IReadOnlyList<string> kayitlar, CancellationToken ct = default)
    {
        await YazAsync([Kontrol.ENQ], ct);
        var cevap = await CevapBekleAsync(ct);
        if (cevap != Kontrol.ACK)
            throw new AstmProtokolHatasi(cevap == Kontrol.NAK ? "Karşı taraf hattı vermedi (ENQ'ya NAK)." : "ENQ'ya beklenmeyen cevap.");

        foreach (var cerceve in AstmCerceve.Cercevele(kayitlar))
        {
            var gonderildi = false;
            for (var deneme = 1; deneme <= MaxDeneme && !gonderildi; deneme++)
            {
                await YazAsync(CerceveFiltresi?.Invoke(deneme, cerceve) ?? cerceve, ct);
                var c = await CevapBekleAsync(ct);
                if (c == Kontrol.ACK) gonderildi = true;
                else if (c == Kontrol.EOT) gonderildi = true; // alıcı kesme isteği: bu çerçeve kabul edildi sayılır
                else if (c != Kontrol.NAK) throw new AstmProtokolHatasi("Çerçeveye beklenmeyen cevap.");
            }
            if (!gonderildi)
            {
                await YazAsync([Kontrol.EOT], ct);
                throw new AstmProtokolHatasi($"Çerçeve {MaxDeneme} denemede kabul edilmedi; aktarım iptal edildi.");
            }
        }
        await YazAsync([Kontrol.EOT], ct);
    }

    private async Task<byte> CevapBekleAsync(CancellationToken ct)
    {
        using var zaman = CancellationTokenSource.CreateLinkedTokenSource(ct);
        zaman.CancelAfter(CevapZamanAsimi);
        try
        {
            while (true)
            {
                var b = await BaytOkuAsync(zaman.Token) ?? throw new AstmProtokolHatasi("Bağlantı kapandı.");
                if (b is Kontrol.ACK or Kontrol.NAK or Kontrol.EOT)
                {
                    Gozlemci?.Invoke("←", Kontrol.Gorunur([b]));
                    return b;
                }
            }
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new AstmProtokolHatasi("Karşı taraf zamanında cevap vermedi.");
        }
    }

    // ---------------- Alma ----------------

    /// <summary>Bir sonraki mesajı alır. Bağlantı kapanırsa null döner.</summary>
    public async Task<IReadOnlyList<string>?> AlAsync(CancellationToken ct = default)
    {
        // Boşta bekleme: ENQ gelene kadar diğer baytlar yok sayılır.
        while (true)
        {
            var b = await BaytOkuAsync(ct);
            if (b is null) return null;
            if (b == Kontrol.ENQ) { Gozlemci?.Invoke("←", "<ENQ>"); break; }
        }
        await YazAsync([Kontrol.ACK], ct);

        var kayitlar = new List<string>();
        var tampon = new System.Text.StringBuilder();
        var beklenenFn = 1;
        using var zaman = CancellationTokenSource.CreateLinkedTokenSource(ct);
        try
        {
            while (true)
            {
                zaman.CancelAfter(CerceveZamanAsimi);
                var b = await BaytOkuAsync(zaman.Token) ?? throw new AstmProtokolHatasi("Aktarım sırasında bağlantı kapandı.");
                if (b == Kontrol.EOT)
                {
                    Gozlemci?.Invoke("←", "<EOT>");
                    return kayitlar;
                }
                if (b != Kontrol.STX) continue;

                var ham = await CerceveOkuAsync(zaman.Token);
                Gozlemci?.Invoke("←", Kontrol.Gorunur(ham));
                var c = AstmCerceve.Coz(ham);
                if (!c.Gecerli)
                {
                    Gozlemci?.Invoke("!", c.Hata!);
                    await YazAsync([Kontrol.NAK], ct);
                    continue;
                }
                if (c.Numara == (beklenenFn + 7) % 8)
                {
                    // Bir önceki çerçevenin tekrarı (bizim ACK'imiz kaybolmuş): onayla, ekleme.
                    await YazAsync([Kontrol.ACK], ct);
                    continue;
                }
                if (c.Numara != beklenenFn)
                {
                    Gozlemci?.Invoke("!", $"Çerçeve numarası {c.Numara}, beklenen {beklenenFn}.");
                    await YazAsync([Kontrol.NAK], ct);
                    continue;
                }

                tampon.Append(c.Metin);
                beklenenFn = (beklenenFn + 1) % 8;
                if (c.Son)
                {
                    kayitlar.AddRange(tampon.ToString().Split('\r', StringSplitOptions.RemoveEmptyEntries));
                    tampon.Clear();
                }
                await YazAsync([Kontrol.ACK], ct);
            }
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new AstmProtokolHatasi("Çerçeve beklenirken zaman aşımı (30 sn); mesaj yarım kaldı.");
        }
    }

    /// <summary>STX okunduktan sonra LF'ye kadar okur; dönen dizi STX dahil tam çerçevedir.</summary>
    private async Task<byte[]> CerceveOkuAsync(CancellationToken ct)
    {
        var liste = new List<byte>(256) { Kontrol.STX };
        while (liste.Count < AstmCerceve.MaxMetin + 16)
        {
            var b = await BaytOkuAsync(ct) ?? throw new AstmProtokolHatasi("Çerçeve ortasında bağlantı kapandı.");
            liste.Add(b);
            if (b == Kontrol.LF) break;
        }
        return [.. liste];
    }

    // ---------------- Alt düzey ----------------

    private async Task<byte?> BaytOkuAsync(CancellationToken ct)
    {
        var n = await akis.ReadAsync(_tek.AsMemory(0, 1), ct);
        return n == 0 ? null : _tek[0];
    }

    private async Task YazAsync(byte[] b, CancellationToken ct)
    {
        await akis.WriteAsync(b, ct);
        await akis.FlushAsync(ct);
        Gozlemci?.Invoke("→", Kontrol.Gorunur(b));
    }
}
