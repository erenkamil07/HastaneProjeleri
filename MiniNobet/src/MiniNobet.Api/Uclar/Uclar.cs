using System.Data;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Dapper;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MiniNobet.Api.Alan;
using MiniNobet.Api.Guvenlik;
using MiniNobet.Api.Veri;

namespace MiniNobet.Api.Uclar;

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

public static class NobetUclari
{
    private static IResult Yasak(string m = "Bu birime erişim yetkiniz yok.") => Results.Problem(m, statusCode: 403);
    private static void BirimDenetle(ClaimsPrincipal u, int birimId) { if (!u.BirimeErisebilir(birimId)) throw new IslemHatasi(403, "Bu birime erişim yetkiniz yok."); }
    private static int Ben(ClaimsPrincipal u) => u.PersonelId() ?? throw new IslemHatasi(403, "Bu işlem personel hesabı gerektirir.");

    public static void MapNobetUclari(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api");

        api.MapGet("/birimler", async (ClaimsPrincipal u, NobetDbContext db) =>
        {
            var k = u.KisitliBirim();
            return await db.Birimler.Where(b => k == null || b.Id == k).OrderBy(b => b.Id).Select(b => new
            {
                b.Id, b.Kod, b.Ad, b.KidemliGerekli,
                Gereksinimler = b.Gereksinimler.OrderBy(r => r.Tur).ThenBy(r => r.Unvan).Select(r => new { r.Tur, r.Unvan, r.HaftaIciAdet, r.HaftaSonuAdet }),
                Personel = db.Personeller.Count(p => p.BirimId == b.Id && p.Aktif),
            }).ToListAsync();
        });

        api.MapGet("/personel", async (int birimId, ClaimsPrincipal u, NobetDbContext db) =>
        {
            if (!u.BirimeErisebilir(birimId)) return Yasak();
            return Results.Ok(await db.Personeller.Where(p => p.BirimId == birimId && p.Aktif).OrderBy(p => p.Unvan).ThenByDescending(p => p.Kidem).ThenBy(p => p.AdSoyad)
                .Select(p => new { p.Id, p.AdSoyad, p.Unvan, p.Kidem, p.YukKatsayisi, p.Muaf, p.AylikEnFazla }).ToListAsync());
        });

        api.MapGet("/ozet", async (ClaimsPrincipal u, NobetDbContext db, NobetServisi s) =>
        {
            var birim = u.KisitliBirim();
            var ben = u.PersonelId();
            var sonraki = s.Bugun.AddMonths(1);
            return new
            {
                Bugun = s.Bugun,
                BekleyenIzin = await db.Izinler.CountAsync(i => i.Durum == TalepDurumu.Bekliyor && (birim == null || i.Personel!.BirimId == birim) && (ben == null || u.IsInRole(Roller.Sorumlu) || i.PersonelId == ben)),
                SorumluOnayiBekleyen = await db.Degisimler.CountAsync(d => d.Durum == DegisimDurumu.SorumluBekliyor && (birim == null || d.TalepEden!.BirimId == birim)),
                YanitimiBekleyen = ben == null ? 0 : await db.Degisimler.CountAsync(d => d.Durum == DegisimDurumu.KarsiTarafBekliyor && d.KarsiTarafId == ben),
                SonrakiAy = new { sonraki.Year, sonraki.Month },
                SonrakiAyCizelgeleri = await db.Cizelgeler.Where(c => c.Yil == sonraki.Year && c.Ay == sonraki.Month && (birim == null || c.BirimId == birim))
                    .Select(c => new { c.BirimId, c.Durum }).ToListAsync(),
                SonrakiAyTercihGiren = await db.Tercihler.Where(t => t.Tarih.Year == sonraki.Year && t.Tarih.Month == sonraki.Month
                    && (birim == null || db.Personeller.Any(p => p.Id == t.PersonelId && p.BirimId == birim))).Select(t => t.PersonelId).Distinct().CountAsync(),
            };
        });

        // ---------- Çizelge ----------
        api.MapGet("/cizelge", async (int birimId, int yil, int ay, ClaimsPrincipal u, NobetDbContext db) =>
        {
            if (!u.BirimeErisebilir(birimId)) return Yasak();
            if (ay is < 1 or > 12) return Results.Problem("Ay 1–12 olmalı.", statusCode: 400);
            var personelGorunumu = u.IsInRole(Roller.Personel);
            var mevcut = await db.Cizelgeler.AsNoTracking().AnyAsync(c => c.BirimId == birimId && c.Yil == yil && c.Ay == ay);
            var b = await Baglam.KurAsync(db, birimId, yil, ay, yenidenUret: !mevcut);
            var gizli = personelGorunumu && b.Cizelge is { Durum: CizelgeDurumu.Taslak };
            var atamalar = mevcut && !gizli ? b.Atamalar : Enumerable.Repeat(-1, b.Slotlar.Count).ToArray();
            var (maliyet, ozet) = Cozucu.Degerlendir(b.Problem, atamalar);
            var ihlal = mevcut && !gizli ? Kurallar.Denetle(b.Problem, atamalar) : [];
            var ben = u.PersonelId();
            return Results.Ok(new
            {
                Birim = new { b.Birim.Id, b.Birim.Kod, b.Birim.Ad, b.Birim.KidemliGerekli },
                Yil = yil, Ay = ay,
                Cizelge = b.Cizelge is { } c ? new
                {
                    c.Id, c.Durum, c.OlusturmaZamani, c.Olusturan, c.YayinZamani, c.Yayinlayan,
                    Cozum = c.CozumJson is null || personelGorunumu ? (JsonElement?)null : JsonSerializer.Deserialize<JsonElement>(c.CozumJson),
                } : null,
                Gizli = gizli,
                Gunler = Enumerable.Range(0, b.Problem.GunSayisi).Select(g =>
                {
                    var t = b.Problem.Tarih(g); var tatil = b.Tatiller.GetValueOrDefault(t);
                    return new { Tarih = t, GunPuani = Puanlama.GunPuani(t, tatil), Ozel = Puanlama.OzelGun(t, tatil), Tatil = tatil?.Ad, YarimGun = tatil?.YarimGun ?? false };
                }),
                Atamalar = mevcut && !gizli ? b.Slotlar.Select((s, i) => new { Id = b.AtamaIdleri[i], s.Tarih, s.SlotNo, s.Tur, s.Unvan, PersonelId = b.KisiId(atamalar[i]), Kilitli = b.Problem.Kilitli.ContainsKey(i), s.Puan }).ToList<object>() : [],
                Slotlar = b.Slotlar.GroupBy(s => (s.Tur, s.Unvan)).Select(g => new { g.Key.Tur, g.Key.Unvan, Toplam = g.Count(), Puan = g.Sum(s => s.Puan) }),
                Kisiler = ozet.Select((o, k) => new
                {
                    o.KisiId, o.Ad, o.Unvan, o.Kidem, o.Nobet, o.Icap, o.Puan, o.Hedef, o.OzelGun, o.OzelGunHedef, o.IstemedigiGunAtanan, o.IstedigiGunVerilmeyen, o.SikNobet, o.Bakiye, o.IzinliGun,
                    b.Kisiler[k].YukKatsayisi, b.Kisiler[k].Muaf, b.Kisiler[k].AylikEnFazla,
                    IzinliGunler = Enumerable.Range(0, b.Problem.GunSayisi).Where(g => b.Problem.Izinli.Contains((k, g))).Select(g => g + 1),
                    // Tercihler kişiseldir: personel yalnızca kendininkini görür
                    Tercihler = !personelGorunumu || b.Kisiler[k].Id == ben
                        ? b.Problem.Tercihler.Where(x => x.Key.Kisi == k).Select(x => new { Gun = x.Key.Gun + 1, Tur = x.Value }).OrderBy(x => x.Gun).ToList<object>() : [],
                }),
                Ihlaller = ihlal.Select(i => new { i.Kod, i.Sert, i.Mesaj, Gun = i.Gun + 1, i.KisiId }),
                Maliyet = personelGorunumu ? null : maliyet,
            });
        });

        api.MapPost("/cizelgeler/olustur", async (OlusturIstegi r, ClaimsPrincipal u, NobetServisi s) =>
        {
            BirimDenetle(u, r.BirimId);
            var (c, sonuc) = await s.OlusturAsync(r, u.Ad());
            var sert = sonuc.Ihlaller.Count(i => i.Sert);
            return Results.Ok(new
            {
                c.Id, sonuc.Son, sonuc.Baslangic, sonuc.SureMs, sonuc.Iterasyon, sonuc.Tohum, SertIhlal = sert,
                Mesaj = $"Çizelge {sonuc.SureMs} ms'de oluşturuldu: maliyet {sonuc.Baslangic.Toplam:0} → {sonuc.Son.Toplam:0}" + (sert > 0 ? $", {sert} sert ihlal kaldı (yetersiz personel olabilir)." : ", sert kural ihlali yok."),
            });
        }).RequireAuthorization(Politikalar.CizelgeYonetim);

        api.MapPost("/cizelgeler/{id:int}/yayinla", async (int id, ClaimsPrincipal u, NobetDbContext db, NobetServisi s) =>
        {
            var c = await db.Cizelgeler.FindAsync(id); if (c is null) return Results.NotFound();
            if (!u.BirimeErisebilir(c.BirimId)) return Yasak();
            await s.YayinlaAsync(id, u.Ad());
            return Results.Ok(new { Mesaj = "Çizelge yayınlandı. Bundan sonra değişiklikler nöbet değişimi ile yapılır." });
        }).RequireAuthorization(Politikalar.CizelgeYonetim);

        api.MapPost("/cizelgeler/{id:int}/kapat", async (int id, ClaimsPrincipal u, NobetDbContext db, NobetServisi s) =>
        {
            var c = await db.Cizelgeler.FindAsync(id); if (c is null) return Results.NotFound();
            if (!u.BirimeErisebilir(c.BirimId)) return Yasak();
            await s.KapatAsync(id);
            return Results.Ok(new { Mesaj = "Ay kapatıldı; hedef/gerçekleşen farkı devreden bakiyeye yazıldı." });
        }).RequireAuthorization(Politikalar.CizelgeYonetim);

        api.MapPut("/atamalar/{id:int}", async (int id, AtamaIstegi r, ClaimsPrincipal u, NobetDbContext db, NobetServisi s) =>
        {
            var birim = await db.Atamalar.Where(a => a.Id == id).Select(a => (int?)db.Cizelgeler.First(c => c.Id == a.CizelgeId).BirimId).FirstOrDefaultAsync();
            if (birim is null) return Results.NotFound();
            if (!u.BirimeErisebilir(birim.Value)) return Yasak();
            var a = await s.AtamaDegistirAsync(id, r);
            return Results.Ok(new { a.Id, a.PersonelId, a.Kilitli, Mesaj = a.PersonelId is null ? "Görev boşaltıldı." : a.Kilitli ? "Atandı ve kilitlendi (yeniden oluşturmada korunur)." : "Atandı." });
        }).RequireAuthorization(Politikalar.CizelgeYonetim);

        api.MapGet("/atamalar/{id:int}/adaylar", async (int id, ClaimsPrincipal u, NobetDbContext db, NobetServisi s) =>
        {
            var birim = await db.Atamalar.Where(a => a.Id == id).Select(a => (int?)db.Cizelgeler.First(c => c.Id == a.CizelgeId).BirimId).FirstOrDefaultAsync();
            if (birim is null) return Results.NotFound();
            if (!u.BirimeErisebilir(birim.Value)) return Yasak();
            return Results.Ok(await s.AdaylarAsync(id));
        }).RequireAuthorization(Politikalar.CizelgeYonetim);

        // ---------- Kişisel ----------
        api.MapGet("/benim", async (DateOnly? baslangic, ClaimsPrincipal u, NobetDbContext db, NobetServisi s) =>
        {
            var ben = Ben(u);
            var bas = baslangic ?? new DateOnly(s.Bugun.Year, s.Bugun.Month, 1);
            var bit = bas.AddMonths(2);
            var benim = await db.Atamalar.Where(a => a.PersonelId == ben && a.Tarih >= bas && a.Tarih < bit
                    && db.Cizelgeler.Any(c => c.Id == a.CizelgeId && c.Durum != CizelgeDurumu.Taslak))
                .OrderBy(a => a.Tarih).Select(a => new { a.Id, a.CizelgeId, a.Tarih, a.Tur, a.Puan }).ToListAsync();
            var gunler = benim.Select(a => a.Tarih).ToList();
            var cizIdler = benim.Select(a => a.CizelgeId).Distinct().ToList();
            var ekip = await db.Atamalar.Where(a => cizIdler.Contains(a.CizelgeId) && gunler.Contains(a.Tarih) && a.PersonelId != ben && a.PersonelId != null)
                .Select(a => new { a.Tarih, a.Tur, a.Personel!.AdSoyad, a.Personel.Unvan }).ToListAsync();
            var acik = await db.Degisimler.Where(d => (d.TalepEdenId == ben || d.KarsiTarafId == ben) && (d.Durum == DegisimDurumu.KarsiTarafBekliyor || d.Durum == DegisimDurumu.SorumluBekliyor))
                .Select(d => new { d.VerilenAtamaId, d.AlinanAtamaId, d.Durum }).ToListAsync();
            return Results.Ok(benim.Select(a => new
            {
                a.Id, a.Tarih, a.Tur, a.Puan,
                Ekip = ekip.Where(e => e.Tarih == a.Tarih).Select(e => new { e.AdSoyad, e.Unvan, e.Tur }),
                AcikDegisim = acik.FirstOrDefault(d => d.VerilenAtamaId == a.Id || d.AlinanAtamaId == a.Id)?.Durum,
                Degistirilebilir = a.Tarih > s.Bugun,
            }));
        });

        api.MapGet("/benim.ics", async (ClaimsPrincipal u, NobetDbContext db, NobetServisi s) =>
        {
            var ben = Ben(u);
            var l = await db.Atamalar.Where(a => a.PersonelId == ben && a.Tarih >= s.Bugun && db.Cizelgeler.Any(c => c.Id == a.CizelgeId && c.Durum != CizelgeDurumu.Taslak))
                .OrderBy(a => a.Tarih).Select(a => new { a.Id, a.Tarih, a.Tur, Birim = db.Cizelgeler.First(c => c.Id == a.CizelgeId).Birim!.Ad }).ToListAsync();
            var sb = new StringBuilder("BEGIN:VCALENDAR\r\nVERSION:2.0\r\nPRODID:-//MiniNobet//TR\r\nCALSCALE:GREGORIAN\r\n");
            var damga = DateTime.UtcNow.ToString("yyyyMMdd'T'HHmmss'Z'");
            foreach (var a in l)
            {
                var bitis = a.Tur == NobetTuru.Nobet ? a.Tarih.AddDays(1) : a.Tarih.AddDays(1);
                sb.Append($"BEGIN:VEVENT\r\nUID:atama-{a.Id}@mininobet\r\nDTSTAMP:{damga}\r\n")
                  .Append($"DTSTART;TZID=Europe/Istanbul:{a.Tarih:yyyyMMdd}T080000\r\nDTEND;TZID=Europe/Istanbul:{bitis:yyyyMMdd}T080000\r\n")
                  .Append($"SUMMARY:{(a.Tur == NobetTuru.Nobet ? "Nöbet" : "İcap")} – {a.Birim}\r\nEND:VEVENT\r\n");
            }
            sb.Append("END:VCALENDAR\r\n");
            return Results.File(Encoding.UTF8.GetBytes(sb.ToString()), "text/calendar; charset=utf-8", "nobetlerim.ics");
        });

        api.MapGet("/tercihler", async (int yil, int ay, ClaimsPrincipal u, NobetDbContext db) =>
        {
            var ben = Ben(u);
            var bas = new DateOnly(yil, ay, 1);
            var bit = bas.AddMonths(1);
            var p = await db.Personeller.FirstAsync(x => x.Id == ben);
            var cizelge = await db.Cizelgeler.Where(c => c.BirimId == p.BirimId && c.Yil == yil && c.Ay == ay).Select(c => (CizelgeDurumu?)c.Durum).FirstOrDefaultAsync();
            return Results.Ok(new
            {
                Gunler = await db.Tercihler.Where(t => t.PersonelId == ben && t.Tarih >= bas && t.Tarih < bit).OrderBy(t => t.Tarih).Select(t => new { t.Tarih, t.Tur }).ToListAsync(),
                Sinir = NobetServisi.TercihSiniri,
                Kilitli = cizelge is CizelgeDurumu.Yayinda or CizelgeDurumu.Kapali,
                Tatiller = await db.Tatiller.Where(t => t.Tarih >= bas && t.Tarih < bit).Select(t => new { t.Tarih, t.Ad, t.YarimGun }).ToListAsync(),
            });
        });

        api.MapPut("/tercihler", async (TercihIstegi r, ClaimsPrincipal u, NobetDbContext db, NobetServisi s) =>
        {
            var p = await db.Personeller.FirstAsync(x => x.Id == Ben(u));
            await s.TercihKaydetAsync(p, r);
            return Results.Ok(new { Mesaj = $"{r.Gunler.Count} günlük tercih kaydedildi." });
        });

        // ---------- İzin ----------
        api.MapGet("/izinler", async (int? birimId, ClaimsPrincipal u, NobetDbContext db) =>
        {
            var k = u.KisitliBirim();
            var ben = u.IsInRole(Roller.Personel) ? u.PersonelId() : null;
            if (birimId is { } b && !u.BirimeErisebilir(b)) return Yasak();
            return Results.Ok(await db.Izinler.Where(i => (k == null || i.Personel!.BirimId == k) && (birimId == null || i.Personel!.BirimId == birimId) && (ben == null || i.PersonelId == ben)
                    && i.Bitis >= DateOnly.FromDateTime(DateTime.Today).AddMonths(-2))
                .OrderBy(i => i.Durum != TalepDurumu.Bekliyor).ThenBy(i => i.Baslangic)
                .Select(i => new { i.Id, i.PersonelId, i.Personel!.AdSoyad, i.Personel.Unvan, i.Baslangic, i.Bitis, i.Tur, i.Durum, i.Aciklama, i.KararVeren, i.RedNedeni, i.TalepZamani }).ToListAsync());
        });

        api.MapPost("/izinler", async (IzinIstegi r, ClaimsPrincipal u, NobetDbContext db, NobetServisi s) =>
        {
            int personelId;
            if (u.IsInRole(Roller.Personel)) personelId = Ben(u);
            else if (u.IsInRole(Roller.Sorumlu) && r.PersonelId is { } pid)
            {
                var p = await db.Personeller.FindAsync(pid);
                if (p is null) return Results.NotFound();
                if (!u.BirimeErisebilir(p.BirimId)) return Yasak();
                personelId = pid;
            }
            else return Results.Problem("Personel seçilmeli.", statusCode: 400);
            var i = await s.IzinTalepAsync(personelId, r);
            return Results.Ok(new { i.Id, Mesaj = "İzin talebi oluşturuldu; sorumlu onayı bekleniyor." });
        });

        api.MapPost("/izinler/{id:int}/karar", async (int id, KararIstegi r, ClaimsPrincipal u, NobetDbContext db, NobetServisi s) =>
        {
            var i = await db.Izinler.Include(x => x.Personel).FirstOrDefaultAsync(x => x.Id == id);
            if (i is null) return Results.NotFound();
            if (!u.BirimeErisebilir(i.Personel!.BirimId)) return Yasak();
            var (_, bos) = await s.IzinKararAsync(i, r, u.Ad());
            return Results.Ok(new { Mesaj = r.Onay ? "İzin onaylandı." + (bos > 0 ? $" Taslak çizelgede {bos} görev boşaltıldı; yeniden oluşturun." : "") : "İzin reddedildi." });
        }).RequireAuthorization(Politikalar.CizelgeYonetim);

        // ---------- Nöbet değişimi ----------
        api.MapGet("/degisimler", async (ClaimsPrincipal u, NobetDbContext db) =>
        {
            var k = u.KisitliBirim();
            var ben = u.IsInRole(Roller.Personel) ? u.PersonelId() : null;
            var l = await db.Degisimler.Where(d => (k == null || d.TalepEden!.BirimId == k) && (ben == null || d.TalepEdenId == ben || d.KarsiTarafId == ben))
                .OrderByDescending(d => d.TalepZamani).Take(200)
                .Select(d => new
                {
                    d.Id, d.Durum, d.TalepZamani, d.YanitZamani, d.KararZamani, d.KararVeren, d.Aciklama, d.RedNedeni,
                    d.TalepEdenId, TalepEden = d.TalepEden!.AdSoyad, d.KarsiTarafId, KarsiTaraf = d.KarsiTaraf!.AdSoyad,
                    Verilen = db.Atamalar.Where(a => a.Id == d.VerilenAtamaId).Select(a => new { a.Tarih, a.Tur }).First(),
                    Alinan = db.Atamalar.Where(a => a.Id == d.AlinanAtamaId).Select(a => new { a.Tarih, a.Tur }).FirstOrDefault(),
                }).ToListAsync();
            return Results.Ok(l);
        });

        api.MapPost("/degisimler", async (DegisimIstegi r, ClaimsPrincipal u, NobetServisi s) =>
        {
            var d = await s.DegisimTalepAsync(Ben(u), r);
            return Results.Ok(new { d.Id, Mesaj = "Talep gönderildi: önce karşı taraf, sonra sorumlu onaylayacak. Kurallara uygun." });
        });

        api.MapPost("/degisimler/{id:int}/yanit", async (int id, KararIstegi r, ClaimsPrincipal u, NobetServisi s) =>
        {
            var d = await s.DegisimGetirAsync(id);
            if (d.KarsiTarafId != u.PersonelId()) return Yasak("Bu talebe yalnızca karşı taraf yanıt verebilir.");
            await s.DegisimYanitAsync(d, r.Onay);
            return Results.Ok(new { Mesaj = r.Onay ? "Kabul ettiniz; sorumlu onayı bekleniyor." : "Talebi reddettiniz." });
        });

        api.MapPost("/degisimler/{id:int}/karar", async (int id, KararIstegi r, ClaimsPrincipal u, NobetDbContext db, NobetServisi s) =>
        {
            var d = await s.DegisimGetirAsync(id);
            var birim = await db.Cizelgeler.Where(c => c.Id == d.CizelgeId).Select(c => c.BirimId).FirstAsync();
            if (!u.BirimeErisebilir(birim)) return Yasak();
            await s.DegisimKararAsync(d, r, u.Ad());
            return Results.Ok(new { Mesaj = r.Onay ? "Değişim onaylandı; çizelge güncellendi." : "Değişim reddedildi." });
        }).RequireAuthorization(Politikalar.CizelgeYonetim);

        api.MapPost("/degisimler/{id:int}/iptal", async (int id, ClaimsPrincipal u, NobetServisi s) =>
        {
            var d = await s.DegisimGetirAsync(id);
            if (d.TalepEdenId != u.PersonelId()) return Yasak("Talebi yalnızca talep eden iptal edebilir.");
            await s.DegisimIptalAsync(d);
            return Results.Ok(new { Mesaj = "Talep iptal edildi." });
        });

        // ---------- Raporlar (SQL Server saklı yordamları) ----------
        var rapor = api.MapGroup("/raporlar").RequireAuthorization(Politikalar.Rapor);
        static async Task<IResult> Sp(NobetDbContext db, string ad, object prm)
        {
            var baglanti = db.Database.GetDbConnection();
            var satirlar = await baglanti.QueryAsync(ad, prm, commandType: CommandType.StoredProcedure, commandTimeout: 60);
            return Results.Ok(satirlar);
        }
        rapor.MapGet("/yuk", (int yil, ClaimsPrincipal u, NobetDbContext db) => Sp(db, "rapor.sp_YukDagilimi", new { Yil = yil, BirimId = u.KisitliBirim() }));
        rapor.MapGet("/adalet", (int yil, ClaimsPrincipal u, NobetDbContext db) => Sp(db, "rapor.sp_AdaletOzeti", new { Yil = yil, BirimId = u.KisitliBirim() }));
        rapor.MapGet("/degisim", (int yil, ClaimsPrincipal u, NobetDbContext db) => Sp(db, "rapor.sp_DegisimIstatistik", new { Yil = yil, BirimId = u.KisitliBirim() }));
        rapor.MapGet("/denetim/{cizelgeId:int}", async (int cizelgeId, ClaimsPrincipal u, NobetDbContext db) =>
        {
            var c = await db.Cizelgeler.FindAsync(cizelgeId);
            if (c is null) return Results.NotFound();
            if (!u.BirimeErisebilir(c.BirimId)) return Yasak();
            return await Sp(db, "rapor.sp_KuralDenetimi", new { CizelgeId = cizelgeId });
        });
    }
}
