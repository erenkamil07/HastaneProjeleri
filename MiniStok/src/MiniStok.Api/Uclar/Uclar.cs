using System.Security.Claims;
using Dapper;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MiniStok.Api.Alan;
using MiniStok.Api.Guvenlik;
using MiniStok.Api.Veri;

namespace MiniStok.Api.Uclar;

public sealed record KarekodCozIstegi(string Metin);
public sealed record SevkiyatIstegi(int MalzemeId, int Adet, int? SktGun, string? LotNo);
public sealed record TalepIstegi(int? ServisDepoId, int MalzemeId, int Miktar, string? Not);
public sealed record RedIstegi(string Neden);
public sealed record OneriUygulaIstegi(int KaynakDepoId, int HedefDepoId, int PartiId, int Miktar);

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

public static class StokUclari
{
    private static IResult Yasak() => Results.Problem("Bu depoya erişim yetkiniz yok.", statusCode: 403);

    public static void MapStokUclari(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api");

        // ---------------- Tanımlar ----------------
        api.MapGet("/depolar", (StokDbContext db) => db.Depolar.AsNoTracking().OrderBy(d => d.Tur).ThenBy(d => d.Ad).ToListAsync());

        api.MapGet("/malzemeler", async (StokDbContext db, DepoServisi ds) =>
        {
            var anaId = (await ds.AnaDepoAsync()).Id;
            return await db.Malzemeler.AsNoTracking().OrderBy(m => m.Ad).Select(m => new
            {
                m.Id, m.Ad, m.Gtin, m.Tur, m.Birim, m.BirimFiyat, m.ItsTakipli, m.SogukZincir, m.KritikStok,
                ToplamStok = db.Stoklar.Where(s => s.Parti!.MalzemeId == m.Id).Sum(s => (int?)s.Miktar) ?? 0,
                AnaDepoStok = db.Stoklar.Where(s => s.Parti!.MalzemeId == m.Id && s.DepoId == anaId).Sum(s => (int?)s.Miktar) ?? 0,
            }).ToListAsync();
        });

        // ---------------- Karekod ----------------
        api.MapPost("/karekod/coz", async (KarekodCozIstegi g, StokDbContext db) =>
        {
            try
            {
                var k = KarekodCozucu.Coz(g.Metin);
                var m = await db.Malzemeler.AsNoTracking().FirstOrDefaultAsync(x => x.Gtin == k.Gtin);
                var birim = k.SeriNo is null ? null : await db.KarekodBirimleri.AsNoTracking()
                    .Where(b => b.Gtin == k.Gtin && b.SeriNo == k.SeriNo).Select(b => new { b.Durum, b.KabulZamani, b.KullanimZamani }).FirstOrDefaultAsync();
                return Results.Ok(new { k.Gtin, k.SeriNo, k.Skt, k.LotNo, k.UretimTarihi, InsanOkunur = k.InsanOkunur(),
                    Malzeme = m is null ? null : new { m.Id, m.Ad, m.Birim, m.ItsTakipli }, Kayit = birim });
            }
            catch (KarekodHatasi e) { return Results.Problem(e.Message, statusCode: 422, title: "Karekod çözülemedi"); }
        });

        // Simülasyon: depodaki kutulardan rastgele birkaçının karekodu (hemşirenin raftan kutu alıp okutması).
        api.MapGet("/karekod/ornek", async (int depoId, int malzemeId, int? adet, StokDbContext db, ClaimsPrincipal u) =>
        {
            if (!u.DepoyaErisebilir(depoId)) return Yasak();
            var partiler = await db.Stoklar.Where(s => s.DepoId == depoId && s.Miktar > 0 && s.Parti!.MalzemeId == malzemeId)
                .Select(s => s.PartiId).ToListAsync();
            var birimler = await db.KarekodBirimleri.AsNoTracking().Include(b => b.Parti)
                .Where(b => partiler.Contains(b.PartiId) && b.Durum == BirimDurumu.Stokta)
                // NEWID(): satır başına rastgele (RAND() sorgu başına bir kez hesaplanır)
                .OrderBy(b => Guid.NewGuid()).Take(Math.Clamp(adet ?? 6, 1, 20)).ToListAsync();
            return Results.Ok(birimler.OrderBy(b => b.Parti!.Skt).Select(b => new
            {
                Karekod = KarekodCozucu.Olustur(b.Gtin, b.SeriNo, b.Parti!.Skt, b.Parti.LotNo),
                InsanOkunur = new Karekod(b.Gtin, b.SeriNo, b.Parti.Skt, b.Parti.LotNo, null).InsanOkunur(),
                b.Parti.LotNo, b.Parti.Skt, b.SeriNo,
            }));
        });

        // Simülasyon: tedarikçiden gelen kolinin karekodları (yeni seri numaraları; kaydedilmez).
        api.MapPost("/karekod/sevkiyat", async (SevkiyatIstegi g, StokDbContext db, DepoServisi ds) =>
        {
            var m = await db.Malzemeler.FindAsync(g.MalzemeId);
            if (m is null) return Results.NotFound();
            var skt = ds.Bugun.AddDays(g.SktGun ?? 540);
            skt = new DateOnly(skt.Year, skt.Month, DateTime.DaysInMonth(skt.Year, skt.Month)); // ilaç SKT'leri genelde ay sonu
            var lot = string.IsNullOrWhiteSpace(g.LotNo) ? $"L{ds.Simdi:yyMMdd}{Random.Shared.Next(100, 999)}" : g.LotNo.Trim().ToUpperInvariant();
            return Results.Ok(Enumerable.Range(0, Math.Clamp(g.Adet, 1, 50)).Select(_ =>
            {
                var seri = Convert.ToHexString(Guid.NewGuid().ToByteArray())[..12];
                return new { Karekod = KarekodCozucu.Olustur(m.Gtin, seri, skt, lot), InsanOkunur = new Karekod(m.Gtin, seri, skt, lot, null).InsanOkunur() };
            }));
        }).RequireAuthorization(Politikalar.DepoIslem);

        // ---------------- Stok ----------------
        api.MapPost("/mal-kabul", (MalKabulIstegi g, DepoServisi ds, ClaimsPrincipal u) => ds.MalKabulAsync(g, u.Ad()))
            .RequireAuthorization(Politikalar.DepoIslem);

        api.MapGet("/stok", async (int? depoId, int? malzemeId, string? q, StokDbContext db, DepoServisi ds, ClaimsPrincipal u) =>
        {
            if (u.KisitliDepo() is { } k) { if (depoId is not null && depoId != k) return Yasak(); depoId = k; }
            var bugun = ds.Bugun;
            var sorgu = db.Stoklar.AsNoTracking().Where(s => s.Miktar > 0);
            if (depoId is not null) sorgu = sorgu.Where(s => s.DepoId == depoId);
            if (malzemeId is not null) sorgu = sorgu.Where(s => s.Parti!.MalzemeId == malzemeId);
            if (!string.IsNullOrWhiteSpace(q)) sorgu = sorgu.Where(s => s.Parti!.Malzeme!.Ad.Contains(q) || s.Parti.LotNo.Contains(q));
            var liste = await sorgu.OrderBy(s => s.Parti!.Skt).Select(s => new
            {
                s.DepoId, Depo = s.Depo!.Ad, s.PartiId, s.Parti!.MalzemeId, Malzeme = s.Parti.Malzeme!.Ad, s.Parti.Malzeme.Birim,
                s.Parti.LotNo, s.Parti.Skt, s.Miktar, Deger = s.Miktar * s.Parti.Malzeme.BirimFiyat,
                s.Parti.Malzeme.ItsTakipli, s.Parti.Malzeme.SogukZincir,
            }).ToListAsync();
            return Results.Ok(liste.Select(x => new
            {
                x.DepoId, x.Depo, x.PartiId, x.MalzemeId, x.Malzeme, x.Birim, x.LotNo, x.Skt, x.Miktar, x.Deger, x.ItsTakipli, x.SogukZincir,
                KalanGun = x.Skt.DayNumber - bugun.DayNumber,
            }));
        });

        // FEFO önizleme: bu miktar istenirse hangi partilerden çıkar?
        api.MapGet("/stok/fefo", async (int depoId, int malzemeId, int miktar, DepoServisi ds, ClaimsPrincipal u) =>
        {
            if (!u.DepoyaErisebilir(depoId)) return Yasak();
            if (miktar <= 0) return Results.Problem("Miktar pozitif olmalı.", statusCode: 400);
            var stok = await ds.PartiStoklariAsync(depoId, malzemeId);
            var d = Fefo.Dagit(stok, miktar, ds.Bugun);
            return Results.Ok(new { d.Kalemler, d.Karsilanan, d.Eksik,
                MiadiGecmis = stok.Where(p => Fefo.MiadiGecmis(p.Skt, ds.Bugun)).Sum(p => p.Miktar) });
        });

        api.MapPost("/transfer", (TransferIstegi g, DepoServisi ds, ClaimsPrincipal u) => ds.TransferAsync(g, u.Ad()))
            .RequireAuthorization(Politikalar.DepoIslem);

        api.MapPost("/sarf", async (SarfIstegi g, DepoServisi ds, ClaimsPrincipal u) =>
            u.DepoyaErisebilir(g.DepoId) ? Results.Ok(await ds.SarfAsync(g, u.Ad())) : Yasak())
            .RequireAuthorization(Politikalar.ServisIslem);

        api.MapPost("/imha", (ImhaIstegi g, DepoServisi ds, ClaimsPrincipal u) => ds.ImhaAsync(g, u.Ad()))
            .RequireAuthorization(Politikalar.DepoIslem);

        api.MapGet("/hareketler", async (int? depoId, int? malzemeId, HareketTuru? tur, int? take, StokDbContext db, ClaimsPrincipal u) =>
        {
            if (u.KisitliDepo() is { } k) { if (depoId is not null && depoId != k) return Yasak(); depoId = k; }
            var s = db.Hareketler.AsNoTracking();
            if (depoId is not null) s = s.Where(h => h.KaynakDepoId == depoId || h.HedefDepoId == depoId);
            if (malzemeId is not null) s = s.Where(h => h.Parti!.MalzemeId == malzemeId);
            if (tur is not null) s = s.Where(h => h.Tur == tur);
            return Results.Ok(await s.OrderByDescending(h => h.Id).Take(Math.Clamp(take ?? 100, 1, 500)).Select(h => new
            {
                h.Id, h.Zaman, h.Tur, h.Miktar, h.Kullanici, h.BelgeNo, h.HastaProtokol, h.Aciklama, h.FefoIhlali, h.TalepId,
                Kaynak = h.KaynakDepo!.Ad, Hedef = h.HedefDepo!.Ad, Malzeme = h.Parti!.Malzeme!.Ad, h.Parti.LotNo, h.Parti.Skt,
                Deger = h.Miktar * h.Parti.Malzeme.BirimFiyat,
            }).ToListAsync());
        });

        // ---------------- Talepler ----------------
        api.MapGet("/talepler", async (TalepDurumu? durum, StokDbContext db, ClaimsPrincipal u) =>
        {
            var s = db.Talepler.AsNoTracking();
            if (u.KisitliDepo() is { } k) s = s.Where(t => t.ServisDepoId == k);
            if (durum is not null) s = s.Where(t => t.Durum == durum);
            return await s.OrderBy(t => t.Durum == TalepDurumu.Bekliyor ? 0 : 1).ThenByDescending(t => t.Zaman).Take(200).Select(t => new
            {
                t.Id, t.ServisDepoId, Servis = t.ServisDepo!.Ad, t.MalzemeId, Malzeme = t.Malzeme!.Ad, t.Malzeme.Birim, t.Miktar,
                t.KarsilananMiktar, t.Durum, t.Zaman, t.Isteyen, t.KarsilamaZamani, t.Karsilayan, t.Not,
            }).ToListAsync();
        });

        api.MapPost("/talepler", async (TalepIstegi g, StokDbContext db, DepoServisi ds, ClaimsPrincipal u) =>
        {
            var depoId = u.KisitliDepo() ?? g.ServisDepoId;
            if (depoId is null) return Results.Problem("Servis deposu gerekli.", statusCode: 400);
            if (g.ServisDepoId is not null && !u.DepoyaErisebilir(g.ServisDepoId.Value)) return Yasak();
            if (g.Miktar <= 0) return Results.Problem("Miktar pozitif olmalı.", statusCode: 400);
            var depo = await db.Depolar.FindAsync(depoId);
            if (depo is null || depo.Tur != DepoTuru.Servis) return Results.Problem("Talep yalnızca servis deposu için açılır.", statusCode: 400);
            if (!await db.Malzemeler.AnyAsync(m => m.Id == g.MalzemeId)) return Results.NotFound();
            var t = new Talep { ServisDepoId = depo.Id, MalzemeId = g.MalzemeId, Miktar = g.Miktar, Not = g.Not, Durum = TalepDurumu.Bekliyor, Zaman = ds.Simdi, Isteyen = u.Ad() };
            db.Talepler.Add(t);
            await db.SaveChangesAsync();
            return Results.Created($"/api/talepler/{t.Id}", new { t.Id });
        }).RequireAuthorization(Politikalar.ServisIslem);

        api.MapPost("/talepler/{id:long}/karsila", (long id, DepoServisi ds, ClaimsPrincipal u) => ds.TalepKarsilaAsync(id, u.Ad()))
            .RequireAuthorization(Politikalar.DepoIslem);

        api.MapPost("/talepler/{id:long}/reddet", async (long id, RedIstegi g, StokDbContext db, DepoServisi ds, ClaimsPrincipal u) =>
        {
            var t = await db.Talepler.FindAsync(id);
            if (t is null) return Results.NotFound();
            if (t.Durum != TalepDurumu.Bekliyor) return Results.Problem("Talep zaten sonuçlanmış.", statusCode: 409);
            if (string.IsNullOrWhiteSpace(g.Neden)) return Results.Problem("Red nedeni zorunlu.", statusCode: 400);
            t.Durum = TalepDurumu.Reddedildi; t.Karsilayan = u.Ad(); t.KarsilamaZamani = ds.Simdi; t.Not = g.Neden.Trim();
            await db.SaveChangesAsync();
            return Results.NoContent();
        }).RequireAuthorization(Politikalar.DepoIslem);

        // ---------------- SKT risk ----------------
        api.MapGet("/skt-risk", async (int? depoId, StokDbContext db, DepoServisi ds, ClaimsPrincipal u) =>
        {
            if (u.KisitliDepo() is { } k) { if (depoId is not null && depoId != k) return Yasak(); depoId = k; }
            return Results.Ok(await SktRiskRaporu.HazirlaAsync(db, ds, depoId));
        });

        api.MapPost("/skt-risk/uygula", (OneriUygulaIstegi g, StokDbContext db, DepoServisi ds, ClaimsPrincipal u) =>
            ds.TransferAsync(new TransferIstegi(g.KaynakDepoId, g.HedefDepoId,
                db.Partiler.Where(p => p.Id == g.PartiId).Select(p => p.MalzemeId).First(), g.Miktar, g.PartiId,
                "SKT riski: tüketim hızına göre yeniden dağıtım"), u.Ad()))
            .RequireAuthorization(Politikalar.DepoIslem);

        // ---------------- Özet ve raporlar ----------------
        api.MapGet("/ozet", async (StokDbContext db, DepoServisi ds, ClaimsPrincipal u) =>
        {
            var bugun = ds.Bugun;
            var s30 = bugun.AddDays(30);
            var kisit = u.KisitliDepo();
            var stok = db.Stoklar.AsNoTracking().Where(s => s.Miktar > 0 && (kisit == null || s.DepoId == kisit));
            var anaId = (await ds.AnaDepoAsync()).Id;
            return new
            {
                ToplamDeger = await stok.SumAsync(s => (decimal?)(s.Miktar * s.Parti!.Malzeme!.BirimFiyat)) ?? 0,
                MiadiGecmisDeger = await stok.Where(s => s.Parti!.Skt < bugun).SumAsync(s => (decimal?)(s.Miktar * s.Parti!.Malzeme!.BirimFiyat)) ?? 0,
                MiadiGecmisKalem = await stok.CountAsync(s => s.Parti!.Skt < bugun),
                Sonraki30GunDeger = await stok.Where(s => s.Parti!.Skt >= bugun && s.Parti.Skt <= s30).SumAsync(s => (decimal?)(s.Miktar * s.Parti!.Malzeme!.BirimFiyat)) ?? 0,
                BekleyenTalep = await db.Talepler.CountAsync(t => t.Durum == TalepDurumu.Bekliyor && (kisit == null || t.ServisDepoId == kisit)),
                KritikStokAlti = kisit is not null ? 0 : await db.Malzemeler.CountAsync(m =>
                    (db.Stoklar.Where(s => s.DepoId == anaId && s.Parti!.MalzemeId == m.Id && s.Parti.Skt >= bugun).Sum(s => (int?)s.Miktar) ?? 0) < m.KritikStok),
            };
        });

        var r = api.MapGroup("/raporlar").RequireAuthorization(Politikalar.Rapor);
        r.MapGet("/stok-degeri", (StokDbContext db) => db.Database.GetDbConnection().QueryAsync("EXEC rapor.sp_StokDegeriSktBandi"));
        r.MapGet("/imha", (StokDbContext db, int? ay) => db.Database.GetDbConnection().QueryAsync(
            "EXEC rapor.sp_ImhaRaporu @Ay", new { Ay = Math.Clamp(ay ?? 6, 1, 24) }));
        r.MapGet("/fefo-uyum", (StokDbContext db, int? gun) => db.Database.GetDbConnection().QueryAsync(
            "EXEC rapor.sp_FefoUyum @Gun", new { Gun = Math.Clamp(gun ?? 30, 1, 365) }));
        r.MapGet("/its-mutabakat", (StokDbContext db) => db.Database.GetDbConnection().QueryAsync("EXEC rapor.sp_ItsMutabakat"));
    }
}
