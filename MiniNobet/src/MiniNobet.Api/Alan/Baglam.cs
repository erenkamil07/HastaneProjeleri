using Microsoft.EntityFrameworkCore;
using MiniNobet.Api.Veri;

namespace MiniNobet.Api.Alan;

public sealed class IslemHatasi(int durum, string mesaj, string? kod = null, object? ek = null) : Exception(mesaj)
{
    public int Durum => durum;
    public string? Kod => kod;
    public object? Ek => ek;
}

public sealed record SlotBilgi(DateOnly Tarih, int SlotNo, NobetTuru Tur, Unvan Unvan, decimal Puan, bool OzelGun);

/// <summary>Veritabanındaki bir birim-ay durumunun çözücü/denetçi problemine çevrilmiş hali.</summary>
public sealed class Baglam
{
    public required Birim Birim { get; init; }
    public required int Yil { get; init; }
    public required int Ay { get; init; }
    public required Problem Problem { get; init; }
    public required List<Personel> Kisiler { get; init; }
    public required List<SlotBilgi> Slotlar { get; init; }
    public required Dictionary<DateOnly, Tatil> Tatiller { get; init; }
    public Cizelge? Cizelge { get; init; }
    /// <summary>Kayıtlı atamaların slot sırasındaki Id'leri (çizelge yoksa boş).</summary>
    public List<int> AtamaIdleri { get; init; } = [];
    /// <summary>Kayıtlı durum: slot → kişi indeksi.</summary>
    public int[] Atamalar { get; init; } = [];

    public int SlotIndeksi(int atamaId) => AtamaIdleri.IndexOf(atamaId);
    public int? KisiId(int indeks) => indeks < 0 ? null : Kisiler[indeks].Id;

    /// <summary>Kayıtlı duruma göre yeni çıkan sert ihlaller (değişim/elle düzenleme denetimi).</summary>
    public List<Ihlal> YeniSertIhlaller(int[] yeni, params string[] haric)
    {
        static string Anahtar(Ihlal i) => $"{i.Kod}|{i.Gun}|{i.KisiId}";
        var once = Kurallar.Denetle(Problem, Atamalar).Where(i => i.Sert).Select(Anahtar).ToHashSet();
        return Kurallar.Denetle(Problem, yeni).Where(i => i.Sert && !haric.Contains(i.Kod) && !once.Contains(Anahtar(i))).ToList();
    }

    public static List<SlotBilgi> SlotUret(Birim birim, int yil, int ay, IReadOnlyDictionary<DateOnly, Tatil> tatiller)
    {
        var l = new List<SlotBilgi>();
        var gereksinim = birim.Gereksinimler.OrderBy(r => r.Tur).ThenBy(r => r.Unvan).ToList();
        for (var t = new DateOnly(yil, ay, 1); t.Month == ay; t = t.AddDays(1))
        {
            var tatil = tatiller.GetValueOrDefault(t);
            var no = 0;
            foreach (var r in gereksinim)
                for (var i = 0; i < Puanlama.Adet(r, t, tatil); i++)
                    l.Add(new SlotBilgi(t, no++, r.Tur, r.Unvan, Puanlama.Puan(t, tatil, r.Tur), Puanlama.OzelGun(t, tatil)));
        }
        return l;
    }

    /// <summary>
    /// Bağlamı kurar. Çizelge varsa slotlar kayıtlı atamalardan gelir; yoksa (ya da yeniden üretimde) gereksinimden türetilir
    /// ve taslağın kilitli atamaları aynı (tarih, tür, unvan) slotlarına taşınır.
    /// </summary>
    public static async Task<Baglam> KurAsync(NobetDbContext db, int birimId, int yil, int ay, bool yenidenUret = false)
    {
        var birim = await db.Birimler.Include(b => b.Gereksinimler).AsNoTracking().FirstOrDefaultAsync(b => b.Id == birimId)
            ?? throw new IslemHatasi(404, "Birim bulunamadı.");
        var bas = new DateOnly(yil, ay, 1);
        var bit = bas.AddMonths(1).AddDays(-1);
        var tatiller = await db.Tatiller.AsNoTracking().Where(t => t.Tarih >= bas && t.Tarih <= bit).ToDictionaryAsync(t => t.Tarih);
        var cizelge = await db.Cizelgeler.AsNoTracking().FirstOrDefaultAsync(c => c.BirimId == birimId && c.Yil == yil && c.Ay == ay);
        var kayitli = cizelge is null ? [] : await db.Atamalar.AsNoTracking().Where(a => a.CizelgeId == cizelge.Id).OrderBy(a => a.Tarih).ThenBy(a => a.SlotNo).ToListAsync();

        var kisiIdleri = kayitli.Where(a => a.PersonelId != null).Select(a => a.PersonelId!.Value).ToHashSet();
        var kisiler = await db.Personeller.AsNoTracking().Where(p => p.BirimId == birimId && (p.Aktif || kisiIdleri.Contains(p.Id)))
            .OrderBy(p => p.Unvan).ThenByDescending(p => p.Kidem).ThenBy(p => p.AdSoyad).ToListAsync();
        var idler = kisiler.Select(k => k.Id).ToList();
        var indeks = idler.Select((id, i) => (id, i)).ToDictionary(x => x.id, x => x.i);

        // Devreden bakiye: son 12 kapanmış ay
        var esik = bas.AddMonths(-12);
        var bakiye = await db.Bakiyeler.Where(b => idler.Contains(b.PersonelId) && (b.Yil * 12 + b.Ay) < yil * 12 + ay && (b.Yil * 12 + b.Ay) >= esik.Year * 12 + esik.Month)
            .GroupBy(b => b.PersonelId).Select(g => new { g.Key, Fark = g.Sum(b => b.GerceklesenPuan - b.HedefPuan) }).ToDictionaryAsync(x => x.Key, x => (double)x.Fark);

        // Önceki ayın son iki günü (yayında/kapalı çizelge)
        var onceki = bas.AddMonths(-1);
        var oncekiNobet = await db.Atamalar.Where(a => a.PersonelId != null && a.Tur == NobetTuru.Nobet && a.Tarih >= bas.AddDays(-2) && a.Tarih < bas
                && db.Cizelgeler.Any(c => c.Id == a.CizelgeId && c.BirimId == birimId && c.Yil == onceki.Year && c.Ay == onceki.Month && c.Durum != CizelgeDurumu.Taslak))
            .Select(a => new { a.PersonelId, a.Tarih }).ToListAsync();
        int? Uzaklik(int id) => oncekiNobet.Where(x => x.PersonelId == id).Select(x => (int?)(bas.DayNumber - 1 - x.Tarih.DayNumber)).Min();

        var izinler = await db.Izinler.AsNoTracking().Where(i => idler.Contains(i.PersonelId) && i.Durum == TalepDurumu.Onaylandi && i.Baslangic <= bit && i.Bitis >= bas).ToListAsync();
        var tercihler = await db.Tercihler.AsNoTracking().Where(t => idler.Contains(t.PersonelId) && t.Tarih >= bas && t.Tarih <= bit).ToListAsync();

        var slotlar = !yenidenUret && cizelge is not null
            ? kayitli.Select(a => new SlotBilgi(a.Tarih, a.SlotNo, a.Tur, a.Unvan, a.Puan, Puanlama.OzelGun(a.Tarih, tatiller.GetValueOrDefault(a.Tarih)))).ToList()
            : SlotUret(birim, yil, ay, tatiller);

        var kilitli = new Dictionary<int, int>();
        if (yenidenUret)
        {
            var bos = slotlar.Select((s, i) => (s, i)).ToList();
            foreach (var a in kayitli.Where(a => a.Kilitli && a.PersonelId != null && indeks.ContainsKey(a.PersonelId.Value)))
            {
                var hedef = bos.FirstOrDefault(x => x.s.Tarih == a.Tarih && x.s.Tur == a.Tur && x.s.Unvan == a.Unvan && !kilitli.ContainsKey(x.i));
                if (hedef.s is not null) kilitli[hedef.i] = indeks[a.PersonelId!.Value];
            }
        }
        else
            for (var i = 0; i < kayitli.Count; i++)
                if (kayitli[i].Kilitli && kayitli[i].PersonelId is { } pid && indeks.TryGetValue(pid, out var k)) kilitli[i] = k;

        var problem = new Problem
        {
            Baslangic = bas,
            GunSayisi = bit.Day,
            KidemliGerekli = birim.KidemliGerekli,
            Kisiler = kisiler.Select(k => new KisiTanimi(k.Id, k.AdSoyad, k.Unvan, k.Kidem, (double)k.YukKatsayisi, k.Muaf || !k.Aktif, k.AylikEnFazla,
                bakiye.GetValueOrDefault(k.Id), Uzaklik(k.Id) == 0, Uzaklik(k.Id))).ToList(),
            Slotlar = slotlar.Select(s => new SlotTanimi(s.Tarih.Day - 1, s.SlotNo, s.Tur, s.Unvan, (double)s.Puan, s.OzelGun)).ToList(),
            Izinli = izinler.SelectMany(i => Enumerable.Range(0, bit.Day).Where(g => bas.AddDays(g) >= i.Baslangic && bas.AddDays(g) <= i.Bitis).Select(g => (indeks[i.PersonelId], g))).ToHashSet(),
            Tercihler = tercihler.ToDictionary(t => (indeks[t.PersonelId], t.Tarih.Day - 1), t => t.Tur),
            Kilitli = kilitli,
        };

        return new Baglam
        {
            Birim = birim, Yil = yil, Ay = ay, Problem = problem, Kisiler = kisiler, Slotlar = slotlar, Tatiller = tatiller, Cizelge = cizelge,
            AtamaIdleri = yenidenUret ? [] : kayitli.Select(a => a.Id).ToList(),
            Atamalar = yenidenUret ? [] : kayitli.Select(a => a.PersonelId is { } p && indeks.TryGetValue(p, out var i) ? i : -1).ToArray(),
        };
    }
}
