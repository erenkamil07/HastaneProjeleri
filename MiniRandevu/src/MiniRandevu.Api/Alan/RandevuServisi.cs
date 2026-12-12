using System.Collections.Concurrent;
using Microsoft.EntityFrameworkCore;
using MiniRandevu.Api.Veri;

namespace MiniRandevu.Api.Alan;

public sealed class IslemHatasi(int durum, string mesaj, string? kod = null, object? ek = null) : Exception(mesaj)
{
    public int Durum => durum;
    public string? Kod => kod;
    public object? Ek => ek;
}

public static class Takvim
{
    public static bool IsGunu(DateOnly d) => d.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday);

    /// <summary>08:00–12:00 ve 13:00–17:00.</summary>
    public static IEnumerable<DateTime> Slotlar(DateOnly gun, int slotDakika)
    {
        foreach (var (bas, son) in new[] { (8, 12), (13, 17) })
            for (var t = gun.ToDateTime(new TimeOnly(bas, 0)); t < gun.ToDateTime(new TimeOnly(son, 0)); t = t.AddMinutes(slotDakika))
                yield return t;
    }

    public static bool SlotMu(DateTime z, int slotDakika) => Slotlar(DateOnly.FromDateTime(z), slotDakika).Contains(z);

    public static IEnumerable<DateOnly> IsGunleri(DateOnly bas, int adet)
    {
        for (var d = bas; adet > 0; d = d.AddDays(1))
            if (IsGunu(d)) { adet--; yield return d; }
    }
}

/// <summary>Ayrıştırılmış model parametreleri sürüm Id'sine göre önbellekte (JSON her istekte çözülmesin).</summary>
public sealed class ModelOnbellek
{
    private readonly ConcurrentDictionary<int, LojistikModel> _m = new();
    public LojistikModel Al(int id, string json) => _m.GetOrAdd(id, _ => ModelEgitimi.Yukle(json));
}

public sealed record AktifModel(int Id, string Ad, LojistikModel Model);

public sealed record RandevuVerIstegi(int HastaId, int DoktorId, DateTime Zaman, RandevuKanali Kanal);
public sealed record DurumIstegi(RandevuDurumu Durum, string? Neden);
public sealed record HatirlatmaIstegi(HatirlatmaTuru Tur, HatirlatmaSonucu Sonuc, string? Not);

public sealed class RandevuServisi(RandevuDbContext db, TimeProvider zaman, ModelOnbellek onbellek)
{
    public const double EkGelisOlasiligi = 0.9;
    public const int GunlukEnFazlaEk = 6;

    public DateTime Simdi => zaman.GetLocalNow().DateTime;
    public DateOnly Bugun => DateOnly.FromDateTime(Simdi);

    // ---------------- Model ----------------
    public async Task<AktifModel?> AktifModelAsync()
    {
        var m = await db.ModelSurumleri.AsNoTracking().Where(x => x.Aktif).Select(x => new { x.Id, x.Ad, x.ParametreJson }).FirstOrDefaultAsync();
        return m is null ? null : new AktifModel(m.Id, m.Ad, onbellek.Al(m.Id, m.ParametreJson));
    }

    public IQueryable<RandevuKaydi> Kayitlar(IQueryable<Randevu> q) => q.Select(r => new RandevuKaydi(
        r.Id, r.HastaId, r.Zaman, r.OlusturmaZamani, r.Kanal, r.IlkMuayene, r.Durum,
        r.Doktor!.Poliklinik!.Kod, r.Hasta!.DogumTarihi, r.Hasta.MesafeKm, r.Hatirlatmalar.Any()));

    public async Task<GecmisIndeksi> GecmisAsync(IEnumerable<int> hastaIdleri)
    {
        var idler = hastaIdleri.Distinct().ToList();
        var s = await db.Randevular.AsNoTracking()
            .Where(r => idler.Contains(r.HastaId) && (r.Durum == RandevuDurumu.Geldi || r.Durum == RandevuDurumu.Gelmedi))
            .Select(r => new { r.HastaId, r.Zaman, r.Durum }).ToListAsync();
        return new GecmisIndeksi(s.Select(x => (x.HastaId, x.Zaman, x.Durum == RandevuDurumu.Gelmedi)));
    }

    /// <summary>
    /// Planlı randevular için canlı tahmin (geçmiş: şu ana kadar sonuçlananlar). kaydet=true ise, sonuç belli olmadan
    /// önceki son tahmin olarak randevuya yazılır; izleme raporu bu değeri gerçekleşenle karşılaştırır.
    /// </summary>
    public async Task<Dictionary<int, Tahmin>> TahminlerAsync(IReadOnlyList<RandevuKaydi> kayitlar, bool kaydet = true)
    {
        var sonuc = new Dictionary<int, Tahmin>();
        var aday = kayitlar.Where(k => k.Durum == RandevuDurumu.Planli && ModelEgitimi.Modellenir(k.Kanal)).ToList();
        if (aday.Count == 0) return sonuc;
        var model = await AktifModelAsync();
        if (model is null) return sonuc;
        var gecmis = await GecmisAsync(aday.Select(k => k.HastaId));
        var simdi = Simdi;
        foreach (var k in aday)
            sonuc[k.Id] = RiskPolitikasi.Acikla(model.Model, ModelEgitimi.Girdi(k, gecmis, simdi < k.Zaman ? simdi : k.Zaman));

        if (kaydet)
        {
            var idler = aday.Select(k => k.Id).ToList();
            var mevcut = await db.Randevular.AsNoTracking().Where(r => idler.Contains(r.Id))
                .Select(r => new { r.Id, r.RiskSkoru, r.ModelSurumuId }).ToListAsync();
            foreach (var m in mevcut)
            {
                var p = sonuc[m.Id].Risk;
                if (m.ModelSurumuId == model.Id && m.RiskSkoru is { } eski && Math.Abs(eski - p) < 0.0005) continue;
                await db.Randevular.Where(r => r.Id == m.Id && r.Durum == RandevuDurumu.Planli).ExecuteUpdateAsync(s => s
                    .SetProperty(r => r.RiskSkoru, p).SetProperty(r => r.ModelSurumuId, model.Id).SetProperty(r => r.SkorZamani, simdi));
            }
        }
        return sonuc;
    }

    public async Task<ModelSurumu> EgitAsync(string kullanici)
    {
        var kayitlar = await Kayitlar(db.Randevular.AsNoTracking().Where(r => r.Zaman < Bugun.ToDateTime(TimeOnly.MinValue))).ToListAsync();
        EgitimSonucu s;
        try { s = ModelEgitimi.Egit(kayitlar); }
        catch (InvalidOperationException e) { throw new IslemHatasi(422, e.Message, "VERI_YETERSIZ"); }
        var no = await db.ModelSurumleri.CountAsync() + 1;
        var surum = ModelEgitimi.Surume(s, $"v{no}", kullanici, Simdi);
        db.ModelSurumleri.Add(surum);
        await db.SaveChangesAsync();
        return surum;
    }

    /// <summary>Tek aktif model (filtreli benzersiz indeks). Aktifleştirince gelecekteki tüm planlı randevular yeniden skorlanır.</summary>
    public async Task<int> AktiflestirAsync(int id)
    {
        if (!await db.ModelSurumleri.AnyAsync(m => m.Id == id)) throw new IslemHatasi(404, "Model sürümü bulunamadı.");
        await using (var tx = await db.Database.BeginTransactionAsync())
        {
            await db.ModelSurumleri.Where(m => m.Aktif).ExecuteUpdateAsync(s => s.SetProperty(m => m.Aktif, false));
            await db.ModelSurumleri.Where(m => m.Id == id).ExecuteUpdateAsync(s => s.SetProperty(m => m.Aktif, true));
            await tx.CommitAsync();
        }
        var gelecek = await Kayitlar(db.Randevular.AsNoTracking().Where(r => r.Durum == RandevuDurumu.Planli && r.Zaman >= Bugun.ToDateTime(TimeOnly.MinValue))).ToListAsync();
        return (await TahminlerAsync(gelecek)).Count;
    }

    // ---------------- Randevu işlemleri ----------------
    public async Task<bool> IlkMuayeneMiAsync(int hastaId, int poliklinikId) =>
        !await db.Randevular.AnyAsync(r => r.HastaId == hastaId && r.Doktor!.PoliklinikId == poliklinikId && r.Durum == RandevuDurumu.Geldi);

    public async Task<Randevu> RandevuVerAsync(RandevuVerIstegi g, int? kisitliPoliklinik)
    {
        var doktor = await db.Doktorlar.FindAsync(g.DoktorId) ?? throw new IslemHatasi(404, "Hekim bulunamadı.");
        if (kisitliPoliklinik is { } k && k != doktor.PoliklinikId) throw new IslemHatasi(403, "Bu polikliniğe randevu veremezsiniz.");
        var hasta = await db.Hastalar.FindAsync(g.HastaId) ?? throw new IslemHatasi(404, "Hasta bulunamadı.");
        if (g.Kanal == RandevuKanali.Mhrs) throw new IslemHatasi(400, "MHRS randevuları bakanlık sisteminden gelir; bankoda Telefon, Gişe, Kontrol veya Ek seçin.");
        if (!Takvim.IsGunu(DateOnly.FromDateTime(g.Zaman)) || !Takvim.SlotMu(g.Zaman, doktor.SlotDakika))
            throw new IslemHatasi(400, "Seçilen zaman hekimin çalışma slotlarından biri değil.", "GECERSIZ_SLOT");
        if (g.Zaman <= Simdi) throw new IslemHatasi(400, "Geçmiş bir saate randevu verilemez.", "GECMIS_SLOT");

        var gun = g.Zaman.Date;
        if (await db.Randevular.AnyAsync(r => r.HastaId == hasta.Id && r.Doktor!.PoliklinikId == doktor.PoliklinikId
                && r.Zaman >= gun && r.Zaman < gun.AddDays(1) && (r.Durum == RandevuDurumu.Planli || r.Durum == RandevuDurumu.Geldi)))
            throw new IslemHatasi(409, "Hastanın aynı gün bu poliklinikte zaten randevusu var.", "MUKERRER_RANDEVU");

        var slottakiler = await db.Randevular.Where(r => r.DoktorId == doktor.Id && r.Zaman == g.Zaman
            && r.Durum != RandevuDurumu.IptalHasta && r.Durum != RandevuDurumu.IptalKurum).Select(r => r.Kanal).ToListAsync();
        if (g.Kanal == RandevuKanali.Ek)
        {
            if (!slottakiler.Any(x => x != RandevuKanali.Ek))
                throw new IslemHatasi(409, "Bu slot boş; ek randevu yerine normal randevu verin.", "SLOT_BOS");
            if (slottakiler.Contains(RandevuKanali.Ek)) throw new IslemHatasi(409, "Bu slotta zaten bir ek randevu var.", "EK_DOLU");
            var gunlukEk = await db.Randevular.CountAsync(r => r.DoktorId == doktor.Id && r.Kanal == RandevuKanali.Ek
                && r.Zaman >= gun && r.Zaman < gun.AddDays(1) && r.Durum != RandevuDurumu.IptalHasta && r.Durum != RandevuDurumu.IptalKurum);
            if (gunlukEk >= GunlukEnFazlaEk) throw new IslemHatasi(409, $"Hekimin günlük ek randevu sınırı ({GunlukEnFazlaEk}) doldu.", "EK_SINIRI");
        }
        else if (slottakiler.Any(x => x != RandevuKanali.Ek))
            throw new IslemHatasi(409, "Bu slot dolu.", "SLOT_DOLU");

        var r = new Randevu
        {
            HastaId = hasta.Id, DoktorId = doktor.Id, Zaman = g.Zaman, OlusturmaZamani = Simdi, Kanal = g.Kanal,
            IlkMuayene = await IlkMuayeneMiAsync(hasta.Id, doktor.PoliklinikId), Durum = RandevuDurumu.Planli,
        };
        db.Randevular.Add(r);
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateException e) when (e.InnerException?.Message.Contains("UX_Randevu_Slot") == true)
        { throw new IslemHatasi(409, "Bu slot az önce başka bir hastaya verildi.", "SLOT_DOLU"); }

        await TahminlerAsync(await Kayitlar(db.Randevular.Where(x => x.Id == r.Id)).ToListAsync());
        return r;
    }

    private async Task<Randevu> YukleAsync(int id, int? kisitliPoliklinik)
    {
        var r = await db.Randevular.Include(x => x.Doktor).FirstOrDefaultAsync(x => x.Id == id) ?? throw new IslemHatasi(404, "Randevu bulunamadı.");
        if (kisitliPoliklinik is { } k && k != r.Doktor!.PoliklinikId) throw new IslemHatasi(403, "Bu polikliniğin randevularına erişiminiz yok.");
        return r;
    }

    private async Task KaydetAsync()
    {
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateConcurrencyException) { throw new IslemHatasi(409, "Randevu bu arada başka biri tarafından değiştirildi; listeyi yenileyin.", "ESZAMANLI"); }
    }

    public async Task<Randevu> DurumAsync(int id, DurumIstegi g, string kullanici, int? kisitliPoliklinik)
    {
        var r = await YukleAsync(id, kisitliPoliklinik);
        if (r.Durum != RandevuDurumu.Planli) throw new IslemHatasi(409, $"Randevu zaten '{r.Durum}' durumunda.", "DURUM_KAPALI");
        switch (g.Durum)
        {
            case RandevuDurumu.Geldi when DateOnly.FromDateTime(r.Zaman) > Bugun:
                throw new IslemHatasi(409, "Gelecek günün randevusu 'geldi' işaretlenemez.", "ERKEN");
            case RandevuDurumu.Gelmedi when r.Zaman > Simdi:
                throw new IslemHatasi(409, "Randevu saati gelmeden 'gelmedi' işaretlenemez.", "ERKEN");
            case RandevuDurumu.IptalHasta or RandevuDurumu.IptalKurum when string.IsNullOrWhiteSpace(g.Neden):
                throw new IslemHatasi(422, "İptal nedeni gerekli.", "NEDEN_GEREKLI");
            case RandevuDurumu.Planli:
                throw new IslemHatasi(400, "Geçersiz durum.");
        }
        // Sonuç yazılmadan önce son tahmin kayıtlı olsun (izleme dürüst kalsın).
        if (r.RiskSkoru is null) await TahminlerAsync(await Kayitlar(db.Randevular.Where(x => x.Id == id)).ToListAsync());
        r.Durum = g.Durum;
        r.DurumZamani = Simdi;
        r.DurumKullanici = kullanici;
        r.IptalNedeni = g.Neden;
        await KaydetAsync();
        return r;
    }

    public async Task<(Hatirlatma Kayit, bool SlotBosaldi)> HatirlatmaAsync(int id, HatirlatmaIstegi g, string kullanici, int? kisitliPoliklinik)
    {
        var r = await YukleAsync(id, kisitliPoliklinik);
        if (r.Durum != RandevuDurumu.Planli) throw new IslemHatasi(409, "Yalnız planlı randevular için hatırlatma yapılır.", "DURUM_KAPALI");
        if (r.Zaman <= Simdi) throw new IslemHatasi(409, "Randevu saati geçmiş.", "GECMIS_SLOT");
        if (g.Tur == HatirlatmaTuru.Sms && g.Sonuc == HatirlatmaSonucu.Ulasilamadi)
            throw new IslemHatasi(400, "SMS için sonuç: gönderildi, onayladı veya iptal etti.");
        var h = new Hatirlatma { RandevuId = r.Id, Tur = g.Tur, Sonuc = g.Sonuc, Zaman = Simdi, Kullanici = kullanici, Not = g.Not };
        r.Hatirlatmalar.Add(h);
        var bosaldi = false;
        if (g.Sonuc == HatirlatmaSonucu.IptalEtti)
        {
            if (r.RiskSkoru is null) await TahminlerAsync(await Kayitlar(db.Randevular.Where(x => x.Id == id)).ToListAsync());
            r.Durum = RandevuDurumu.IptalHasta;
            r.DurumZamani = Simdi;
            r.DurumKullanici = kullanici;
            r.IptalNedeni = "Hatırlatmada gelemeyeceğini bildirdi";
            bosaldi = r.Kanal != RandevuKanali.Ek;
        }
        await KaydetAsync();
        return (h, bosaldi);
    }

    /// <summary>
    /// SİMÜLASYON: o güne ait kalan planlı randevuların sonucunu sentetik dünyanın gerçek davranışıyla belirler
    /// (hatırlatma sonuçları etkiler). Önce son tahminler kaydedilir; böylece izleme raporu gerçek bir "önce tahmin, sonra sonuç" kaydı olur.
    /// </summary>
    public async Task<object> GunuKapatAsync(DateOnly tarih, string kullanici, int? tohum = null)
    {
        if (tarih > Bugun) throw new IslemHatasi(409, "Gelecek bir gün kapatılamaz.", "ERKEN");
        var bas = tarih.ToDateTime(TimeOnly.MinValue);
        var q = db.Randevular.Where(r => r.Zaman >= bas && r.Zaman < bas.AddDays(1) && r.Durum == RandevuDurumu.Planli);
        await TahminlerAsync(await Kayitlar(q).ToListAsync());

        var liste = await q.Include(r => r.Hasta).Include(r => r.Hatirlatmalar).Include(r => r.Doktor!).ThenInclude(d => d.Poliklinik).ToListAsync();
        var gecmis = await GecmisAsync(liste.Select(r => r.HastaId));
        var rnd = tohum is { } t ? new Random(t) : Random.Shared;
        int geldi = 0, gelmedi = 0;
        foreach (var r in liste)
        {
            var g = new RandevuGirdisi(r.Zaman, r.OlusturmaZamani, r.Hasta!.DogumTarihi, r.Hasta.MesafeKm, r.IlkMuayene, r.Kanal,
                r.Doktor!.Poliklinik!.Kod, gecmis.Oncesi(r.HastaId, r.Zaman));
            var yok = Simulasyon.GelmediMi(r.Hasta.SimEgilim, g, r.Hatirlatmalar.Select(h => h.Sonuc), rnd);
            r.Durum = yok ? RandevuDurumu.Gelmedi : RandevuDurumu.Geldi;
            r.DurumZamani = r.Zaman.AddMinutes(yok ? 30 : 0);
            r.DurumKullanici = kullanici + " (simülasyon)";
            if (yok) gelmedi++; else geldi++;
        }
        await KaydetAsync();
        return new { Tarih = tarih, Kapatilan = liste.Count, Geldi = geldi, Gelmedi = gelmedi };
    }
}
