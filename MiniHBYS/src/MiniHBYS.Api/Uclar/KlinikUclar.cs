using System.Globalization;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using MiniHBYS.Api.Entegrasyon;
using MiniHBYS.Api.Guvenlik;
using MiniHBYS.Api.Servisler;
using MiniHBYS.Api.Veri;
using MiniHBYS.Contracts.Medula;
using MiniHBYS.Core;
using MiniHBYS.Core.Faturalama;

namespace MiniHBYS.Api.Uclar;

public static class KlinikUclar
{
    private static IResult Hata(string alan, string mesaj) =>
        Results.ValidationProblem(new Dictionary<string, string[]> { [alan] = [mesaj] });

    public static void MapKlinikUclar(this IEndpointRouteBuilder app)
    {
        // ---------------- Referans ----------------
        var r = app.MapGroup("/api/referans").WithTags("Referans");
        r.MapGet("/branslar", (HbysDbContext db) => db.Branslar.AsNoTracking().OrderBy(b => b.Ad).ToListAsync());
        r.MapGet("/hekimler", (HbysDbContext db, string? brans) => db.Hekimler.AsNoTracking()
            .Where(h => brans == null || h.BransKodu == brans)
            .Select(h => new { h.Id, AdSoyad = "Dr. " + h.Ad + " " + h.Soyad, h.BransKodu, h.TescilNo }).ToListAsync());
        r.MapGet("/icd10", (HbysDbContext db, string? q) => db.Icd10Kodlari.AsNoTracking()
            .Where(x => q == null || x.Kod.StartsWith(q) || x.Ad.Contains(q))
            .OrderBy(x => x.Kod).Take(20).ToListAsync());
        r.MapGet("/sut", (HbysDbContext db, string? q) => db.SutIslemleri.AsNoTracking()
            .Where(x => q == null || x.Kod.StartsWith(q) || x.Ad.Contains(q))
            .OrderBy(x => x.Kod).Take(30).ToListAsync());
        r.MapGet("/loinc", (HbysDbContext db) => db.LoincTestleri.AsNoTracking().ToListAsync());
        r.MapGet("/kurallar", () => FaturaDenetimServisi.KuralMotoru.Kurallar.Select(k => new { k.Kod, k.Ad }));
        r.MapGet("/tesis", (IOptions<TesisAyarlari> t) => t.Value);

        // ---------------- Hasta ----------------
        var h = app.MapGroup("/api/hastalar").WithTags("Hasta").RequireAuthorization(Politikalar.HastaGoruntule);

        h.MapGet("/", async (HbysDbContext db, string? q) =>
        {
            q = q?.Trim();
            if (string.IsNullOrEmpty(q) || q.Length < 2) return Results.Ok(Array.Empty<HastaOzetDto>());
            var sorgu = db.Hastalar.AsNoTracking();
            sorgu = q.All(char.IsAsciiDigit)
                ? sorgu.Where(x => x.Tckn.StartsWith(q))
                : sorgu.Where(x => (x.Ad + " " + x.Soyad).Contains(q) || x.Soyad.StartsWith(q));
            var liste = await sorgu.OrderBy(x => x.Soyad).ThenBy(x => x.Ad).Take(20).ToListAsync();
            return Results.Ok(liste.Select(x => x.Dto()));
        });

        h.MapGet("/{id:int}", async (int id, HbysDbContext db) =>
        {
            var hasta = await db.Hastalar.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
            if (hasta is null) return Results.NotFound();
            var gecmis = await db.Basvurular.AsNoTracking().Where(b => b.HastaId == id)
                .OrderByDescending(b => b.BasvuruZamani).Take(10)
                .Select(b => new { b.Id, b.ProtokolNo, b.BasvuruZamani, BransAdi = b.Brans!.Ad, b.Durum,
                    Tanilar = b.Tanilar.Select(t => t.Icd10Kodu + " " + t.Icd10!.Ad).ToList() })
                .ToListAsync();
            return Results.Ok(new { Hasta = hasta.Dto(), SonBasvurular = gecmis });
        });

        h.MapPost("/", async (HastaKayitIstegi g, HbysDbContext db, DenetimServisi denetim) =>
        {
            if (!Tckn.GecerliMi(g.Tckn)) return Hata("tckn", "T.C. kimlik numarası geçersiz (algoritma kontrolü).");
            if (string.IsNullOrWhiteSpace(g.Ad) || string.IsNullOrWhiteSpace(g.Soyad)) return Hata("ad", "Ad ve soyad zorunlu.");
            if (g.DogumTarihi > DateOnly.FromDateTime(DateTime.Today) || g.DogumTarihi.Year < 1900) return Hata("dogumTarihi", "Doğum tarihi geçersiz.");
            if (await db.Hastalar.AnyAsync(x => x.Tckn == g.Tckn)) return Hata("tckn", "Bu T.C. kimlik numarasıyla kayıtlı hasta var.");

            var tr = CultureInfo.GetCultureInfo("tr-TR");
            var hasta = new Hasta
            {
                Tckn = g.Tckn, Ad = g.Ad.Trim().ToUpper(tr), Soyad = g.Soyad.Trim().ToUpper(tr),
                DogumTarihi = g.DogumTarihi, Cinsiyet = g.Cinsiyet, Guvence = g.Guvence, Telefon = g.Telefon,
                KayitZamani = DateTime.Now,
            };
            db.Hastalar.Add(hasta);
            await db.SaveChangesAsync();
            await denetim.YazAsync("HASTA_KAYIT", "Hasta", hasta.Id);
            return Results.Created($"/api/hastalar/{hasta.Id}", hasta.Dto());
        }).RequireAuthorization(Politikalar.HastaKayit);

        // ---------------- Başvuru ----------------
        var b = app.MapGroup("/api/basvurular").WithTags("Başvuru");

        b.MapGet("/", async (HbysDbContext db, ClaimsPrincipal u, DateOnly? tarih, string? brans, BasvuruDurumu? durum) =>
        {
            var gun = (tarih ?? DateOnly.FromDateTime(DateTime.Today)).ToDateTime(TimeOnly.MinValue);
            var sorgu = db.Basvurular.AsNoTracking()
                .Where(x => x.BasvuruZamani >= gun && x.BasvuruZamani < gun.AddDays(1));
            if (brans is not null) sorgu = sorgu.Where(x => x.BransKodu == brans);
            // Hekim rolü: yalnızca kendisine atanmış başvurular (bilmesi gereken kadar).
            if (u.IsInRole(Roller.Hekim)) { var hid = u.HekimId(); sorgu = sorgu.Where(x => x.HekimId == hid); }
            if (durum is not null) sorgu = sorgu.Where(x => x.Durum == durum);
            return await sorgu.OrderBy(x => x.BasvuruZamani)
                .Select(x => new BasvuruListeDto(x.Id, x.ProtokolNo, x.BasvuruZamani, x.Durum,
                    x.HastaId, x.Hasta!.Ad + " " + x.Hasta.Soyad, x.Hasta.Tckn, x.Hasta.Guvence,
                    x.BransKodu, x.Brans!.Ad, "Dr. " + x.Hekim!.Ad + " " + x.Hekim.Soyad,
                    x.ProvizyonDurumu, x.ProvizyonTakipNo))
                .ToListAsync();
        });

        b.MapGet("/{id:int}", async (int id, HbysDbContext db) =>
        {
            var basvuru = await FaturaDenetimServisi.TamBasvuru(db.Basvurular.AsNoTracking()).FirstOrDefaultAsync(x => x.Id == id);
            return basvuru is null ? Results.NotFound() : Results.Ok(basvuru.Dto());
        });

        b.MapPost("/", async (BasvuruAcIstegi g, HbysDbContext db, IMedulaIstemcisi medula,
            IOptions<TesisAyarlari> tesis, DenetimServisi denetim, CancellationToken ct) =>
        {
            var hasta = await db.Hastalar.FindAsync([g.HastaId], ct);
            if (hasta is null) return Hata("hastaId", "Hasta bulunamadı.");
            var hekim = await db.Hekimler.FirstOrDefaultAsync(x => x.Id == g.HekimId, ct);
            if (hekim is null || hekim.BransKodu != g.BransKodu) return Hata("hekimId", "Hekim bu branşta çalışmıyor.");
            if (await db.Basvurular.AnyAsync(x => x.HastaId == hasta.Id && x.BransKodu == g.BransKodu
                    && x.Durum == BasvuruDurumu.Acik && x.BasvuruZamani >= DateTime.Today, ct))
                return Hata("bransKodu", "Hastanın bu branşta bugün açık bir başvurusu zaten var.");

            var simdi = DateTime.Now;
            var basvuru = new Basvuru
            {
                ProtokolNo = await Sira.ProtokolNoAsync(db, simdi, ct),
                HastaId = hasta.Id, BransKodu = g.BransKodu, HekimId = hekim.Id, BasvuruZamani = simdi,
                ProvizyonDurumu = hasta.Guvence == SosyalGuvence.SGK ? ProvizyonDurumu.Bekliyor : ProvizyonDurumu.Gerekmiyor,
            };
            // Muayene hizmeti başvuruyla birlikte otomatik eklenir (HBYS'lerdeki yaygın davranış).
            basvuru.Istemler.Add(new HizmetIstemi { SutKodu = ReferansVeri.MuayeneSutKodu, IstemZamani = simdi });
            db.Basvurular.Add(basvuru);
            await db.SaveChangesAsync(ct);
            await denetim.YazAsync("BASVURU_AC", "Basvuru", basvuru.Id, new { basvuru.ProtokolNo, g.BransKodu, g.HekimId }, ct);

            if (basvuru.ProvizyonDurumu == ProvizyonDurumu.Bekliyor)
                await ProvizyonAlAsync(basvuru, hasta, hekim, medula, tesis.Value, db, denetim, ct);

            return Results.Created($"/api/basvurular/{basvuru.Id}", new { basvuru.Id, basvuru.ProtokolNo, basvuru.ProvizyonDurumu, basvuru.ProvizyonTakipNo, basvuru.ProvizyonMesaji });
        }).RequireAuthorization(Politikalar.HastaKayit);

        b.MapPost("/{id:int}/provizyon", async (int id, HbysDbContext db, IMedulaIstemcisi medula,
            IOptions<TesisAyarlari> tesis, DenetimServisi denetim, CancellationToken ct) =>
        {
            var basvuru = await db.Basvurular.Include(x => x.Hasta).Include(x => x.Hekim).FirstOrDefaultAsync(x => x.Id == id, ct);
            if (basvuru is null) return Results.NotFound();
            if (basvuru.ProvizyonDurumu == ProvizyonDurumu.Alindi) return Hata("provizyon", "Provizyon zaten alınmış.");
            if (basvuru.Hasta!.Guvence != SosyalGuvence.SGK) return Hata("provizyon", "SGK dışı hasta için provizyon gerekmez.");
            await ProvizyonAlAsync(basvuru, basvuru.Hasta, basvuru.Hekim!, medula, tesis.Value, db, denetim, ct);
            return Results.Ok(new { basvuru.Id, basvuru.ProvizyonDurumu, basvuru.ProvizyonTakipNo, basvuru.ProvizyonMesaji });
        }).RequireAuthorization(Politikalar.HastaKayit);

        b.MapPut("/{id:int}/muayene", async (int id, MuayeneIstegi g, HbysDbContext db, DenetimServisi denetim) =>
        {
            var basvuru = await db.Basvurular.Include(x => x.Muayene).FirstOrDefaultAsync(x => x.Id == id);
            if (basvuru is null) return Results.NotFound();
            if (basvuru.Durum == BasvuruDurumu.Faturalandi) return Hata("durum", "Faturalanmış başvuru değiştirilemez.");
            basvuru.Muayene ??= new Muayene();
            basvuru.Muayene.Sikayet = g.Sikayet; basvuru.Muayene.Hikaye = g.Hikaye;
            basvuru.Muayene.Bulgu = g.Bulgu; basvuru.Muayene.Plan = g.Plan;
            basvuru.Muayene.GuncellemeZamani = DateTime.Now;
            await db.SaveChangesAsync();
            await denetim.YazAsync("MUAYENE_KAYDET", "Basvuru", id);
            return Results.NoContent();
        }).RequireAuthorization(Politikalar.Klinik).AddEndpointFilter<HekimSahiplikFiltresi>();

        b.MapPost("/{id:int}/tanilar", async (int id, TaniEkleIstegi g, HbysDbContext db, DenetimServisi denetim) =>
        {
            var basvuru = await db.Basvurular.Include(x => x.Tanilar).FirstOrDefaultAsync(x => x.Id == id);
            if (basvuru is null) return Results.NotFound();
            if (basvuru.Durum == BasvuruDurumu.Faturalandi) return Hata("durum", "Faturalanmış başvuru değiştirilemez.");
            if (!await db.Icd10Kodlari.AnyAsync(x => x.Kod == g.Icd10Kodu)) return Hata("icd10Kodu", "ICD-10 kodu bulunamadı.");
            if (basvuru.Tanilar.Any(t => t.Icd10Kodu == g.Icd10Kodu)) return Hata("icd10Kodu", "Bu tanı zaten ekli.");
            var tani = new Tani { BasvuruId = id, Icd10Kodu = g.Icd10Kodu, Tip = g.Tip, EklenmeZamani = DateTime.Now };
            db.Tanilar.Add(tani);
            await db.SaveChangesAsync();
            await denetim.YazAsync("TANI_EKLE", "Basvuru", id, new { g.Icd10Kodu, g.Tip });
            return Results.Ok(new { tani.Id });
        }).RequireAuthorization(Politikalar.Klinik).AddEndpointFilter<HekimSahiplikFiltresi>();

        b.MapDelete("/{id:int}/tanilar/{taniId:int}", async (int id, int taniId, HbysDbContext db, DenetimServisi denetim) =>
        {
            var tani = await db.Tanilar.FirstOrDefaultAsync(x => x.Id == taniId && x.BasvuruId == id);
            if (tani is null) return Results.NotFound();
            db.Tanilar.Remove(tani);
            await db.SaveChangesAsync();
            await denetim.YazAsync("TANI_SIL", "Basvuru", id, new { tani.Icd10Kodu });
            return Results.NoContent();
        }).RequireAuthorization(Politikalar.Klinik).AddEndpointFilter<HekimSahiplikFiltresi>();

        b.MapPost("/{id:int}/istemler", async (int id, IstemEkleIstegi g, HbysDbContext db, DenetimServisi denetim) =>
        {
            var basvuru = await db.Basvurular.FindAsync(id);
            if (basvuru is null) return Results.NotFound();
            if (basvuru.Durum == BasvuruDurumu.Faturalandi) return Hata("durum", "Faturalanmış başvuru değiştirilemez.");
            if (g.Adet is < 1 or > 10) return Hata("adet", "Adet 1-10 arasında olmalı.");
            if (!await db.SutIslemleri.AnyAsync(x => x.Kod == g.SutKodu)) return Hata("sutKodu", "SUT kodu bulunamadı.");
            var istem = new HizmetIstemi { BasvuruId = id, SutKodu = g.SutKodu, Adet = g.Adet, Endikasyon = g.Endikasyon?.Trim(), IstemZamani = DateTime.Now };
            db.HizmetIstemleri.Add(istem);
            await db.SaveChangesAsync();
            await denetim.YazAsync("ISTEM_EKLE", "Basvuru", id, new { g.SutKodu, g.Adet });
            return Results.Ok(new { istem.Id });
        }).RequireAuthorization(Politikalar.Klinik).AddEndpointFilter<HekimSahiplikFiltresi>();

        b.MapDelete("/{id:int}/istemler/{istemId:int}", async (int id, int istemId, HbysDbContext db, DenetimServisi denetim) =>
        {
            var istem = await db.HizmetIstemleri.Include(x => x.Sonuclar).FirstOrDefaultAsync(x => x.Id == istemId && x.BasvuruId == id);
            if (istem is null) return Results.NotFound();
            if (istem.Sonuclar.Count > 0) return Hata("istem", "Sonucu girilmiş istem iptal edilemez.");
            istem.Iptal = true; // fiziksel silme yok — iz kalsın
            await db.SaveChangesAsync();
            await denetim.YazAsync("ISTEM_IPTAL", "Basvuru", id, new { istem.SutKodu });
            return Results.NoContent();
        }).RequireAuthorization(Politikalar.Klinik).AddEndpointFilter<HekimSahiplikFiltresi>();

        b.MapPost("/{id:int}/muayene-tamamla", async (int id, HbysDbContext db, ENabizPaketUretici paket, DenetimServisi denetim) =>
        {
            var basvuru = await FaturaDenetimServisi.TamBasvuru(db.Basvurular).FirstOrDefaultAsync(x => x.Id == id);
            if (basvuru is null) return Results.NotFound();
            if (basvuru.Durum != BasvuruDurumu.Acik) return Hata("durum", "Yalnızca açık başvurunun muayenesi tamamlanabilir.");
            if (basvuru.Tanilar.Count == 0) return Hata("tanilar", "Muayeneyi tamamlamak için en az bir tanı gerekli.");

            await using var tx = await db.Database.BeginTransactionAsync();
            basvuru.Durum = BasvuruDurumu.MuayeneTamamlandi;
            // Outbox: e-Nabız paketi iş kaydıyla AYNI transaction'da yazılır.
            db.ENabizPaketleri.Add(ENabizPaketUretici.YeniPaket(id, ENabizPaketUretici.Muayene, paket.MuayenePaketi(basvuru), DateTime.Now));
            await db.SaveChangesAsync();
            await denetim.YazAsync("MUAYENE_TAMAMLA", "Basvuru", id);
            await tx.CommitAsync();
            return Results.NoContent();
        }).RequireAuthorization(Politikalar.Klinik).AddEndpointFilter<HekimSahiplikFiltresi>();

        b.MapGet("/{id:int}/fatura-denetimi", async (int id, FaturaDenetimServisi fds) =>
        {
            var (basvuru, sonuc) = await fds.DenetleAsync(id);
            return basvuru is null ? Results.NotFound() : Results.Ok(sonuc!.Dto());
        }).RequireAuthorization(Politikalar.FaturaGoruntule);

        b.MapPost("/{id:int}/faturala", async (int id, HbysDbContext db, FaturaDenetimServisi fds, ENabizPaketUretici paket, DenetimServisi denetim) =>
        {
            var basvuru = await FaturaDenetimServisi.TamBasvuru(db.Basvurular).FirstOrDefaultAsync(x => x.Id == id);
            if (basvuru is null) return Results.NotFound();
            if (basvuru.Durum == BasvuruDurumu.Faturalandi) return Hata("durum", "Başvuru zaten faturalanmış.");
            if (basvuru.Durum != BasvuruDurumu.MuayeneTamamlandi) return Hata("durum", "Önce muayene tamamlanmalı.");

            var sonuc = fds.Denetle(basvuru);
            if (!sonuc.FaturalanabilirMi)
            {
                await denetim.YazAsync("FATURA_ENGELLENDI", "Basvuru", id, new { Kurallar = sonuc.Bulgular.Select(x => x.KuralKodu) });
                return Results.UnprocessableEntity(sonuc.Dto());
            }

            await using var tx = await db.Database.BeginTransactionAsync();
            var simdi = DateTime.Now;
            basvuru.Durum = BasvuruDurumu.Faturalandi;
            basvuru.FaturaZamani = simdi;
            db.ENabizPaketleri.Add(ENabizPaketUretici.YeniPaket(id, ENabizPaketUretici.Cikis, paket.CikisPaketi(basvuru, simdi), simdi));
            await db.SaveChangesAsync();
            await denetim.YazAsync("FATURALA", "Basvuru", id, new { sonuc.ToplamTutar, Uyarilar = sonuc.Bulgular.Count });
            await tx.CommitAsync();
            return Results.Ok(sonuc.Dto());
        }).RequireAuthorization(Politikalar.Fatura);

        // ---------------- Sonuç girişi ----------------
        var i = app.MapGroup("/api/istemler").WithTags("İstem");

        i.MapPost("/{istemId:int}/sonuclar", async (int istemId, List<SonucGirisi> girisler, HbysDbContext db,
            ENabizPaketUretici paket, DenetimServisi denetim) =>
        {
            var istem = await db.HizmetIstemleri.Include(x => x.SutIslem).Include(x => x.Sonuclar)
                .FirstOrDefaultAsync(x => x.Id == istemId);
            if (istem is null) return Results.NotFound();
            if (istem.SutIslem!.Kategori != IslemKategorisi.Laboratuvar) return Hata("istem", "Bu istem laboratuvar tetkiki değil.");
            if (istem.Sonuclar.Count > 0) return Hata("istem", "Sonuçlar zaten girilmiş.");
            if (girisler.Count == 0) return Hata("sonuclar", "En az bir sonuç girilmeli.");
            var gecersiz = girisler.Select(x => x.LoincKodu).Except(istem.SutIslem.LoincKodlari).ToList();
            if (gecersiz.Count > 0) return Hata("loincKodu", $"Bu tetkike ait olmayan LOINC kodu: {string.Join(", ", gecersiz)}");

            var testler = await db.LoincTestleri.Where(x => istem.SutIslem.LoincKodlari.Contains(x.Kod)).ToDictionaryAsync(x => x.Kod);
            var simdi = DateTime.Now;
            foreach (var g in girisler)
            {
                var (refDisi, panik) = LabDegerlendirme.Degerlendir(testler[g.LoincKodu], g.Deger);
                istem.Sonuclar.Add(new LabSonuc { LoincKodu = g.LoincKodu, LoincTest = testler[g.LoincKodu], Deger = g.Deger, SonucZamani = simdi, ReferansDisi = refDisi, Panik = panik });
            }

            var basvuru = await FaturaDenetimServisi.TamBasvuru(db.Basvurular).FirstAsync(x => x.Id == istem.BasvuruId);
            await using var tx = await db.Database.BeginTransactionAsync();
            await db.SaveChangesAsync();
            db.ENabizPaketleri.Add(ENabizPaketUretici.YeniPaket(basvuru.Id, ENabizPaketUretici.LabSonuc, paket.LabSonucPaketi(basvuru, istem), simdi));
            await db.SaveChangesAsync();
            var panikler = istem.Sonuclar.Where(x => x.Panik).Select(x => x.LoincKodu).ToList();
            await denetim.YazAsync(panikler.Count > 0 ? "PANIK_DEGER" : "SONUC_GIR", "Istem", istemId, new { Panik = panikler });
            await tx.CommitAsync();
            return Results.Ok(new { PanikDegerler = panikler });
        }).RequireAuthorization(Politikalar.Klinik).AddEndpointFilter<HekimSahiplikFiltresi>();

        i.MapPost("/{istemId:int}/rapor", async (int istemId, RaporGirisi g, HbysDbContext db, DenetimServisi denetim) =>
        {
            var istem = await db.HizmetIstemleri.Include(x => x.SutIslem).FirstOrDefaultAsync(x => x.Id == istemId);
            if (istem is null) return Results.NotFound();
            if (istem.SutIslem!.Kategori != IslemKategorisi.Goruntuleme) return Hata("istem", "Bu istem görüntüleme işlemi değil.");
            if (string.IsNullOrWhiteSpace(g.Rapor)) return Hata("rapor", "Rapor metni boş olamaz.");
            istem.SonucRaporu = g.Rapor.Trim();
            await db.SaveChangesAsync();
            await denetim.YazAsync("RAPOR_GIR", "Istem", istemId);
            return Results.NoContent();
        }).RequireAuthorization(Politikalar.Klinik).AddEndpointFilter<HekimSahiplikFiltresi>();
    }

    private static async Task ProvizyonAlAsync(Basvuru basvuru, Hasta hasta, Hekim hekim, IMedulaIstemcisi medula,
        TesisAyarlari tesis, HbysDbContext db, DenetimServisi denetim, CancellationToken ct)
    {
        var sonuc = await medula.ProvizyonAlAsync(new ProvizyonGirisDVO
        {
            hastaTCKimlikNo = hasta.Tckn,
            saglikTesisKodu = tesis.Kodu,
            bransKodu = basvuru.BransKodu,
            provizyonTipi = "N",
            tedaviTuru = "A",
            provizyonTarihi = DateTime.Now.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture),
            doktorTescilNo = hekim.TescilNo,
        }, ct);

        basvuru.ProvizyonDurumu = sonuc.Basarili ? ProvizyonDurumu.Alindi : ProvizyonDurumu.Basarisiz;
        basvuru.ProvizyonTakipNo = sonuc.Basarili ? sonuc.TakipNo : null;
        basvuru.ProvizyonMesaji = $"[{sonuc.Kod}] {sonuc.Mesaj}";
        await db.SaveChangesAsync(ct);
        await denetim.YazAsync(sonuc.Basarili ? "PROVIZYON_ALINDI" : "PROVIZYON_HATA", "Basvuru", basvuru.Id,
            new { sonuc.Kod, sonuc.GeciciHata }, ct);
    }
}
