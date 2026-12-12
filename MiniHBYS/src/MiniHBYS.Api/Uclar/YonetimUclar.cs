using Dapper;
using Microsoft.EntityFrameworkCore;
using MiniHBYS.Api.Guvenlik;
using MiniHBYS.Api.Servisler;
using MiniHBYS.Api.Veri;
using MiniHBYS.Core.Faturalama;

namespace MiniHBYS.Api.Uclar;

public static class YonetimUclar
{
    public static void MapYonetimUclar(this IEndpointRouteBuilder app)
    {
        // ---------------- e-Nabız kuyruğu ----------------
        var e = app.MapGroup("/api/enabiz").WithTags("e-Nabız").RequireAuthorization(Politikalar.Yonetim);

        e.MapGet("/paketler", async (HbysDbContext db, PaketDurumu? durum, int? take) =>
        {
            var sorgu = db.ENabizPaketleri.AsNoTracking();
            if (durum is not null) sorgu = sorgu.Where(p => p.Durum == durum);
            return await sorgu.OrderByDescending(p => p.Id).Take(Math.Clamp(take ?? 100, 1, 500))
                .Select(p => new
                {
                    p.Id, p.BasvuruId, ProtokolNo = db.Basvurular.Where(b => b.Id == p.BasvuruId).Select(b => b.ProtokolNo).FirstOrDefault(),
                    p.PaketKodu, p.Durum, p.DenemeSayisi, p.OlusturmaZamani, p.SonrakiDenemeZamani, p.GonderimZamani, p.SonHata, p.SysTakipNo,
                })
                .ToListAsync();
        });

        e.MapGet("/paketler/{id:long}", async (long id, HbysDbContext db) =>
            await db.ENabizPaketleri.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id) is { } p ? Results.Ok(p) : Results.NotFound());

        e.MapGet("/ozet", async (HbysDbContext db) => await db.ENabizPaketleri.AsNoTracking()
            .GroupBy(p => p.Durum).Select(g => new { Durum = g.Key, Sayi = g.Count() }).ToListAsync());

        e.MapPost("/paketler/{id:long}/yeniden-dene", async (long id, HbysDbContext db, DenetimServisi denetim) =>
        {
            var p = await db.ENabizPaketleri.FindAsync(id);
            if (p is null) return Results.NotFound();
            if (p.Durum == PaketDurumu.Gonderildi)
                return Results.ValidationProblem(new Dictionary<string, string[]> { ["durum"] = ["Gönderilmiş paket yeniden gönderilemez."] });
            p.Durum = PaketDurumu.Bekliyor;
            p.DenemeSayisi = 0;
            p.SonrakiDenemeZamani = DateTime.Now;
            await db.SaveChangesAsync();
            await denetim.YazAsync("PAKET_YENIDEN_KUYRUK", "ENabizPaket", id);
            return Results.NoContent();
        });

        // ---------------- Denetim logu ----------------
        var d = app.MapGroup("/api/denetim").WithTags("Denetim").RequireAuthorization(Politikalar.Yonetim);

        d.MapGet("/", async (HbysDbContext db, string? varlik, string? varlikId, int? take) =>
        {
            var sorgu = db.DenetimKayitlari.AsNoTracking();
            if (!string.IsNullOrEmpty(varlik)) sorgu = sorgu.Where(x => x.Varlik == varlik);
            if (!string.IsNullOrEmpty(varlikId)) sorgu = sorgu.Where(x => x.VarlikId == varlikId);
            return await sorgu.OrderByDescending(x => x.Id).Take(Math.Clamp(take ?? 100, 1, 500)).ToListAsync();
        });

        d.MapGet("/dogrula", (DenetimServisi denetim, CancellationToken ct) => denetim.ZinciriDogrulaAsync(ct));

        // ---------------- Raporlar (Dapper + SQL view / stored procedure) ----------------
        var r = app.MapGroup("/api/raporlar").WithTags("Rapor");

        r.MapGet("/gunluk-ozet", async (HbysDbContext db, DateOnly? tarih) =>
        {
            var gun = (tarih ?? DateOnly.FromDateTime(DateTime.Today)).ToDateTime(TimeOnly.MinValue);
            var baglanti = db.Database.GetDbConnection();
            using var sonuc = await baglanti.QueryMultipleAsync("rapor.sp_GunlukOzet",
                new { Tarih = gun }, commandType: System.Data.CommandType.StoredProcedure);
            var ozet = await sonuc.ReadSingleAsync();
            var branslar = await sonuc.ReadAsync();
            var saatler = await sonuc.ReadAsync();
            return new { Ozet = ozet, Branslar = branslar, Saatler = saatler };
        }).RequireAuthorization(Politikalar.Yonetim);

        r.MapGet("/gunluk-trend", async (HbysDbContext db, int? gun) =>
        {
            var baglanti = db.Database.GetDbConnection();
            return await baglanti.QueryAsync(
                """
                SELECT Gun, SUM(BasvuruSayisi) AS BasvuruSayisi, SUM(FaturalananSayisi) AS FaturalananSayisi,
                       SUM(ToplamTutar) AS ToplamTutar, SUM(ProvizyonHatasi) AS ProvizyonHatasi
                FROM rapor.vw_GunlukBransOzeti
                WHERE Gun >= DATEADD(DAY, -@Gun, CAST(GETDATE() AS date))
                GROUP BY Gun
                ORDER BY Gun
                """, new { Gun = Math.Clamp(gun ?? 14, 1, 90) });
        }).RequireAuthorization(Politikalar.Yonetim);

        r.MapGet("/enabiz-kuyruk", async (HbysDbContext db) =>
            await db.Database.GetDbConnection().QueryAsync("SELECT * FROM rapor.vw_ENabizKuyrukOzeti ORDER BY PaketKodu, Durum"))
            .RequireAuthorization(Politikalar.Yonetim);

        // Kesinti riski: faturalanmamış başvuruları kural motorundan geçirir, kural bazında toplar.
        r.MapGet("/kesinti-riski", async (HbysDbContext db, FaturaDenetimServisi fds, int? gun) =>
        {
            var baslangic = DateTime.Today.AddDays(-Math.Clamp(gun ?? 14, 1, 90));
            var basvurular = await FaturaDenetimServisi.TamBasvuru(db.Basvurular.AsNoTracking())
                .Where(b => b.BasvuruZamani >= baslangic && b.Durum == BasvuruDurumu.MuayeneTamamlandi)
                .ToListAsync();

            var denetimler = basvurular.Select(b => (Basvuru: b, Sonuc: fds.Denetle(b))).ToList();
            var kuralBazinda = denetimler
                .SelectMany(x => x.Sonuc.Bulgular.Select(bulgu => (x.Basvuru.Id, bulgu)))
                .GroupBy(x => new { x.bulgu.KuralKodu, x.bulgu.KuralAdi, x.bulgu.Seviye })
                .Select(g => new
                {
                    g.Key.KuralKodu, g.Key.KuralAdi, g.Key.Seviye,
                    BulguSayisi = g.Count(),
                    BasvuruSayisi = g.Select(x => x.Id).Distinct().Count(),
                    RiskliTutar = g.Sum(x => x.bulgu.RiskliTutar),
                })
                .OrderByDescending(x => x.RiskliTutar)
                .ToList();

            var enRiskliler = denetimler
                .Where(x => x.Sonuc.Bulgular.Count > 0)
                .OrderByDescending(x => x.Sonuc.RiskSkoru).ThenByDescending(x => x.Sonuc.RiskliTutar)
                .Take(15)
                .Select(x => new
                {
                    x.Basvuru.Id, x.Basvuru.ProtokolNo, x.Basvuru.BasvuruZamani,
                    Hasta = x.Basvuru.Hasta!.Ad + " " + x.Basvuru.Hasta.Soyad,
                    Brans = x.Basvuru.Brans!.Ad,
                    x.Sonuc.RiskSkoru, x.Sonuc.ToplamTutar, x.Sonuc.RiskliTutar,
                    Kurallar = x.Sonuc.Bulgular.Select(b => b.KuralKodu).Distinct(),
                });

            return new
            {
                IncelenenBasvuru = denetimler.Count,
                FaturalanabilirBasvuru = denetimler.Count(x => x.Sonuc.FaturalanabilirMi),
                EngellenenBasvuru = denetimler.Count(x => !x.Sonuc.FaturalanabilirMi),
                ToplamTutar = denetimler.Sum(x => x.Sonuc.ToplamTutar),
                RiskliTutar = denetimler.Sum(x => x.Sonuc.RiskliTutar),
                KuralBazinda = kuralBazinda,
                EnRiskliBasvurular = enRiskliler,
            };
        }).RequireAuthorization(Politikalar.Fatura);
    }
}
