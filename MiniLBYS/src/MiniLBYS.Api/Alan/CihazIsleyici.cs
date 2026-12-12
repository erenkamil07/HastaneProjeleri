using Microsoft.EntityFrameworkCore;
using MiniLBYS.Api.Veri;
using MiniLBYS.Protokol.Astm;

namespace MiniLBYS.Api.Alan;

/// <summary>Cihazdan gelen bir sonuç satırı (protokolden bağımsız).</summary>
public sealed record GelenSonuc(string Barkod, string CihazTestKodu, string HamDeger, decimal? Deger,
    string CihazBayragi, string? CihazNotu, DateTime? OlcumZamani);

public sealed record IslemeRaporu(int Kaydedilen, int OtomatikOnaylanan, int Panik, IReadOnlyList<string> Uyarilar)
{
    public bool BarkodBulunamadi { get; init; }
}

/// <summary>
/// Cihaz mesajlarının veritabanı tarafı: sorguya iş listesi üretmek ve gelen sonuçları kaydetmek.
/// Bir mesajın tüm sonuçları tek transaction'da yazılır: yarım mesaj yarım kayıt bırakmaz.
/// </summary>
public sealed class CihazIsleyici(LbysDbContext db, TimeProvider saat, ILogger<CihazIsleyici> log)
{
    private DateTime Simdi => saat.GetLocalNow().DateTime;

    /// <summary>
    /// Host query cevabı: barkoddaki, bu cihazda çalışılabilen ve sonucu beklenen tetkiklerin cihaz kodları.
    /// Tetkikler "CihazaGonderildi" olur, numune "Cihazda".
    /// </summary>
    public async Task<AstmSiparis> SiparisHazirlaAsync(string cihazKodu, string barkod, CancellationToken ct)
    {
        var numune = await db.Numuneler.Include(n => n.Hasta).Include(n => n.Tetkikler)
            .FirstOrDefaultAsync(n => n.Barkod == barkod, ct);
        if (numune is null || numune.Durum == NumuneDurumu.Red)
            return new AstmSiparis(barkod, [], "", null);

        var eslesmeler = await db.Eslesmeler.Where(e => e.CihazKodu == cihazKodu).ToDictionaryAsync(e => e.LoincKodu, ct);
        var calisilacak = numune.Tetkikler
            .Where(t => t.Durum is TetkikDurumu.Istendi or TetkikDurumu.CihazaGonderildi or TetkikDurumu.TekrarIstendi)
            .Where(t => eslesmeler.ContainsKey(t.LoincKodu))
            .ToList();

        foreach (var t in calisilacak) t.Durum = TetkikDurumu.CihazaGonderildi;
        if (calisilacak.Count > 0 && numune.Durum == NumuneDurumu.Kabul) numune.Durum = NumuneDurumu.Cihazda;
        await db.SaveChangesAsync(ct);

        var h = numune.Hasta!;
        return new AstmSiparis(barkod, calisilacak.Select(t => eslesmeler[t.LoincKodu].CihazTestKodu).ToList(),
            numune.NumuneTipi.ToString(),
            new AstmHasta(h.Id.ToString(), h.Soyad, h.Ad, h.DogumTarihi, h.Cinsiyet == Cinsiyet.Erkek ? 'M' : 'F'));
    }

    public async Task<IslemeRaporu> SonuclariKaydetAsync(string cihazKodu, IReadOnlyList<GelenSonuc> sonuclar, CancellationToken ct)
    {
        var uyarilar = new List<string>();
        if (sonuclar.Count == 0) return new IslemeRaporu(0, 0, 0, uyarilar);

        var eslesmeler = await db.Eslesmeler.Include(e => e.Test).Where(e => e.CihazKodu == cihazKodu)
            .ToDictionaryAsync(e => e.CihazTestKodu, StringComparer.OrdinalIgnoreCase, ct);

        int kaydedilen = 0, otomatik = 0, panik = 0;
        var barkodYok = false;
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        foreach (var grup in sonuclar.GroupBy(s => s.Barkod))
        {
            var numune = await db.Numuneler.Include(n => n.Tetkikler).ThenInclude(t => t.Sonuclar.Where(s => s.Aktif))
                .FirstOrDefaultAsync(n => n.Barkod == grup.Key, ct);
            if (numune is null)
            {
                uyarilar.Add($"Barkod bulunamadı: {grup.Key}");
                barkodYok = true;
                continue;
            }
            if (numune.Durum == NumuneDurumu.Red)
            {
                uyarilar.Add($"{grup.Key} reddedilmiş numune; sonuçlar alınmadı.");
                continue;
            }

            foreach (var g in grup)
            {
                if (!eslesmeler.TryGetValue(g.CihazTestKodu, out var es))
                {
                    uyarilar.Add($"Eşleştirilmemiş cihaz test kodu: {g.CihazTestKodu}");
                    continue;
                }
                var tetkik = numune.Tetkikler.FirstOrDefault(t => t.LoincKodu == es.LoincKodu);
                if (tetkik is null)
                {
                    // Hemogram gibi panel cihazları istenmeyen parametreleri de gönderir; bunlar kaydedilmez.
                    uyarilar.Add($"{grup.Key}: {es.Test!.KisaAd} istenmemiş, sonuç atlandı.");
                    continue;
                }
                if (tetkik.Durum == TetkikDurumu.Onaylandi)
                {
                    uyarilar.Add($"{grup.Key}: {es.Test!.KisaAd} zaten onaylı; yeni sonuç alınmadı.");
                    continue;
                }

                // Birim dönüşümü: cihaz birimi × çarpan = LBYS birimi.
                var deger = g.Deger is { } d ? Math.Round(d * es.Carpan, es.Test!.Ondalik) : (decimal?)null;
                var olcum = g.OlcumZamani ?? Simdi;
                var onceki = await OncekiOnayliSonucAsync(numune.HastaId, es.LoincKodu, numune.Id, ct);
                var dg = SonucDegerlendirici.Degerlendir(es.Test!, deger, g.CihazBayragi, g.CihazNotu, onceki, olcum);

                foreach (var eski in tetkik.Sonuclar.Where(s => s.Aktif)) eski.Aktif = false; // tekrar çalışma: eski sonuç iz olarak kalır
                await db.SaveChangesAsync(ct); // filtreli benzersiz indeks: yeni aktif sonuçtan önce eskisi pasif olmalı

                var sonuc = new Sonuc
                {
                    TetkikId = tetkik.Id, CihazKodu = cihazKodu, HamDeger = g.HamDeger, Deger = deger,
                    CihazBayragi = g.CihazBayragi, CihazNotu = g.CihazNotu, OlcumZamani = olcum, AlinmaZamani = Simdi,
                    Bayrak = dg.Bayrak, Panik = dg.Panik, OncekiDeger = dg.OncekiDeger, DeltaYuzde = dg.DeltaYuzde,
                    DeltaAsildi = dg.DeltaAsildi, OtomatikOnaylandi = dg.OtomatikOnay,
                    OnayEngelleri = dg.Engeller.Count > 0 ? string.Join("; ", dg.Engeller) : null,
                };
                if (dg.OtomatikOnay)
                {
                    sonuc.TeknikOnaylayan = "OTOMATIK";
                    sonuc.TeknikOnayZamani = Simdi;
                    otomatik++;
                }
                tetkik.Sonuclar.Add(sonuc);
                tetkik.Durum = dg.OtomatikOnay ? TetkikDurumu.TeknikOnayli : TetkikDurumu.SonucGeldi;
                if (dg.Panik) panik++;
                kaydedilen++;
            }

            if (numune.Tetkikler.All(t => t.Durum is TetkikDurumu.SonucGeldi or TetkikDurumu.TeknikOnayli or TetkikDurumu.Onaylandi))
                numune.Durum = NumuneDurumu.Sonuclandi;
            else if (numune.Durum == NumuneDurumu.Kabul)
                numune.Durum = NumuneDurumu.Cihazda;
        }

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        if (uyarilar.Count > 0) log.LogWarning("{Cihaz}: {Uyarilar}", cihazKodu, string.Join(" | ", uyarilar));
        return new IslemeRaporu(kaydedilen, otomatik, panik, uyarilar) { BarkodBulunamadi = barkodYok && kaydedilen == 0 };
    }

    private Task<OncekiSonuc?> OncekiOnayliSonucAsync(int hastaId, string loinc, int haricNumuneId, CancellationToken ct) =>
        db.Sonuclar.AsNoTracking()
            .Where(s => s.Aktif && s.UzmanOnayZamani != null && s.Deger != null
                        && s.Tetkik!.LoincKodu == loinc && s.Tetkik.Numune!.HastaId == hastaId && s.Tetkik.NumuneId != haricNumuneId)
            .OrderByDescending(s => s.OlcumZamani)
            .Select(s => new OncekiSonuc(s.Deger!.Value, s.OlcumZamani))
            .FirstOrDefaultAsync(ct);

    public async Task MesajKaydetAsync(string cihaz, string yon, string tur, string? barkod, string ham, bool basarili = true, string? hata = null)
    {
        db.CihazMesajlari.Add(new CihazMesaji
        {
            CihazKodu = cihaz, Zaman = Simdi, Yon = yon, Tur = tur, Barkod = barkod, Ham = ham, Basarili = basarili,
            Hata = hata is { Length: > 300 } ? hata[..300] : hata,
        });
        await db.SaveChangesAsync();
    }
}
