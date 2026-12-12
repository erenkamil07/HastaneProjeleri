using System.Security.Claims;
using Dapper;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using MiniLBYS.Api.Cihazlar;
using MiniLBYS.Api.Guvenlik;
using MiniLBYS.Api.Veri;

namespace MiniLBYS.Api.Uclar;

public record NumuneKabulIstegi(int HastaId, List<string> LoincKodlari, Oncelik Oncelik, string IsteyenBirim);
public record RedIstegi(string Neden);
public record PanikBildirimIstegi(string BildirilenKisi, string BildirimYolu, bool GeriOkumaYapildi, string? Not);

public static class Uclar
{
    private static IResult Hata(string mesaj, int kod = 400) => Results.Problem(mesaj, statusCode: kod);

    public static void MapLbysUclari(this IEndpointRouteBuilder app)
    {
        // ---------------- Referans ----------------
        app.MapGet("/api/testler", (LbysDbContext db) => db.Testler.AsNoTracking().OrderBy(t => t.Sira).ToListAsync());

        app.MapGet("/api/hastalar", async (LbysDbContext db, string? q) =>
        {
            q = q?.Trim();
            if (string.IsNullOrEmpty(q) || q.Length < 2) return Results.Ok(Array.Empty<object>());
            var sorgu = db.Hastalar.AsNoTracking();
            sorgu = q.All(char.IsAsciiDigit) ? sorgu.Where(h => h.Tckn.StartsWith(q)) : sorgu.Where(h => (h.Ad + " " + h.Soyad).Contains(q));
            return Results.Ok(await sorgu.OrderBy(h => h.Soyad).Take(20).ToListAsync());
        }).RequireAuthorization(Politikalar.NumuneKabul);

        // ---------------- Numune kabul ----------------
        var n = app.MapGroup("/api/numuneler");

        n.MapPost("/", async (NumuneKabulIstegi g, LbysDbContext db, ClaimsPrincipal u, TimeProvider saat, CancellationToken ct) =>
        {
            if (g.LoincKodlari is not { Count: > 0 }) return Hata("En az bir test seçilmeli.");
            if (!await db.Hastalar.AnyAsync(h => h.Id == g.HastaId, ct)) return Hata("Hasta bulunamadı.");
            var testler = await db.Testler.Where(t => g.LoincKodlari.Contains(t.LoincKodu)).ToListAsync(ct);
            if (testler.Count != g.LoincKodlari.Distinct().Count()) return Hata("Tanımsız test kodu var.");

            var simdi = saat.GetLocalNow().DateTime;
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            // Numune tipine göre tüp: serum testleri bir tüpte, hemogram EDTA'lı tüpte. Her tüpe bir barkod.
            var numuneler = new List<Numune>();
            foreach (var grup in testler.GroupBy(t => t.NumuneTipi))
            {
                var sira = await db.Database.GetDbConnection().ExecuteScalarAsync<long>(
                    "SELECT NEXT VALUE FOR lbys.BarkodSirasi", transaction: db.Database.CurrentTransaction?.GetDbTransaction());
                var numune = new Numune
                {
                    Barkod = $"{simdi:yyMMdd}{sira % 100_000:D5}", HastaId = g.HastaId, NumuneTipi = grup.Key, Oncelik = g.Oncelik,
                    IsteyenBirim = string.IsNullOrWhiteSpace(g.IsteyenBirim) ? "Poliklinik" : g.IsteyenBirim.Trim(),
                    IstemZamani = simdi, KabulZamani = simdi, KabulEden = u.Ad(), Durum = NumuneDurumu.Kabul,
                    Tetkikler = grup.Select(t => new Tetkik { LoincKodu = t.LoincKodu, Durum = TetkikDurumu.Istendi }).ToList(),
                };
                db.Numuneler.Add(numune);
                numuneler.Add(numune);
            }
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            var cihazlar = await db.Cihazlar.AsNoTracking().ToListAsync(ct);
            return Results.Ok(numuneler.Select(x => new
            {
                x.Id, x.Barkod, x.NumuneTipi, Tup = x.NumuneTipi == NumuneTipi.Serum ? "Jelli biyokimya tüpü (sarı kapak)" : "EDTA'lı tüp (mor kapak)",
                Cihaz = cihazlar.FirstOrDefault(c => c.NumuneTipi == x.NumuneTipi)?.Kod,
                Testler = x.Tetkikler.Select(t => testler.First(tt => tt.LoincKodu == t.LoincKodu).KisaAd),
            }));
        }).RequireAuthorization(Politikalar.NumuneKabul);

        n.MapGet("/", async (LbysDbContext db, DateOnly? tarih, NumuneDurumu? durum) =>
        {
            var gun = (tarih ?? DateOnly.FromDateTime(DateTime.Today)).ToDateTime(TimeOnly.MinValue);
            var sorgu = db.Numuneler.AsNoTracking().Where(x => x.KabulZamani >= gun && x.KabulZamani < gun.AddDays(1));
            if (durum is not null) sorgu = sorgu.Where(x => x.Durum == durum);
            return await sorgu.OrderBy(x => x.Oncelik == Oncelik.Acil ? 0 : 1).ThenByDescending(x => x.KabulZamani)
                .Select(x => new
                {
                    x.Id, x.Barkod, x.NumuneTipi, x.Oncelik, x.Durum, x.KabulZamani, x.IsteyenBirim,
                    Hasta = x.Hasta!.Ad + " " + x.Hasta.Soyad,
                    TetkikSayisi = x.Tetkikler.Count,
                    SonucSayisi = x.Tetkikler.Count(t => t.Sonuclar.Any(s => s.Aktif)),
                    TeknikOnayBekleyen = x.Tetkikler.Count(t => t.Durum == TetkikDurumu.SonucGeldi),
                    Panik = x.Tetkikler.Any(t => t.Sonuclar.Any(s => s.Aktif && s.Panik)),
                    BildirilmemisPanik = x.Tetkikler.Any(t => t.Sonuclar.Any(s => s.Aktif && s.Panik && s.PanikBildirim == null)),
                })
                .ToListAsync();
        });

        n.MapGet("/{id:int}", async (int id, LbysDbContext db) =>
        {
            var x = await db.Numuneler.AsNoTracking().Include(n => n.Hasta)
                .Include(n => n.Tetkikler).ThenInclude(t => t.Test)
                .Include(n => n.Tetkikler).ThenInclude(t => t.Sonuclar).ThenInclude(s => s.PanikBildirim)
                .FirstOrDefaultAsync(n => n.Id == id);
            if (x is null) return Results.NotFound();
            return Results.Ok(new
            {
                x.Id, x.Barkod, x.NumuneTipi, x.Oncelik, x.Durum, x.KabulZamani, x.KabulEden, x.IsteyenBirim, x.RedNedeni, x.OnayZamani,
                Hasta = new { x.Hasta!.Id, x.Hasta.Tckn, AdSoyad = x.Hasta.Ad + " " + x.Hasta.Soyad, x.Hasta.Cinsiyet, x.Hasta.DogumTarihi },
                Tetkikler = x.Tetkikler.OrderBy(t => t.Test!.Sira).Select(t =>
                {
                    var aktif = t.Sonuclar.FirstOrDefault(s => s.Aktif);
                    return new
                    {
                        t.Id, t.LoincKodu, t.Test!.Ad, t.Test.KisaAd, t.Test.Birim, t.Test.RefAlt, t.Test.RefUst, t.Durum,
                        Sonuc = aktif is null ? null : SonucDto(aktif),
                        Onceki = t.Sonuclar.Where(s => !s.Aktif).OrderByDescending(s => s.AlinmaZamani)
                            .Select(s => new { s.Id, s.HamDeger, s.Deger, s.AlinmaZamani, s.Bayrak }),
                    };
                }),
            });
        });

        n.MapPost("/{id:int}/red", async (int id, RedIstegi g, LbysDbContext db) =>
        {
            var x = await db.Numuneler.FindAsync(id);
            if (x is null) return Results.NotFound();
            if (x.Durum is NumuneDurumu.Onaylandi or NumuneDurumu.Red) return Hata("Onaylanmış veya reddedilmiş numune reddedilemez.");
            if (string.IsNullOrWhiteSpace(g.Neden)) return Hata("Red nedeni zorunlu.");
            x.Durum = NumuneDurumu.Red;
            x.RedNedeni = g.Neden.Trim();
            await db.SaveChangesAsync();
            return Results.NoContent();
        }).RequireAuthorization(Politikalar.NumuneRed);

        // ---------------- Teknik onay / tekrar ----------------
        n.MapPost("/{id:int}/teknik-onay", async (int id, LbysDbContext db, ClaimsPrincipal u, TimeProvider saat) =>
        {
            var sonuclar = await db.Sonuclar.Include(s => s.Tetkik)
                .Where(s => s.Aktif && s.Tetkik!.NumuneId == id && s.Tetkik.Durum == TetkikDurumu.SonucGeldi).ToListAsync();
            var simdi = saat.GetLocalNow().DateTime;
            foreach (var s in sonuclar)
            {
                s.TeknikOnaylayan = u.Ad();
                s.TeknikOnayZamani = simdi;
                s.Tetkik!.Durum = TetkikDurumu.TeknikOnayli;
            }
            await db.SaveChangesAsync();
            return Results.Ok(new { Onaylanan = sonuclar.Count });
        }).RequireAuthorization(Politikalar.TeknikIslem);

        app.MapPost("/api/tetkikler/{id:int}/tekrar", async (int id, LbysDbContext db) =>
        {
            var t = await db.Tetkikler.Include(x => x.Numune).FirstOrDefaultAsync(x => x.Id == id);
            if (t is null) return Results.NotFound();
            if (t.Durum == TetkikDurumu.Onaylandi) return Hata("Onaylanmış tetkik tekrar çalışılamaz.");
            t.Durum = TetkikDurumu.TekrarIstendi;
            t.Numune!.Durum = NumuneDurumu.Cihazda;
            await db.SaveChangesAsync();
            return Results.NoContent();
        }).RequireAuthorization(Politikalar.TeknikIslem);

        // ---------------- Uzman onayı ----------------
        n.MapPost("/{id:int}/uzman-onay", async (int id, LbysDbContext db, ClaimsPrincipal u, TimeProvider saat) =>
        {
            var x = await db.Numuneler.Include(n => n.Tetkikler).ThenInclude(t => t.Test)
                .Include(n => n.Tetkikler).ThenInclude(t => t.Sonuclar.Where(s => s.Aktif)).ThenInclude(s => s.PanikBildirim)
                .FirstOrDefaultAsync(n => n.Id == id);
            if (x is null) return Results.NotFound();
            if (x.Durum == NumuneDurumu.Onaylandi) return Hata("Numune zaten onaylı.");
            if (x.Durum == NumuneDurumu.Red) return Hata("Reddedilmiş numune onaylanamaz.");

            // Onay önkoşulları: her tetkikin teknik onaylı sonucu var, tüm panik değerler bildirilmiş.
            var eksikler = new List<string>();
            foreach (var t in x.Tetkikler)
            {
                var s = t.Sonuclar.FirstOrDefault();
                if (s is null) eksikler.Add($"{t.Test!.KisaAd}: sonuç yok");
                else if (t.Durum != TetkikDurumu.TeknikOnayli) eksikler.Add($"{t.Test!.KisaAd}: teknik onay bekliyor");
                if (s is { Panik: true, PanikBildirim: null }) eksikler.Add($"{t.Test!.KisaAd}: panik değer klinisyene bildirilmedi");
            }
            if (eksikler.Count > 0)
                return Results.Problem(string.Join("; ", eksikler), statusCode: 409, title: "Onaylanamaz");

            var simdi = saat.GetLocalNow().DateTime;
            foreach (var t in x.Tetkikler)
            {
                var s = t.Sonuclar.First();
                s.UzmanOnaylayan = u.Ad();
                s.UzmanOnayZamani = simdi;
                t.Durum = TetkikDurumu.Onaylandi;
            }
            x.Durum = NumuneDurumu.Onaylandi;
            x.OnayZamani = simdi;
            try { await db.SaveChangesAsync(); }
            catch (DbUpdateConcurrencyException) { return Hata("Numune bu sırada değişti (yeni sonuç gelmiş olabilir). Sayfayı yenileyin.", 409); }
            return Results.NoContent();
        }).RequireAuthorization(Politikalar.UzmanOnay);

        // ---------------- Panik değer bildirimi ----------------
        app.MapGet("/api/panik/bekleyen", async (LbysDbContext db, TimeProvider saat) =>
        {
            var simdi = saat.GetLocalNow().DateTime;
            var liste = await db.Sonuclar.AsNoTracking()
                .Where(s => s.Aktif && s.Panik && s.PanikBildirim == null)
                .OrderBy(s => s.AlinmaZamani)
                .Select(s => new
                {
                    s.Id, s.Deger, s.Bayrak, s.AlinmaZamani, NumuneId = s.Tetkik!.NumuneId, s.Tetkik.Numune!.Barkod,
                    Test = s.Tetkik.Test!.Ad, s.Tetkik.Test.Birim, s.Tetkik.Test.PanikAlt, s.Tetkik.Test.PanikUst,
                    Hasta = s.Tetkik.Numune.Hasta!.Ad + " " + s.Tetkik.Numune.Hasta.Soyad, s.Tetkik.Numune.IsteyenBirim,
                })
                .ToListAsync();
            return liste.Select(x => new { x.Id, x.Deger, x.Bayrak, x.AlinmaZamani, x.NumuneId, x.Barkod, x.Test, x.Birim, x.PanikAlt, x.PanikUst,
                x.Hasta, x.IsteyenBirim, BekleyenDakika = (int)(simdi - x.AlinmaZamani).TotalMinutes });
        }).RequireAuthorization(Politikalar.PanikBildirim);

        app.MapPost("/api/sonuclar/{id:long}/panik-bildirim", async (long id, PanikBildirimIstegi g, LbysDbContext db, ClaimsPrincipal u, TimeProvider saat) =>
        {
            var s = await db.Sonuclar.Include(x => x.PanikBildirim).FirstOrDefaultAsync(x => x.Id == id);
            if (s is null) return Results.NotFound();
            if (!s.Panik) return Hata("Bu sonuç panik değer değil.");
            if (s.PanikBildirim is not null) return Hata("Bu panik değer zaten bildirilmiş.");
            if (string.IsNullOrWhiteSpace(g.BildirilenKisi)) return Hata("Bildirilen kişinin adı zorunlu.");
            // Geri okuma (read-back): karşı taraf değeri tekrar etmeden bildirim tamamlanmış sayılmaz.
            if (!g.GeriOkumaYapildi) return Hata("Karşı taraf değeri geri okumadan bildirim kaydedilemez.");
            s.PanikBildirim = new PanikBildirim
            {
                BildirilenKisi = g.BildirilenKisi.Trim(), BildirimYolu = string.IsNullOrWhiteSpace(g.BildirimYolu) ? "Telefon" : g.BildirimYolu,
                GeriOkumaYapildi = true, Not = g.Not?.Trim(), BildirimZamani = saat.GetLocalNow().DateTime, Bildiren = u.Ad(),
            };
            await db.SaveChangesAsync();
            return Results.NoContent();
        }).RequireAuthorization(Politikalar.PanikBildirim);

        // ---------------- Cihazlar ----------------
        var c = app.MapGroup("/api/cihazlar").RequireAuthorization(Politikalar.TeknikIslem);

        c.MapGet("/", async (LbysDbContext db, CihazHatlari hatlar) =>
            (await db.Cihazlar.AsNoTracking().Include(x => x.Eslesmeler).ThenInclude(e => e.Test).ToListAsync())
            .Select(x =>
            {
                var d = hatlar.Durum(x.Kod);
                return new
                {
                    x.Kod, x.Ad, x.Protokol, x.Port, x.NumuneTipi, d.Dinliyor, d.BagliIstemci, d.SonMesaj, d.MesajSayisi, d.HataSayisi, d.SonHata,
                    Eslesmeler = x.Eslesmeler.OrderBy(e => e.Test!.Sira).Select(e => new { e.CihazTestKodu, e.LoincKodu, e.Test!.KisaAd, e.Test.Birim, e.Carpan }),
                };
            }));

        c.MapGet("/hat", (CihazHatlari hatlar, long? sonra, string? cihaz) => hatlar.Gunluk(sonra ?? 0, cihaz));

        c.MapGet("/{kod}/mesajlar", (string kod, LbysDbContext db, int? take) =>
            db.CihazMesajlari.AsNoTracking().Where(m => m.CihazKodu == kod).OrderByDescending(m => m.Id)
                .Take(Math.Clamp(take ?? 50, 1, 200)).ToListAsync());

        // ---------------- Raporlar ----------------
        var r = app.MapGroup("/api/raporlar").RequireAuthorization(Politikalar.UzmanOnay);

        // TAT (turnaround time): kabul→sonuç ve kabul→onay süreleri. Ortalama yanıltıcı olabildiği için medyan ve 90. yüzdelik.
        r.MapGet("/tat", (LbysDbContext db, int? gun) => db.Database.GetDbConnection().QueryAsync(
            "EXEC rapor.sp_TatRaporu @Gun", new { Gun = Math.Clamp(gun ?? 7, 1, 90) }));

        r.MapGet("/ozet", async (LbysDbContext db, int? gun) =>
        {
            using var m = await db.Database.GetDbConnection().QueryMultipleAsync("EXEC rapor.sp_LaboratuvarOzeti @Gun",
                new { Gun = Math.Clamp(gun ?? 7, 1, 90) });
            return new { Genel = await m.ReadSingleAsync(), Gunluk = await m.ReadAsync(), Kurallar = await m.ReadAsync() };
        });
    }

    private static object SonucDto(Sonuc s) => new
    {
        s.Id, s.HamDeger, s.Deger, s.Bayrak, s.Panik, s.CihazKodu, s.CihazBayragi, s.CihazNotu, s.OlcumZamani, s.AlinmaZamani,
        s.OncekiDeger, s.DeltaYuzde, s.DeltaAsildi, s.OtomatikOnaylandi,
        OnayEngelleri = s.OnayEngelleri?.Split("; ") ?? [],
        s.TeknikOnaylayan, s.TeknikOnayZamani, s.UzmanOnaylayan, s.UzmanOnayZamani,
        PanikBildirim = s.PanikBildirim is { } p ? new { p.BildirilenKisi, p.BildirimYolu, p.BildirimZamani, p.Bildiren, p.Not } : null,
    };
}
