using System.Security.Claims;
using DozKalkan.Api.Alan;
using DozKalkan.Api.Guvenlik;
using DozKalkan.Api.Veri;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DozKalkan.Api.Uclar;

public sealed record OrderGuncelleIstegi(int BeklenenSurum, decimal? Doz, string? Yol, bool Iptal, string Neden);
public sealed record IncelemeKapatIstegi(string Karar);

/// <summary>IslemHatasi → ProblemDetails (durum kodu, makine okunur "kod" ve ek veri ile).</summary>
public sealed class IslemHatasiIsleyici(IProblemDetailsService pd) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext ctx, Exception e, CancellationToken ct)
    {
        if (e is not IslemHatasi h) return false;
        ctx.Response.StatusCode = h.Durum;
        var p = new ProblemDetails { Status = h.Durum, Title = "İşlem yapılamadı", Detail = h.Message };
        if (h.Kod is not null) p.Extensions["kod"] = h.Kod;
        if (h.Ek is not null) p.Extensions["ek"] = h.Ek;
        return await pd.TryWriteAsync(new ProblemDetailsContext { HttpContext = ctx, ProblemDetails = p, Exception = e });
    }
}

public static class DozUclari
{
    public static void MapDozUclari(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api");

        // ---------------- Telefon: çevrimdışı paket ----------------
        // Hemşire servise girerken (ve her senkronda) indirir; telefon kontrolleri bununla internetsiz yapar.
        api.MapGet("/paket", async (DozDbContext db, TimeProvider zaman) =>
        {
            var simdi = zaman.GetUtcNow();
            var hastalar = await db.Hastalar.AsNoTracking().OrderBy(h => h.Yatak).ToListAsync();
            var ilaclar = await db.Ilaclar.AsNoTracking().OrderBy(i => i.Id).ToListAsync();
            var orderlar = await db.Orderlar.AsNoTracking().OrderBy(o => o.Id).ToListAsync();
            var dozlar = await DozListesiAsync(db, simdi);
            return new
            {
                SunucuZamani = simdi,
                Servis = "Dahiliye 3. Kat",
                Hastalar = hastalar.Select(h => new
                {
                    h.Id, h.ProtokolNo, h.AdSoyad, h.Yatak, h.Cinsiyet, h.KiloKg, h.Tani, h.BileklikKodu,
                    Yas = Yas(h.DogumTarihi, simdi), Alerjiler = h.AlerjiListesi,
                }),
                Ilaclar = ilaclar.Select(i => new
                {
                    i.Id, i.Gtin, i.Ad, i.EtkenMadde, i.Form, i.Kuvvet, i.KuvvetBirim, UygunYollar = i.YolListesi, i.YuksekRiskli, i.YuksekRiskNedeni,
                }),
                Orderlar = orderlar.Select(o => new
                {
                    o.Id, o.HastaId, o.IlacId, o.Doz, o.DozBirim, o.Yol, o.SiklikSaat, o.HekimAdi, o.Not, o.Surum, Iptal = o.Durum == OrderDurumu.Iptal,
                }),
                Dozlar = dozlar,
                GeriCagirmalar = await db.GeriCagirmalar.AsNoTracking().Select(g => new { g.Gtin, g.LotNo, g.Neden }).ToListAsync(),
                Hemsireler = await db.Kullanicilar.AsNoTracking().Where(k => k.Rol == Roller.Hemsire).Select(k => new { k.Id, k.AdSoyad }).ToListAsync(),
            };
        }).RequireAuthorization(Politikalar.Pano);

        // Kontrol ekranı açıkken telefon bunu birkaç saniyede bir yoklar: hekim order'ı değiştirirse kilit anında düşer.
        api.MapGet("/orderlar/{id:int}/surum", async (int id, DozDbContext db) =>
            await db.Orderlar.AsNoTracking().Where(o => o.Id == id)
                .Select(o => new { o.Id, o.Surum, Iptal = o.Durum == OrderDurumu.Iptal, o.Doz, o.DozBirim, o.Yol, o.GuncellemeZamani })
                .FirstOrDefaultAsync() is { } s ? Results.Ok(s) : Results.NotFound())
            .RequireAuthorization(Politikalar.Pano);

        // ---------------- Telefon: uygulama kaydı ----------------
        api.MapPost("/uygulamalar", async (UygulamaOlayi olay, UygulamaServisi s, ClaimsPrincipal u, CancellationToken ct) =>
            (await s.KaydetAsync([olay], Kanal.Anlik, u.KullaniciId(), ct))[0])
            .RequireAuthorization(Politikalar.Uygulama);

        api.MapPost("/senkron", async (List<UygulamaOlayi> olaylar, UygulamaServisi s, ClaimsPrincipal u, CancellationToken ct) =>
            await s.KaydetAsync(olaylar, Kanal.Kuyruk, u.KullaniciId(), ct))
            .RequireAuthorization(Politikalar.Uygulama);

        // Telefonun karantinadaki kayıtlarını ve sonuçlarını gösterebilmesi için.
        api.MapGet("/uygulamalar/benim", async (DozDbContext db, ClaimsPrincipal u) =>
        {
            var id = u.KullaniciId();
            return await db.Uygulamalar.AsNoTracking().Where(x => x.HemsireId == id).OrderByDescending(x => x.SunucuZamani).Take(50)
                .Select(x => new { x.Id, x.PlanliDozId, x.Sonuc, x.Neden, x.NedenAciklama, x.CihazZamani, x.SunucuZamani, x.Kanal })
                .ToListAsync();
        }).RequireAuthorization(Politikalar.Uygulama);

        // ---------------- Hekim ----------------
        api.MapGet("/orderlar", async (DozDbContext db) =>
            await db.Orderlar.AsNoTracking().Include(o => o.Hasta).Include(o => o.Ilac).OrderBy(o => o.Hasta.Yatak).ThenBy(o => o.Id)
                .Select(o => new
                {
                    o.Id, o.Surum, o.Doz, o.DozBirim, o.Yol, o.SiklikSaat, o.Not, o.Durum, o.HekimAdi, o.GuncellemeZamani,
                    Hasta = new { o.Hasta.Id, o.Hasta.AdSoyad, o.Hasta.Yatak, o.Hasta.ProtokolNo },
                    Ilac = new { o.Ilac.Id, o.Ilac.Ad, o.Ilac.YuksekRiskli, o.Ilac.UygunYollar },
                }).ToListAsync())
            .RequireAuthorization(Politikalar.Pano);

        api.MapPut("/orderlar/{id:int}", async (int id, OrderGuncelleIstegi g, DozDbContext db, TimeProvider zaman, ClaimsPrincipal u) =>
        {
            if (string.IsNullOrWhiteSpace(g.Neden)) throw new IslemHatasi(400, "Değişiklik nedeni zorunlu.");
            var o = await db.Orderlar.Include(x => x.Ilac).FirstOrDefaultAsync(x => x.Id == id) ?? throw new IslemHatasi(404, "Order bulunamadı.");
            if (o.Surum != g.BeklenenSurum)
                throw new IslemHatasi(409, $"Order bu arada değişti (güncel sürüm {o.Surum}).", "SURUM_CAKISMA", new { o.Surum });
            if (o.Durum == OrderDurumu.Iptal) throw new IslemHatasi(409, "İptal edilmiş order değiştirilemez.", "ORDER_IPTAL");
            var simdi = zaman.GetUtcNow();
            if (g.Iptal)
            {
                o.Durum = OrderDurumu.Iptal;
                await db.PlanliDozlar.Where(d => d.OrderId == id && d.Durum == DozDurumu.Bekliyor).ExecuteUpdateAsync(s => s.SetProperty(d => d.Durum, DozDurumu.Iptal));
            }
            else
            {
                if (g.Doz is { } doz) { if (doz <= 0) throw new IslemHatasi(400, "Doz sıfırdan büyük olmalı."); o.Doz = doz; }
                if (!string.IsNullOrWhiteSpace(g.Yol))
                {
                    var yol = g.Yol.Trim().ToUpperInvariant();
                    if (!o.Ilac.YolListesi.Contains(yol)) throw new IslemHatasi(400, $"{o.Ilac.Ad} için uygulama yolu {yol} olamaz.");
                    o.Yol = yol;
                }
            }
            o.Surum++;
            o.HekimAdi = u.AdSoyad();
            o.GuncellemeZamani = simdi;
            db.OrderSurumleri.Add(new OrderSurumu
            {
                OrderId = o.Id, Surum = o.Surum, Doz = o.Doz, DozBirim = o.DozBirim, Yol = o.Yol, Durum = o.Durum, HekimAdi = o.HekimAdi,
                Neden = g.Neden.Trim(), Zaman = simdi,
            });
            try { await db.SaveChangesAsync(); }
            catch (DbUpdateConcurrencyException) { throw new IslemHatasi(409, "Order bu arada değişti; yeniden deneyin.", "SURUM_CAKISMA"); }
            return Results.Ok(new { o.Id, o.Surum, o.Doz, o.DozBirim, o.Yol, o.Durum });
        }).RequireAuthorization(Politikalar.OrderYaz);

        api.MapGet("/orderlar/{id:int}/gecmis", async (int id, DozDbContext db) =>
            await db.OrderSurumleri.AsNoTracking().Where(s => s.OrderId == id).OrderBy(s => s.Surum).ToListAsync())
            .RequireAuthorization(Politikalar.Pano);

        // ---------------- Servis panosu ----------------
        api.MapGet("/pano", async (DozDbContext db, TimeProvider zaman) =>
        {
            var simdi = zaman.GetUtcNow();
            var hastalar = await db.Hastalar.AsNoTracking().OrderBy(h => h.Yatak).ToListAsync();
            var dozlar = await DozListesiAsync(db, simdi);
            var son = await db.Uygulamalar.AsNoTracking().Include(x => x.Hemsire).Include(x => x.PlanliDoz).ThenInclude(d => d.Order).ThenInclude(o => o.Ilac)
                .OrderByDescending(x => x.SunucuZamani).Take(12)
                .Select(x => new
                {
                    x.Id, x.Sonuc, x.Neden, x.Kanal, x.CihazId, x.CihazZamani, x.SunucuZamani, Hemsire = x.Hemsire.AdSoyad,
                    Ilac = x.PlanliDoz.Order.Ilac.Ad, x.HastaId, x.PlanliDozId, x.OrderSurum, x.Gerekce, x.NedenAciklama, OzetKisa = x.Ozet.Substring(0, 10),
                }).ToListAsync();
            return new
            {
                SunucuZamani = simdi,
                Hastalar = hastalar.Select(h => new { h.Id, h.AdSoyad, h.Yatak, h.ProtokolNo, Alerjiler = h.AlerjiListesi, Yas = Yas(h.DogumTarihi, simdi) }),
                Dozlar = dozlar,
                AcikInceleme = await db.Incelemeler.CountAsync(i => i.Durum == IncelemeDurumu.Acik),
                SonUygulamalar = son,
            };
        }).RequireAuthorization(Politikalar.Pano);

        // ---------------- İnceleme kuyruğu ----------------
        api.MapGet("/incelemeler", async (DozDbContext db, string? durum) =>
        {
            var q = db.Incelemeler.AsNoTracking().Include(i => i.Uygulama).ThenInclude(u => u.Hemsire)
                .Include(i => i.Uygulama).ThenInclude(u => u.IkinciHemsire)
                .Include(i => i.Uygulama).ThenInclude(u => u.PlanliDoz).ThenInclude(d => d.Order).ThenInclude(o => o.Ilac)
                .Include(i => i.Uygulama).ThenInclude(u => u.PlanliDoz).ThenInclude(d => d.Order).ThenInclude(o => o.Hasta)
                .AsQueryable();
            if (Enum.TryParse<IncelemeDurumu>(durum, true, out var d)) q = q.Where(i => i.Durum == d);
            var liste = await q.OrderBy(i => i.Durum).ThenByDescending(i => i.AcilisZamani).Take(100).ToListAsync();
            var dozIdleri = liste.Select(i => i.Uygulama.PlanliDozId).Distinct().ToList();
            // Aynı dozun diğer kayıtları: mükerrerde "ilk kim uyguladı" yan yana görünsün.
            var kardesler = await db.Uygulamalar.AsNoTracking().Include(u => u.Hemsire).Where(u => dozIdleri.Contains(u.PlanliDozId))
                .Select(u => new { u.Id, u.PlanliDozId, u.Sonuc, Hemsire = u.Hemsire.AdSoyad, u.CihazId, u.CihazSira, u.CihazZamani, u.SunucuZamani, u.Kanal })
                .ToListAsync();
            return liste.Select(i => new
            {
                i.Id, i.Tur, i.Aciklama, i.Durum, i.AcilisZamani, i.Karar, i.KapatanAdi, i.KapanisZamani,
                Uygulama = new
                {
                    i.Uygulama.Id, i.Uygulama.OrderSurum, i.Uygulama.Gtin, i.Uygulama.SeriNo, i.Uygulama.LotNo, i.Uygulama.Skt, i.Uygulama.CihazId,
                    i.Uygulama.CihazSira, i.Uygulama.CihazZamani, i.Uygulama.SunucuZamani, i.Uygulama.Gerekce,
                    Hemsire = i.Uygulama.Hemsire.AdSoyad, IkinciHemsire = i.Uygulama.IkinciHemsire?.AdSoyad,
                    Hasta = i.Uygulama.PlanliDoz.Order.Hasta.AdSoyad, Yatak = i.Uygulama.PlanliDoz.Order.Hasta.Yatak,
                    Ilac = i.Uygulama.PlanliDoz.Order.Ilac.Ad, i.Uygulama.PlanliDoz.PlanlananZaman,
                    GuncelSurum = i.Uygulama.PlanliDoz.Order.Surum,
                },
                AyniDoz = kardesler.Where(k => k.PlanliDozId == i.Uygulama.PlanliDozId).OrderBy(k => k.SunucuZamani),
            });
        }).RequireAuthorization(Politikalar.Pano);

        api.MapPost("/incelemeler/{id:int}/kapat", async (int id, IncelemeKapatIstegi g, DozDbContext db, TimeProvider zaman, ClaimsPrincipal u) =>
        {
            if (string.IsNullOrWhiteSpace(g.Karar)) throw new IslemHatasi(400, "Karar açıklaması zorunlu.");
            var i = await db.Incelemeler.FindAsync(id) ?? throw new IslemHatasi(404, "İnceleme bulunamadı.");
            if (i.Durum == IncelemeDurumu.Kapandi) throw new IslemHatasi(409, "İnceleme zaten kapalı.");
            i.Durum = IncelemeDurumu.Kapandi;
            i.Karar = g.Karar.Trim();
            i.KapatanAdi = u.AdSoyad();
            i.KapanisZamani = zaman.GetUtcNow();
            await db.SaveChangesAsync();
            return Results.Ok(new { i.Id, i.Durum });
        }).RequireAuthorization(Politikalar.Inceleme);

        // ---------------- Zincir doğrulama ----------------
        api.MapGet("/denetim/zincir", async (DozDbContext db) =>
        {
            var hepsi = await db.Uygulamalar.AsNoTracking().OrderBy(x => x.SunucuZamani).ThenBy(x => x.Id).ToListAsync();
            var onceki = new string('0', 64);
            foreach (var x in hepsi)
            {
                if (x.OncekiOzet != onceki || UygulamaServisi.Ozetle(x) != x.Ozet)
                    return Results.Ok(new { Saglam = false, Kayit = hepsi.Count, KirikKayit = x.Id });
                onceki = x.Ozet;
            }
            return Results.Ok(new { Saglam = true, Kayit = hepsi.Count, KirikKayit = (Guid?)null });
        }).RequireAuthorization(Politikalar.Pano);

        // ---------------- Etiketler ve demo ----------------
        api.MapGet("/etiketler", async (DozDbContext db, TimeProvider zaman) =>
        {
            var bugun = DateOnly.FromDateTime(zaman.GetUtcNow().ToOffset(BesDogruDenetcisi.Turkiye).DateTime);
            return new
            {
                Bileklikler = await db.Hastalar.AsNoTracking().OrderBy(h => h.Yatak).Select(h => new { h.AdSoyad, h.Yatak, h.ProtokolNo, h.DogumTarihi, Kod = "DKH:" + h.ProtokolNo }).ToListAsync(),
                Ilaclar = Etiketler.Ilaclar(await db.Ilaclar.AsNoTracking().ToListAsync(), bugun),
            };
        }).RequireAuthorization(Politikalar.Pano);

        api.MapPost("/demo/sifirla", async (BaslangicVerisi v) => { await v.SifirlaAsync(); return Results.Ok(new { Durum = "sıfırlandı" }); })
            .RequireAuthorization(Politikalar.Inceleme);
    }

    /// <summary>Bugünün penceresindeki dozlar ve zaman durumları (12 saat geri, 24 saat ileri).</summary>
    private static async Task<List<DozSatiri>> DozListesiAsync(DozDbContext db, DateTimeOffset simdi)
    {
        var bas = simdi.AddHours(-12);
        var son = simdi.AddHours(24);
        var dozlar = await db.PlanliDozlar.AsNoTracking().Include(d => d.Order).ThenInclude(o => o.Ilac)
            .Where(d => d.PlanlananZaman >= bas && d.PlanlananZaman <= son).OrderBy(d => d.PlanlananZaman).ToListAsync();
        var ids = dozlar.Select(d => d.Id).ToList();
        var kabul = await db.Uygulamalar.AsNoTracking().Include(u => u.Hemsire)
            .Where(u => ids.Contains(u.PlanliDozId) && u.Sonuc == UygulamaSonucu.Kabul)
            .ToDictionaryAsync(u => u.PlanliDozId, u => new { u.Hemsire.AdSoyad, u.CihazZamani });
        return dozlar.Select(d => new DozSatiri(
            d.Id, d.OrderId, d.Order.HastaId, d.Order.Ilac.Ad, d.Order.Ilac.YuksekRiskli, d.Order.Doz, d.Order.DozBirim, d.Order.Yol, d.Order.Surum,
            d.PlanlananZaman, d.Durum, ZamanDurumu(d, simdi),
            kabul.TryGetValue(d.Id, out var k) ? k.AdSoyad : null, kabul.TryGetValue(d.Id, out var k2) ? k2.CihazZamani : null)).ToList();
    }

    public sealed record DozSatiri(int Id, int OrderId, int HastaId, string Ilac, bool YuksekRiskli, decimal Doz, string DozBirim, string Yol, int OrderSurum,
        DateTimeOffset Planlanan, DozDurumu Durum, string ZamanDurumu, string? Uygulayan, DateTimeOffset? UygulamaZamani);

    /// <summary>Bekleyen doz için: ERKEN_DEGIL (henüz pencere açılmadı), ZAMANINDA, GEC, KACIRILDI.</summary>
    public static string ZamanDurumu(PlanliDoz d, DateTimeOffset simdi)
    {
        if (d.Durum != DozDurumu.Bekliyor) return d.Durum.ToString().ToUpperInvariant();
        var fark = simdi - d.PlanlananZaman;
        if (fark < -BesDogruDenetcisi.Pencere) return "BEKLIYOR";
        if (fark <= BesDogruDenetcisi.Pencere) return "ZAMANINDA";
        return fark > BesDogruDenetcisi.Kacirildi ? "KACIRILDI" : "GEC";
    }

    private static int Yas(DateOnly dogum, DateTimeOffset simdi)
    {
        var bugun = DateOnly.FromDateTime(simdi.UtcDateTime);
        var yas = bugun.Year - dogum.Year;
        return dogum > bugun.AddYears(-yas) ? yas - 1 : yas;
    }
}
