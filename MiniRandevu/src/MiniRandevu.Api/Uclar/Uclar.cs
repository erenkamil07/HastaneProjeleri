using System.Data;
using System.Security.Claims;
using System.Text.Json;
using Dapper;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MiniRandevu.Api.Alan;
using MiniRandevu.Api.Guvenlik;
using MiniRandevu.Api.Veri;

namespace MiniRandevu.Api.Uclar;

public sealed record GunKapatIstegi(DateOnly? Tarih);

/// <summary>IslemHatasi → ProblemDetails (durum kodu + makine okunur "kod").</summary>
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

public static class RandevuUclari
{
    private static IResult Yasak() => Results.Problem("Bu polikliniğe erişim yetkiniz yok.", statusCode: 403);

    /// <summary>KVKK: listede telefonun tamamı gösterilmez.</summary>
    public static string TelefonMaskele(string t) => t.Length < 6 ? "***" : $"{t[..4]} *** ** {t[^2..]}";

    private static double? GelmemeVarsayimi(RandevuKanali k) => k switch { RandevuKanali.Ek => 1 - RandevuServisi.EkGelisOlasiligi, RandevuKanali.Gise => 0.03, _ => null };

    public static void MapRandevuUclari(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api");

        api.MapGet("/poliklinikler", (RandevuDbContext db, ClaimsPrincipal u) =>
        {
            var k = u.KisitliPoliklinik();
            return db.Poliklinikler.AsNoTracking().Where(p => k == null || p.Id == k).OrderBy(p => p.Ad)
                .Select(p => new { p.Id, p.Kod, p.Ad, Doktorlar = p.Doktorlar.OrderBy(d => d.AdSoyad).Select(d => new { d.Id, d.AdSoyad, d.SlotDakika }) })
                .ToListAsync();
        });

        // ---------------- Günlük liste ----------------
        api.MapGet("/gunluk", async (DateOnly? tarih, int? poliklinikId, RandevuDbContext db, RandevuServisi rs, ClaimsPrincipal u) =>
        {
            var pol = u.KisitliPoliklinik() ?? poliklinikId;
            if (poliklinikId is { } istenen && !u.PoliklinigeErisebilir(istenen)) return Yasak();
            var gun = tarih ?? rs.Bugun;
            var bas = gun.ToDateTime(TimeOnly.MinValue);
            var doktorlar = await db.Doktorlar.AsNoTracking().Include(d => d.Poliklinik)
                .Where(d => pol == null || d.PoliklinikId == pol).OrderBy(d => d.Poliklinik!.Ad).ThenBy(d => d.AdSoyad).ToListAsync();
            var dIds = doktorlar.Select(d => d.Id).ToList();
            var q = db.Randevular.AsNoTracking().Where(r => dIds.Contains(r.DoktorId) && r.Zaman >= bas && r.Zaman < bas.AddDays(1));
            var tahmin = await rs.TahminlerAsync(await rs.Kayitlar(q).ToListAsync());
            var satirlar = await q.OrderBy(r => r.Zaman).ThenBy(r => r.Kanal == RandevuKanali.Ek).Select(r => new
            {
                r.Id, r.DoktorId, r.Zaman, r.Kanal, r.Durum, r.IlkMuayene, r.OlusturmaZamani, r.RiskSkoru, r.IptalNedeni, r.DurumKullanici,
                Hasta = new { r.Hasta!.Id, r.Hasta.AdSoyad, r.Hasta.ProtokolNo, r.Hasta.DogumTarihi, r.Hasta.Telefon, r.Hasta.Ilce, r.Hasta.MesafeKm },
                Hatirlatmalar = r.Hatirlatmalar.OrderBy(h => h.Zaman).Select(h => new { h.Tur, h.Sonuc, h.Zaman, h.Kullanici, h.Not }).ToList(),
            }).ToListAsync();
            var simdi = rs.Simdi;
            var model = await rs.AktifModelAsync();

            return Results.Ok(new
            {
                Tarih = gun, Simdi = simdi, Model = model is null ? null : new { model.Id, model.Ad },
                Doktorlar = doktorlar.Select(d =>
                {
                    var benim = satirlar.Where(s => s.DoktorId == d.Id).ToList();
                    var gorunum = benim.Select(s =>
                    {
                        var t = tahmin.GetValueOrDefault(s.Id);
                        return new
                        {
                            s.Id, s.Zaman, s.Kanal, s.Durum, s.IlkMuayene, s.IptalNedeni, s.DurumKullanici,
                            BeklemeGunu = (s.Zaman.Date - s.OlusturmaZamani.Date).Days,
                            Hasta = new { s.Hasta.Id, s.Hasta.AdSoyad, s.Hasta.ProtokolNo, Yas = Ozellikler.Yas(s.Hasta.DogumTarihi, gun), Telefon = TelefonMaskele(s.Hasta.Telefon), s.Hasta.Ilce, s.Hasta.MesafeKm },
                            Risk = t?.Risk ?? s.RiskSkoru, Tahmin = t, s.Hatirlatmalar,
                        };
                    }).ToList();
                    var aktif = gorunum.Where(s => s.Durum is not (RandevuDurumu.IptalHasta or RandevuDurumu.IptalKurum)).ToList();
                    var riskler = aktif.Select(s => s.Durum switch
                    {
                        RandevuDurumu.Geldi => 0.0, RandevuDurumu.Gelmedi => 1.0,
                        _ => GelmemeVarsayimi(s.Kanal) ?? s.Risk ?? 0.15,
                    }).ToList();
                    var slotlar = Takvim.Slotlar(gun, d.SlotDakika).ToList();
                    var analiz = EkRandevu.Hesapla(slotlar.Count, riskler, RandevuServisi.EkGelisOlasiligi);
                    var ekliSlot = aktif.Where(s => s.Kanal == RandevuKanali.Ek).Select(s => s.Zaman).ToHashSet();
                    var adaylar = aktif.Where(s => s.Durum == RandevuDurumu.Planli && s.Tahmin is not null && s.Zaman > simdi && !ekliSlot.Contains(s.Zaman))
                        .OrderByDescending(s => s.Risk).Take(Math.Max(analiz.KapasiteUstu, 3)).Select(s => s.Zaman).ToList();
                    return new
                    {
                        d.Id, d.AdSoyad, Poliklinik = d.Poliklinik!.Ad, d.SlotDakika, Analiz = analiz, EkAdaySlotlar = adaylar,
                        Slotlar = slotlar.Select(z => new { Zaman = z, Randevular = gorunum.Where(s => s.Zaman == z).ToList() }),
                    };
                }),
            });
        });

        // ---------------- Hatırlatma listesi ----------------
        api.MapGet("/hatirlatma-listesi", async (DateOnly? tarih, int? poliklinikId, RandevuDbContext db, RandevuServisi rs, ClaimsPrincipal u) =>
        {
            if (poliklinikId is { } istenen && !u.PoliklinigeErisebilir(istenen)) return Yasak();
            var pol = u.KisitliPoliklinik() ?? poliklinikId;
            var gun = tarih ?? Takvim.IsGunleri(rs.Bugun.AddDays(1), 1).First();
            var bas = gun.ToDateTime(TimeOnly.MinValue);
            var q = db.Randevular.AsNoTracking().Where(r => r.Zaman >= bas && r.Zaman < bas.AddDays(1) && r.Durum == RandevuDurumu.Planli
                && (pol == null || r.Doktor!.PoliklinikId == pol));
            var tahmin = await rs.TahminlerAsync(await rs.Kayitlar(q).ToListAsync());
            var satirlar = await q.Select(r => new
            {
                r.Id, r.Zaman, r.Kanal, Doktor = r.Doktor!.AdSoyad, Poliklinik = r.Doktor.Poliklinik!.Ad,
                Hasta = new { r.Hasta!.AdSoyad, r.Hasta.ProtokolNo, r.Hasta.Telefon, r.Hasta.DogumTarihi },
                Hatirlatmalar = r.Hatirlatmalar.OrderBy(h => h.Zaman).Select(h => new { h.Tur, h.Sonuc, h.Zaman, h.Kullanici }).ToList(),
            }).ToListAsync();
            var liste = satirlar.Where(s => tahmin.TryGetValue(s.Id, out var t) && t.Aksiyon != Aksiyon.Yok)
                .Select(s => new
                {
                    s.Id, s.Zaman, s.Kanal, s.Doktor, s.Poliklinik,
                    Hasta = new { s.Hasta.AdSoyad, s.Hasta.ProtokolNo, Telefon = TelefonMaskele(s.Hasta.Telefon), Yas = Ozellikler.Yas(s.Hasta.DogumTarihi, gun) },
                    Tahmin = tahmin[s.Id], s.Hatirlatmalar, Yapildi = s.Hatirlatmalar.Count > 0,
                })
                .OrderBy(s => s.Yapildi).ThenByDescending(s => s.Tahmin.Risk).ToList();
            return Results.Ok(new
            {
                Tarih = gun, ToplamPlanli = satirlar.Count, BeklenenGelmeme = Math.Round(tahmin.Values.Sum(t => t.Risk), 1),
                Liste = liste,
            });
        });

        // ---------------- Randevu işlemleri ----------------
        api.MapPost("/randevular", async (RandevuVerIstegi g, RandevuServisi rs, RandevuDbContext db, ClaimsPrincipal u) =>
        {
            var r = await rs.RandevuVerAsync(g, u.KisitliPoliklinik());
            var risk = await db.Randevular.Where(x => x.Id == r.Id).Select(x => x.RiskSkoru).FirstAsync();
            return Results.Created($"/api/randevular/{r.Id}", new { r.Id, r.Zaman, r.Kanal, r.IlkMuayene, Risk = risk,
                Mesaj = $"Randevu verildi: {r.Zaman:dd.MM.yyyy HH:mm}" + (risk is { } p ? $" · gelmeme riski %{p * 100:0}" : "") });
        }).RequireAuthorization(Politikalar.RandevuIslem);

        api.MapPost("/randevular/{id:int}/durum", async (int id, DurumIstegi g, RandevuServisi rs, ClaimsPrincipal u) =>
        {
            var r = await rs.DurumAsync(id, g, u.Ad(), u.KisitliPoliklinik());
            return Results.Ok(new { r.Id, r.Durum });
        }).RequireAuthorization(Politikalar.RandevuIslem);

        api.MapPost("/randevular/{id:int}/hatirlatma", async (int id, HatirlatmaIstegi g, RandevuServisi rs, ClaimsPrincipal u) =>
        {
            var (h, bosaldi) = await rs.HatirlatmaAsync(id, g, u.Ad(), u.KisitliPoliklinik());
            return Results.Ok(new { h.Id, h.Tur, h.Sonuc, SlotBosaldi = bosaldi,
                Mesaj = bosaldi ? "Hasta gelemeyeceğini bildirdi; randevu iptal edildi ve slot boşaldı." : "Hatırlatma kaydedildi." });
        }).RequireAuthorization(Politikalar.RandevuIslem);

        // ---------------- Hasta arama ve boş slotlar ----------------
        api.MapGet("/hastalar", async (string? ara, RandevuDbContext db, RandevuServisi rs) =>
        {
            var a = (ara ?? "").Trim();
            if (a.Length < 2) return Results.Ok(Array.Empty<object>());
            var bugun = rs.Bugun;
            var liste = await db.Hastalar.AsNoTracking().Where(h => h.AdSoyad.Contains(a) || h.ProtokolNo.StartsWith(a)).OrderBy(h => h.AdSoyad).Take(15)
                .Select(h => new
                {
                    h.Id, h.AdSoyad, h.ProtokolNo, h.DogumTarihi, h.Ilce, h.MesafeKm, h.Telefon,
                    Toplam = db.Randevular.Count(r => r.HastaId == h.Id && (r.Durum == RandevuDurumu.Geldi || r.Durum == RandevuDurumu.Gelmedi)),
                    Gelmedi = db.Randevular.Count(r => r.HastaId == h.Id && r.Durum == RandevuDurumu.Gelmedi),
                }).ToListAsync();
            return Results.Ok(liste.Select(h => new { h.Id, h.AdSoyad, h.ProtokolNo, Yas = Ozellikler.Yas(h.DogumTarihi, bugun), h.Ilce, h.MesafeKm,
                Telefon = TelefonMaskele(h.Telefon), h.Toplam, h.Gelmedi }));
        }).RequireAuthorization(Politikalar.RandevuIslem);

        // "Bu hastaya hangi slotu verirsem riski ne olur?" — bekleme süresi, gün ve saat riskin değiştirilebilir parçalarıdır.
        api.MapGet("/bos-slotlar", async (int hastaId, int poliklinikId, RandevuKanali? kanal, int? gun, RandevuDbContext db, RandevuServisi rs, ClaimsPrincipal u) =>
        {
            if (!u.PoliklinigeErisebilir(poliklinikId)) return Yasak();
            var hasta = await db.Hastalar.AsNoTracking().FirstOrDefaultAsync(h => h.Id == hastaId);
            var pol = await db.Poliklinikler.AsNoTracking().Include(p => p.Doktorlar).FirstOrDefaultAsync(p => p.Id == poliklinikId);
            if (hasta is null || pol is null) return Results.NotFound();
            var k = kanal ?? RandevuKanali.Telefon;
            var simdi = rs.Simdi;
            var gunler = Takvim.IsGunleri(rs.Bugun, Math.Clamp(gun ?? 10, 1, 30)).ToList();
            var bas = gunler[0].ToDateTime(TimeOnly.MinValue);
            var son = gunler[^1].ToDateTime(TimeOnly.MinValue).AddDays(1);
            var dIds = pol.Doktorlar.Select(d => d.Id).ToList();
            var dolu = (await db.Randevular.AsNoTracking().Where(r => dIds.Contains(r.DoktorId) && r.Zaman >= bas && r.Zaman < son
                    && r.Kanal != RandevuKanali.Ek && r.Durum != RandevuDurumu.IptalHasta && r.Durum != RandevuDurumu.IptalKurum)
                .Select(r => new { r.DoktorId, r.Zaman }).ToListAsync()).Select(x => (x.DoktorId, x.Zaman)).ToHashSet();
            var ilk = await rs.IlkMuayeneMiAsync(hastaId, poliklinikId);
            var gecmis = (await rs.GecmisAsync([hastaId])).Oncesi(hastaId, simdi);
            var model = await rs.AktifModelAsync();

            var slotlar = (from d in pol.Doktorlar
                           from g in gunler
                           from z in Takvim.Slotlar(g, d.SlotDakika)
                           where z > simdi && !dolu.Contains((d.Id, z))
                           select (Doktor: d, Zaman: z)).ToList();
            RandevuGirdisi Girdi(DateTime z) => new(z, simdi, hasta.DogumTarihi, hasta.MesafeKm, ilk, k, pol.Kod, gecmis);
            var ilkSlot = slotlar.OrderBy(s => s.Zaman).FirstOrDefault();
            return Results.Ok(new
            {
                Hasta = new { hasta.Id, hasta.AdSoyad, hasta.ProtokolNo, Yas = Ozellikler.Yas(hasta.DogumTarihi, rs.Bugun), hasta.Ilce, hasta.MesafeKm, Gecmis = gecmis },
                IlkMuayene = ilk, Kanal = k, Model = model?.Ad,
                Aciklama = model is null || ilkSlot.Doktor is null ? null : RiskPolitikasi.Acikla(model.Model, Girdi(ilkSlot.Zaman)),
                Slotlar = slotlar.OrderBy(s => s.Zaman).ThenBy(s => s.Doktor.AdSoyad).Select(s => new
                {
                    DoktorId = s.Doktor.Id, Doktor = s.Doktor.AdSoyad, s.Zaman,
                    Risk = model is null ? (double?)null : Math.Round(model.Model.Olasilik(Ozellikler.Cikar(Girdi(s.Zaman))), 4),
                }),
            });
        }).RequireAuthorization(Politikalar.RandevuIslem);

        // ---------------- Özet ----------------
        api.MapGet("/ozet", async (int? poliklinikId, RandevuDbContext db, RandevuServisi rs, ClaimsPrincipal u) =>
        {
            if (poliklinikId is { } istenen && !u.PoliklinigeErisebilir(istenen)) return Yasak();
            var pol = u.KisitliPoliklinik() ?? poliklinikId;
            var bugun = rs.Bugun.ToDateTime(TimeOnly.MinValue);
            var r = db.Randevular.AsNoTracking().Where(x => pol == null || x.Doktor!.PoliklinikId == pol);
            var bugunkuler = r.Where(x => x.Zaman >= bugun && x.Zaman < bugun.AddDays(1));
            var tahmin = await rs.TahminlerAsync(await rs.Kayitlar(bugunkuler).ToListAsync());
            var otuz = bugun.AddDays(-30);
            var son30 = await r.Where(x => x.Zaman >= otuz && x.Zaman < bugun && (x.Durum == RandevuDurumu.Geldi || x.Durum == RandevuDurumu.Gelmedi))
                .GroupBy(_ => 1).Select(g => new { N = g.Count(), Gelmedi = g.Count(x => x.Durum == RandevuDurumu.Gelmedi) }).FirstOrDefaultAsync();
            var model = await db.ModelSurumleri.AsNoTracking().Where(m => m.Aktif).Select(m => new { m.Id, m.Ad, m.Auc, m.EgitimZamani }).FirstOrDefaultAsync();
            return Results.Ok(new
            {
                Bugun = new
                {
                    Toplam = await bugunkuler.CountAsync(x => x.Durum != RandevuDurumu.IptalHasta && x.Durum != RandevuDurumu.IptalKurum),
                    Planli = await bugunkuler.CountAsync(x => x.Durum == RandevuDurumu.Planli),
                    Geldi = await bugunkuler.CountAsync(x => x.Durum == RandevuDurumu.Geldi),
                    Gelmedi = await bugunkuler.CountAsync(x => x.Durum == RandevuDurumu.Gelmedi),
                    BeklenenGelmeme = Math.Round(tahmin.Values.Sum(t => t.Risk), 1),
                    YuksekRisk = tahmin.Values.Count(t => t.Risk >= RiskPolitikasi.Yuksek),
                },
                Son30Gun = new { Randevu = son30?.N ?? 0, Gelmedi = son30?.Gelmedi ?? 0, Oran = son30 is { N: > 0 } s ? Math.Round((double)s.Gelmedi / s.N, 4) : 0 },
                Model = model,
            });
        });

        // ---------------- Model ----------------
        api.MapGet("/model/surumler", (RandevuDbContext db) => db.ModelSurumleri.AsNoTracking().OrderByDescending(m => m.Id).Select(m => new
        {
            m.Id, m.Ad, m.Aktif, m.EgitimZamani, m.Egiten, m.VeriBaslangic, m.TestBaslangic, m.VeriBitis, m.EgitimOrnek, m.TestOrnek,
            m.TabanOran, m.Auc, m.Brier, m.TabanBrier, m.LogLoss,
            TahminSayisi = db.Randevular.Count(r => r.ModelSurumuId == m.Id),
        }).ToListAsync()).RequireAuthorization(Politikalar.ModelYonetim);

        api.MapGet("/model/{id:int}", async (int id, RandevuDbContext db) =>
        {
            var m = await db.ModelSurumleri.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
            if (m is null) return Results.NotFound();
            using var dj = JsonDocument.Parse(m.DegerlendirmeJson);
            return Results.Ok(new { m.Id, m.Ad, m.Aktif, m.EgitimZamani, m.Auc, m.Brier, m.TabanBrier, m.TabanOran, Degerlendirme = dj.RootElement.Clone() });
        }).RequireAuthorization(Politikalar.ModelYonetim);

        api.MapPost("/model/egit", async (RandevuServisi rs, ClaimsPrincipal u) =>
        {
            var m = await rs.EgitAsync(u.Ad());
            return Results.Ok(new { m.Id, m.Ad, m.Auc, m.Brier, m.TabanBrier, m.EgitimOrnek, m.TestOrnek,
                Mesaj = $"{m.Ad} eğitildi (test AUC {m.Auc:0.000}). İncelendikten sonra aktifleştirilebilir." });
        }).RequireAuthorization(Politikalar.ModelYonetim);

        api.MapPost("/model/{id:int}/aktiflestir", async (int id, RandevuServisi rs) =>
        {
            var n = await rs.AktiflestirAsync(id);
            return Results.Ok(new { Mesaj = $"Model aktif. {n} planlı randevu yeniden skorlandı." });
        }).RequireAuthorization(Politikalar.ModelYonetim);

        // ---------------- Simülasyon ----------------
        api.MapPost("/simulasyon/gunu-kapat", async (GunKapatIstegi g, RandevuServisi rs, ClaimsPrincipal u) =>
            Results.Ok(await rs.GunuKapatAsync(g.Tarih ?? rs.Bugun, u.Ad()))).RequireAuthorization(Politikalar.ModelYonetim);

        // ---------------- Raporlar (SQL saklı yordamları, Dapper) ----------------
        var rapor = api.MapGroup("/raporlar").RequireAuthorization(Politikalar.Rapor);
        static async Task<IResult> Yordam(RandevuDbContext db, string ad, object prm) =>
            Results.Ok(await db.Database.GetDbConnection().QueryAsync(ad, prm, commandType: CommandType.StoredProcedure));

        rapor.MapGet("/kirilim", (int? gun, RandevuDbContext db) => Yordam(db, "rapor.sp_GelmemeKirilim", new { Gun = gun ?? 90 }));
        rapor.MapGet("/izleme", (int? hafta, RandevuDbContext db) => Yordam(db, "rapor.sp_ModelIzleme", new { Hafta = hafta ?? 12 }));
        rapor.MapGet("/grup-kalibrasyon", (int? gun, RandevuDbContext db) => Yordam(db, "rapor.sp_GrupKalibrasyon", new { Gun = gun ?? 56 }));
        rapor.MapGet("/mudahale", (int? gun, RandevuDbContext db) => Yordam(db, "rapor.sp_MudahaleEtkisi", new { Gun = gun ?? 56 }));
        rapor.MapGet("/kayip-kapasite", (int? ay, RandevuDbContext db) => Yordam(db, "rapor.sp_KayipKapasite", new { Ay = ay ?? 6 }));
    }
}
