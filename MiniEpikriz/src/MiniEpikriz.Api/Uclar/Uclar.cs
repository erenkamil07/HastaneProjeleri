using System.Data;
using System.Security.Claims;
using Dapper;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MiniEpikriz.Api.Alan;
using MiniEpikriz.Api.Guvenlik;
using MiniEpikriz.Api.Veri;

namespace MiniEpikriz.Api.Uclar;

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

public sealed record UretIstegi(Uretici Uretici);
public sealed record DuzenleIstegi(int SurumNo, List<Bolum> Bolumler);
public sealed record OnayIstegi(int SurumNo);
public sealed record GeriAlIstegi(string Gerekce);

public static class EpikrizUclari
{
    public static void MapEpikrizUclari(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api");

        api.MapGet("/servisler", async (ClaimsPrincipal u, EpikrizDbContext db) =>
        {
            var k = u.KisitliServis();
            return await db.Servisler.Where(s => k == null || s.Id == k).OrderBy(s => s.Id).Select(s => new { s.Id, s.Kod, s.Ad }).ToListAsync();
        });

        api.MapGet("/uretici", (ClaudeUretici c) => new { Claude = c.Hazir, c.Model });

        api.MapGet("/yatislar", async (int? servisId, YatisDurumu? durum, ClaimsPrincipal u, EpikrizDbContext db) =>
        {
            var k = u.KisitliServis();
            if (k is not null && servisId is not null && servisId != k) return Results.Problem("Bu servise erişim yetkiniz yok.", statusCode: 403);
            var q = db.Yatislar.Where(y => (k == null || y.ServisId == k) && (servisId == null || y.ServisId == servisId) && (durum == null || y.Durum == durum));
            var liste = await q.OrderByDescending(y => y.TaburcuZamani ?? DateTime.MaxValue).ThenByDescending(y => y.YatisZamani).Select(y => new
            {
                y.Id, y.Hasta.ProtokolNo, Hasta = y.Hasta.AdSoyad, y.Hasta.Cinsiyet, y.Hasta.DogumTarihi, Servis = y.Servis.Kod, y.SorumluHekim,
                y.YatisZamani, y.TaburcuZamani, y.Durum, y.Sikayet,
                KesinTani = y.Tanilar.Where(t => t.Tur == TaniTuru.Kesin).Select(t => t.IcdKod + " " + t.Icd.Ad).FirstOrDefault(),
                Epikriz = db.Epikrizler.Where(e => e.YatisId == y.Id).Select(e => new
                {
                    e.Id, e.Durum, e.AktifSurum, e.Onaylayan, e.OnayZamani,
                    Hata = e.Surumler.Where(s => s.SurumNo == e.AktifSurum).Select(s => s.HataSayisi).FirstOrDefault(),
                    Uyari = e.Surumler.Where(s => s.SurumNo == e.AktifSurum).Select(s => s.UyariSayisi).FirstOrDefault(),
                }).FirstOrDefault(),
            }).ToListAsync();
            return Results.Ok(liste);
        });

        // Yatış dosyası: epikriz ekranının sol panelindeki ham kayıtlar.
        api.MapGet("/yatislar/{id:int}", async (int id, ClaimsPrincipal u, EpikrizServisi s) =>
        {
            var y = await s.YatisYukleAsync(id, u);
            return Results.Ok(new
            {
                y.Id, y.Hasta.ProtokolNo, Hasta = y.Hasta.AdSoyad, y.Hasta.Cinsiyet, Yas = OlguKatalogu.Yas(y.Hasta, y.YatisZamani),
                Servis = y.Servis.Ad, y.SorumluHekim, y.YatisZamani, y.TaburcuZamani, y.Durum, y.Sikayet,
                Tanilar = y.Tanilar.OrderBy(t => t.Tur).Select(t => new { Anahtar = OlguKatalogu.Kisa("tani", t.Id), t.IcdKod, t.Icd.Ad, t.Tur }),
                Vitaller = y.Vitaller.OrderBy(v => v.Zaman).Select(v => new { Anahtar = OlguKatalogu.Kisa("vital", v.Id), v.Zaman, v.Ates, v.Nabiz, v.Sistolik, v.Diastolik, v.SpO2 }),
                Labler = y.Labler.OrderBy(l => l.Test.Ad).ThenBy(l => l.Zaman).Select(l => new
                {
                    Anahtar = OlguKatalogu.Kisa("lab", l.Id), l.TestKod, Test = l.Test.Ad, l.Test.Birim, l.Test.RefAlt, l.Test.RefUst, l.Zaman, l.Deger, Yon = OlguKatalogu.LabYon(l),
                }),
                Orderlar = y.Orderlar.OrderBy(o => o.Baslangic).Select(o => new { Anahtar = OlguKatalogu.Kisa("order", o.Id), o.Ilac, o.Doz, o.Yol, o.Siklik, o.Baslangic, o.Bitis, o.TaburcudaDevam }),
                Notlar = y.Notlar.OrderBy(n => n.Zaman).Select(n => new { Anahtar = OlguKatalogu.Kisa("not", n.Id), n.Tur, n.Zaman, n.Yazar, n.Metin }),
                Islemler = y.Islemler.OrderBy(i => i.Zaman).Select(i => new { Anahtar = OlguKatalogu.Kisa("islem", i.Id), i.Ad, i.Zaman, i.Sonuc }),
            });
        });

        api.MapGet("/yatislar/{id:int}/epikriz", async (int id, int? surum, ClaimsPrincipal u, EpikrizServisi s) =>
            await s.GorunumAsync(id, u, surum) is { } g ? Results.Ok(g) : Results.NoContent());

        api.MapPost("/yatislar/{id:int}/epikriz/uret", async (int id, UretIstegi i, ClaimsPrincipal u, EpikrizServisi s, CancellationToken ct) =>
        {
            await s.UretAsync(id, i.Uretici, u, ct);
            return Results.Ok(await s.GorunumAsync(id, u));
        }).RequireAuthorization(Politikalar.EpikrizYaz);

        api.MapPut("/epikriz/{id:int}", async (int id, DuzenleIstegi i, ClaimsPrincipal u, EpikrizServisi s, EpikrizDbContext db) =>
        {
            await s.DuzenleAsync(id, i.SurumNo, i.Bolumler ?? [], u);
            return Results.Ok(await s.GorunumAsync(await YatisIdAsync(db, id), u));
        }).RequireAuthorization(Politikalar.EpikrizYaz);

        api.MapPost("/epikriz/{id:int}/onayla", async (int id, OnayIstegi i, ClaimsPrincipal u, EpikrizServisi s, EpikrizDbContext db) =>
        {
            await s.OnaylaAsync(id, i.SurumNo, u);
            return Results.Ok(await s.GorunumAsync(await YatisIdAsync(db, id), u));
        }).RequireAuthorization(Politikalar.EpikrizOnay);

        api.MapPost("/epikriz/{id:int}/onay-geri-al", async (int id, GeriAlIstegi i, ClaimsPrincipal u, EpikrizServisi s, EpikrizDbContext db) =>
        {
            await s.OnayGeriAlAsync(id, i.Gerekce ?? "", u);
            return Results.Ok(await s.GorunumAsync(await YatisIdAsync(db, id), u));
        }).RequireAuthorization(Politikalar.EpikrizOnay);

        // ---------- Raporlar (SQL Server saklı yordamları) ----------
        var rapor = api.MapGroup("/raporlar").RequireAuthorization(Politikalar.Rapor);
        static async Task<IResult> Sp(EpikrizDbContext db, string ad, object prm) =>
            Results.Ok(await db.Database.GetDbConnection().QueryAsync(ad, prm, commandType: CommandType.StoredProcedure, commandTimeout: 60));
        rapor.MapGet("/ozet", (int? gun, ClaimsPrincipal u, EpikrizDbContext db) => Sp(db, "rapor.sp_EpikrizOzeti", new { Gun = gun ?? 30, ServisId = u.KisitliServis() }));
        rapor.MapGet("/bulgular", (int? gun, ClaimsPrincipal u, EpikrizDbContext db) => Sp(db, "rapor.sp_BulguDagilimi", new { Gun = gun ?? 30, ServisId = u.KisitliServis() }));
        rapor.MapGet("/duzenleme", (int? gun, ClaimsPrincipal u, EpikrizDbContext db) => Sp(db, "rapor.sp_DuzenlemeYuku", new { Gun = gun ?? 30, ServisId = u.KisitliServis() }));
    }

    private static async Task<int> YatisIdAsync(EpikrizDbContext db, int epikrizId) =>
        await db.Epikrizler.Where(e => e.Id == epikrizId).Select(e => (int?)e.YatisId).FirstOrDefaultAsync() ?? throw new IslemHatasi(404, "Epikriz bulunamadı.");
}
