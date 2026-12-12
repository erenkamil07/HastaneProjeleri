using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using MiniNobet.Api.Veri;

namespace MiniNobet.Api.Alan;

public record OlusturIstegi(int BirimId, int Yil, int Ay, int? Tohum, int? Iterasyon);
public record AtamaIstegi(int? PersonelId, bool Kilitli);
public record IzinIstegi(int? PersonelId, DateOnly Baslangic, DateOnly Bitis, IzinTuru Tur, string? Aciklama);
public record KararIstegi(bool Onay, string? Neden);
public record TercihGunu(DateOnly Tarih, TercihTuru Tur);
public record TercihIstegi(int Yil, int Ay, List<TercihGunu> Gunler);
public record DegisimIstegi(int VerilenAtamaId, int KarsiTarafId, int? AlinanAtamaId, string? Aciklama);

public sealed record Aday(int PersonelId, string AdSoyad, int Kidem, bool Uygun, List<string> Nedenler, double PuanSonra, double Hedef, string? Tercih, bool Mevcut);

public sealed class NobetServisi(NobetDbContext db, TimeProvider zaman)
{
    public const int TercihSiniri = 4;
    public DateOnly Bugun => DateOnly.FromDateTime(zaman.GetLocalNow().DateTime);
    private DateTime Simdi => zaman.GetUtcNow().UtcDateTime;

    // ---------- Çizelge ----------

    /// <summary>Taslağı (yoksa yeni çizelgeyi) çözücüyle üretir. Kilitli atamalar korunur. Yayındaki çizelge yeniden üretilemez.</summary>
    public async Task<(Cizelge Cizelge, CozumSonucu Sonuc)> OlusturAsync(OlusturIstegi r, string kullanici)
    {
        if (r.Ay is < 1 or > 12) throw new IslemHatasi(400, "Ay 1–12 olmalı.");
        var ayBasi = new DateOnly(r.Yil, r.Ay, 1);
        if (ayBasi.AddMonths(1) <= Bugun) throw new IslemHatasi(409, "Geçmiş ay için çizelge oluşturulamaz.", "GECMIS_AY");
        var mevcut = await db.Cizelgeler.FirstOrDefaultAsync(c => c.BirimId == r.BirimId && c.Yil == r.Yil && c.Ay == r.Ay);
        if (mevcut is { Durum: not CizelgeDurumu.Taslak }) throw new IslemHatasi(409, "Yayındaki çizelge yeniden oluşturulamaz; değişiklikler nöbet değişimiyle yapılır.", "CIZELGE_YAYINDA");
        return await UretAsync(r, mevcut, kullanici);
    }

    /// <summary>Tarih denetimi olmadan üretim (başlangıç verisi geçmiş ayları da bununla kurar).</summary>
    internal async Task<(Cizelge Cizelge, CozumSonucu Sonuc)> UretAsync(OlusturIstegi r, Cizelge? mevcut, string kullanici)
    {
        var b = await Baglam.KurAsync(db, r.BirimId, r.Yil, r.Ay, yenidenUret: true);
        if (b.Kisiler.Count == 0) throw new IslemHatasi(422, "Birimde personel yok.");
        var sonuc = Cozucu.Coz(b.Problem, r.Tohum ?? Random.Shared.Next(1, 100_000), Math.Clamp(r.Iterasyon ?? 200_000, 1_000, 2_000_000));

        await using var tx = await db.Database.BeginTransactionAsync();
        var c = mevcut ?? new Cizelge { BirimId = r.BirimId, Yil = r.Yil, Ay = r.Ay, Durum = CizelgeDurumu.Taslak };
        c.OlusturmaZamani = Simdi; c.Olusturan = kullanici;
        c.CozumJson = JsonSerializer.Serialize(new { sonuc.Baslangic, sonuc.Son, sonuc.Iterasyon, sonuc.KabulEdilen, sonuc.SureMs, sonuc.Tohum }, JsonSerializerOptions.Web);
        if (mevcut is null) db.Cizelgeler.Add(c);
        else await db.Atamalar.Where(a => a.CizelgeId == c.Id).ExecuteDeleteAsync();
        await db.SaveChangesAsync();
        db.Atamalar.AddRange(b.Slotlar.Select((s, i) => new Atama
        {
            CizelgeId = c.Id, Tarih = s.Tarih, SlotNo = s.SlotNo, Tur = s.Tur, Unvan = s.Unvan, Puan = s.Puan,
            PersonelId = b.KisiId(sonuc.Atamalar[i]), Kilitli = b.Problem.Kilitli.ContainsKey(i),
        }));
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return (c, sonuc);
    }

    private async Task<(Atama Atama, Cizelge Cizelge)> AtamaGetirAsync(int atamaId)
    {
        var a = await db.Atamalar.FirstOrDefaultAsync(x => x.Id == atamaId) ?? throw new IslemHatasi(404, "Atama bulunamadı.");
        return (a, await db.Cizelgeler.FirstAsync(c => c.Id == a.CizelgeId));
    }

    /// <summary>Taslakta elle düzenleme. Yeni bir sert kural ihlali doğuruyorsa reddedilir (açık bırakmak serbesttir).</summary>
    public async Task<Atama> AtamaDegistirAsync(int atamaId, AtamaIstegi r)
    {
        var (a, c) = await AtamaGetirAsync(atamaId);
        if (c.Durum != CizelgeDurumu.Taslak) throw new IslemHatasi(409, "Yalnızca taslak çizelge elle düzenlenebilir.", "CIZELGE_YAYINDA");
        var b = await Baglam.KurAsync(db, c.BirimId, c.Yil, c.Ay);
        var s = b.SlotIndeksi(a.Id);
        var yeni = (int[])b.Atamalar.Clone();
        yeni[s] = r.PersonelId is { } pid ? b.Problem.KisiIndeksi(pid) : -1;
        if (r.PersonelId is not null && yeni[s] < 0) throw new IslemHatasi(422, "Personel bu birimde değil.");
        var ihlal = b.YeniSertIhlaller(yeni, "ACIK_SLOT");
        if (ihlal.Count > 0) throw new IslemHatasi(422, ihlal[0].Mesaj, "KURAL_IHLALI", ihlal);
        a.PersonelId = r.PersonelId;
        a.Kilitli = r.Kilitli && r.PersonelId is not null;
        await db.SaveChangesAsync();
        return a;
    }

    /// <summary>Bir slot için tüm adaylar: uygun mu, değilse hangi kural; atama sonrası puan ve tercih.</summary>
    public async Task<List<Aday>> AdaylarAsync(int atamaId)
    {
        var (a, c) = await AtamaGetirAsync(atamaId);
        var b = await Baglam.KurAsync(db, c.BirimId, c.Yil, c.Ay);
        var s = b.SlotIndeksi(a.Id);
        var gun = b.Problem.Slotlar[s].Gun;
        var liste = new List<Aday>();
        for (var k = 0; k < b.Kisiler.Count; k++)
        {
            var kisi = b.Kisiler[k];
            if (kisi.Unvan != a.Unvan || !kisi.Aktif) continue;
            var yeni = (int[])b.Atamalar.Clone();
            yeni[s] = k;
            var nedenler = kisi.Muaf ? ["Nöbetten muaf"] : b.YeniSertIhlaller(yeni, "ACIK_SLOT").Select(i => Kurallar.Aciklamalar[i.Kod]).Distinct().ToList();
            var puan = Enumerable.Range(0, yeni.Length).Where(i => yeni[i] == k).Sum(i => b.Problem.Slotlar[i].Puan);
            var tercih = b.Problem.Tercihler.TryGetValue((k, gun), out var t) ? t.ToString() : null;
            liste.Add(new Aday(kisi.Id, kisi.AdSoyad, kisi.Kidem, nedenler.Count == 0, nedenler, Math.Round(puan, 2), Math.Round(b.Problem.HedefPuan[k], 2), tercih, b.Atamalar[s] == k));
        }
        return liste.OrderByDescending(x => x.Mevcut).ThenByDescending(x => x.Uygun).ThenBy(x => x.Tercih == "Istemiyor").ThenBy(x => x.PuanSonra - x.Hedef).ToList();
    }

    public async Task YayinlaAsync(int id, string kullanici)
    {
        var c = await db.Cizelgeler.FirstOrDefaultAsync(x => x.Id == id) ?? throw new IslemHatasi(404, "Çizelge bulunamadı.");
        if (c.Durum != CizelgeDurumu.Taslak) throw new IslemHatasi(409, "Çizelge zaten yayında.", "CIZELGE_YAYINDA");
        var b = await Baglam.KurAsync(db, c.BirimId, c.Yil, c.Ay);
        var sert = Kurallar.Denetle(b.Problem, b.Atamalar).Where(i => i.Sert).ToList();
        if (sert.Count > 0) throw new IslemHatasi(422, $"{sert.Count} sert kural ihlali giderilmeden yayınlanamaz.", "KURAL_IHLALI", sert);
        c.Durum = CizelgeDurumu.Yayinda; c.YayinZamani = Simdi; c.Yayinlayan = kullanici;
        await db.SaveChangesAsync();
        // Yayınlanınca bu ayın tercihleri kilitlenir; bekleyen tercih yoktur.
    }

    /// <summary>Ay bitince çizelge kapanır; kişi bazında hedef/gerçekleşen puan bakiyeye yazılır ve sonraki ayların hedefini düzeltir.</summary>
    public async Task KapatAsync(int id)
    {
        var c = await db.Cizelgeler.FirstOrDefaultAsync(x => x.Id == id) ?? throw new IslemHatasi(404, "Çizelge bulunamadı.");
        if (c.Durum != CizelgeDurumu.Yayinda) throw new IslemHatasi(409, "Yalnızca yayındaki çizelge kapatılır.", "DURUM");
        if (new DateOnly(c.Yil, c.Ay, 1).AddMonths(1) > Bugun) throw new IslemHatasi(409, "Ay bitmeden çizelge kapatılamaz.", "AY_BITMEDI");
        await KapatIcAsync(c);
    }

    internal async Task KapatIcAsync(Cizelge c)
    {
        var b = await Baglam.KurAsync(db, c.BirimId, c.Yil, c.Ay);
        var (_, ozet) = Cozucu.Degerlendir(b.Problem, b.Atamalar);
        await using var tx = await db.Database.BeginTransactionAsync();
        await db.Bakiyeler.Where(x => x.CizelgeId == c.Id).ExecuteDeleteAsync();
        db.Bakiyeler.AddRange(ozet.Where(o => o.Nobet + o.Icap > 0 || o.Hedef > 0).Select(o => new Bakiye
        {
            PersonelId = o.KisiId, CizelgeId = c.Id, Yil = c.Yil, Ay = c.Ay, HedefPuan = (decimal)o.Hedef, GerceklesenPuan = (decimal)o.Puan,
            NobetSayisi = o.Nobet + o.Icap, HaftaSonuSayisi = o.OzelGun,
        }));
        c.Durum = CizelgeDurumu.Kapali;
        await db.SaveChangesAsync();
        await tx.CommitAsync();
    }

    // ---------- İzin ----------

    public async Task<Izin> IzinTalepAsync(int personelId, IzinIstegi r)
    {
        if (r.Bitis < r.Baslangic) throw new IslemHatasi(400, "Bitiş başlangıçtan önce olamaz.");
        if (r.Bitis.DayNumber - r.Baslangic.DayNumber > 30) throw new IslemHatasi(400, "Tek talep en fazla 31 gün olabilir.");
        if (r.Baslangic < Bugun && r.Tur != IzinTuru.Rapor) throw new IslemHatasi(409, "Geçmiş tarihli izin yalnızca rapor için girilebilir.", "GECMIS_TARIH");
        if (await db.Izinler.AnyAsync(i => i.PersonelId == personelId && i.Durum != TalepDurumu.Reddedildi && i.Baslangic <= r.Bitis && i.Bitis >= r.Baslangic))
            throw new IslemHatasi(409, "Bu tarihlerle çakışan bir izin kaydı var.", "IZIN_CAKISMA");
        var i = new Izin { PersonelId = personelId, Baslangic = r.Baslangic, Bitis = r.Bitis, Tur = r.Tur, Aciklama = r.Aciklama?.Trim(), Durum = TalepDurumu.Bekliyor, TalepZamani = Simdi };
        db.Izinler.Add(i);
        await db.SaveChangesAsync();
        return i;
    }

    /// <summary>
    /// Onay: yayındaki çizelgede o günlerde nöbeti varsa önce nöbet devredilmeli (çakışma döner).
    /// Taslakta çakışan atamalar boşaltılır, sorumlu yeniden üretir ya da elle doldurur.
    /// </summary>
    public async Task<(Izin Izin, int BosaltilanTaslakAtama)> IzinKararAsync(Izin i, KararIstegi r, string kullanici)
    {
        if (i.Durum != TalepDurumu.Bekliyor) throw new IslemHatasi(409, "Talep zaten sonuçlanmış.", "DURUM");
        var bosaltilan = 0;
        if (r.Onay)
        {
            var cakisan = await db.Atamalar.Where(a => a.PersonelId == i.PersonelId && a.Tarih >= i.Baslangic && a.Tarih <= i.Bitis)
                .Join(db.Cizelgeler, a => a.CizelgeId, c => c.Id, (a, c) => new { a.Id, a.Tarih, c.Durum }).ToListAsync();
            var yayinda = cakisan.Where(x => x.Durum != CizelgeDurumu.Taslak).Select(x => x.Tarih).Order().ToList();
            if (yayinda.Count > 0)
                throw new IslemHatasi(409, $"Personelin yayındaki çizelgede {string.Join(", ", yayinda.Select(t => t.ToString("dd.MM")))} nöbeti var; önce nöbet devri yapılmalı.", "IZIN_NOBET_CAKISMASI", yayinda);
            var taslak = cakisan.Select(x => x.Id).ToList();
            bosaltilan = await db.Atamalar.Where(a => taslak.Contains(a.Id)).ExecuteUpdateAsync(s => s.SetProperty(a => a.PersonelId, (int?)null).SetProperty(a => a.Kilitli, false));
        }
        else if (string.IsNullOrWhiteSpace(r.Neden)) throw new IslemHatasi(400, "Ret nedeni gerekli.", "NEDEN_GEREKLI");
        i.Durum = r.Onay ? TalepDurumu.Onaylandi : TalepDurumu.Reddedildi;
        i.KararVeren = kullanici; i.RedNedeni = r.Onay ? null : r.Neden!.Trim();
        await db.SaveChangesAsync();
        return (i, bosaltilan);
    }

    // ---------- Tercih ----------

    public async Task TercihKaydetAsync(Personel p, TercihIstegi r)
    {
        var bas = new DateOnly(r.Yil, r.Ay, 1);
        var bit = bas.AddMonths(1).AddDays(-1);
        if (bas <= Bugun) throw new IslemHatasi(409, "Tercihler yalnızca gelecek aylar için girilir.", "TERCIH_KAPALI");
        if (await db.Cizelgeler.AnyAsync(c => c.BirimId == p.BirimId && c.Yil == r.Yil && c.Ay == r.Ay && c.Durum != CizelgeDurumu.Taslak))
            throw new IslemHatasi(409, "Bu ayın çizelgesi yayınlandı; tercih değiştirilemez.", "TERCIH_KAPALI");
        if (r.Gunler.Any(g => g.Tarih < bas || g.Tarih > bit)) throw new IslemHatasi(400, "Tüm günler seçilen ay içinde olmalı.");
        if (r.Gunler.Select(g => g.Tarih).Distinct().Count() != r.Gunler.Count) throw new IslemHatasi(400, "Aynı gün iki kez seçilmiş.");
        foreach (var tur in Enum.GetValues<TercihTuru>())
            if (r.Gunler.Count(g => g.Tur == tur) > TercihSiniri)
                throw new IslemHatasi(422, $"Ayda en fazla {TercihSiniri} gün \"{(tur == TercihTuru.Istemiyor ? "istemiyorum" : "istiyorum")}\" seçilebilir.", "TERCIH_SINIRI");
        await db.Tercihler.Where(t => t.PersonelId == p.Id && t.Tarih >= bas && t.Tarih <= bit).ExecuteDeleteAsync();
        db.Tercihler.AddRange(r.Gunler.Select(g => new Tercih { PersonelId = p.Id, Tarih = g.Tarih, Tur = g.Tur }));
        await db.SaveChangesAsync();
    }

    // ---------- Nöbet değişimi ----------

    /// <summary>Değişim uygulanmış atama dizisi ve yeni sert ihlaller.</summary>
    private static (int[] Yeni, List<Ihlal> Ihlal) DegisimiDene(Baglam b, Degisim d)
    {
        var yeni = (int[])b.Atamalar.Clone();
        var s1 = b.SlotIndeksi(d.VerilenAtamaId);
        yeni[s1] = b.Problem.KisiIndeksi(d.KarsiTarafId);
        if (d.AlinanAtamaId is { } al) yeni[b.SlotIndeksi(al)] = b.Problem.KisiIndeksi(d.TalepEdenId);
        return (yeni, b.YeniSertIhlaller(yeni));
    }

    public async Task<Degisim> DegisimTalepAsync(int talepEdenId, DegisimIstegi r)
    {
        var (verilen, c) = await AtamaGetirAsync(r.VerilenAtamaId);
        if (verilen.PersonelId != talepEdenId) throw new IslemHatasi(403, "Yalnızca kendi nöbetinizi değiştirebilirsiniz.");
        if (c.Durum != CizelgeDurumu.Yayinda) throw new IslemHatasi(409, "Yalnızca yayındaki çizelgede değişim yapılır.", "DURUM");
        if (verilen.Tarih <= Bugun) throw new IslemHatasi(409, "Başlamış ya da geçmiş nöbet değiştirilemez.", "GECMIS_NOBET");
        var karsi = await db.Personeller.FirstOrDefaultAsync(p => p.Id == r.KarsiTarafId) ?? throw new IslemHatasi(404, "Karşı taraf bulunamadı.");
        if (karsi.Id == talepEdenId) throw new IslemHatasi(400, "Kendinizle değişim yapamazsınız.");
        if (karsi.BirimId != c.BirimId || karsi.Unvan != verilen.Unvan) throw new IslemHatasi(422, "Değişim yalnızca aynı birim ve unvandaki personelle yapılır.", "UNVAN_UYUMSUZ");
        if (r.AlinanAtamaId is { } alId)
        {
            var (alinan, c2) = await AtamaGetirAsync(alId);
            if (c2.Id != c.Id) throw new IslemHatasi(422, "Takas aynı ayın çizelgesinde olmalı.");
            if (alinan.PersonelId != karsi.Id) throw new IslemHatasi(422, "Alınan nöbet karşı tarafın değil.");
            if (alinan.Tarih <= Bugun) throw new IslemHatasi(409, "Başlamış ya da geçmiş nöbet alınamaz.", "GECMIS_NOBET");
            if (alinan.Tarih == verilen.Tarih) throw new IslemHatasi(422, "Aynı günün nöbetleri takas edilemez.");
        }
        var d = new Degisim
        {
            CizelgeId = c.Id, TalepEdenId = talepEdenId, KarsiTarafId = karsi.Id, VerilenAtamaId = verilen.Id, AlinanAtamaId = r.AlinanAtamaId,
            Durum = DegisimDurumu.KarsiTarafBekliyor, Aciklama = r.Aciklama?.Trim(), TalepZamani = Simdi,
        };
        var b = await Baglam.KurAsync(db, c.BirimId, c.Yil, c.Ay);
        var (_, ihlal) = DegisimiDene(b, d);
        if (ihlal.Count > 0) throw new IslemHatasi(422, ihlal[0].Mesaj, "KURAL_IHLALI", ihlal);
        db.Degisimler.Add(d);
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateException e) when (e.InnerException?.Message.Contains("UX_Degisim_AcikTalep") == true)
        { throw new IslemHatasi(409, "Bu nöbet için zaten açık bir değişim talebi var.", "ACIK_TALEP_VAR"); }
        return d;
    }

    public async Task<Degisim> DegisimGetirAsync(int id) =>
        await db.Degisimler.FirstOrDefaultAsync(d => d.Id == id) ?? throw new IslemHatasi(404, "Değişim talebi bulunamadı.");

    public async Task DegisimYanitAsync(Degisim d, bool kabul)
    {
        if (d.Durum != DegisimDurumu.KarsiTarafBekliyor) throw new IslemHatasi(409, "Talep yanıt beklemiyor.", "DURUM");
        d.Durum = kabul ? DegisimDurumu.SorumluBekliyor : DegisimDurumu.Reddedildi;
        d.YanitZamani = Simdi;
        if (!kabul) d.RedNedeni = "Karşı taraf kabul etmedi.";
        await db.SaveChangesAsync();
    }

    /// <summary>Sorumlu onayı: kurallar yeniden denetlenir (bu arada çizelge değişmiş olabilir) ve atamalar koşullu güncellenir.</summary>
    public async Task DegisimKararAsync(Degisim d, KararIstegi r, string kullanici)
    {
        if (d.Durum != DegisimDurumu.SorumluBekliyor) throw new IslemHatasi(409, "Talep sorumlu onayı beklemiyor.", "DURUM");
        if (!r.Onay && string.IsNullOrWhiteSpace(r.Neden)) throw new IslemHatasi(400, "Ret nedeni gerekli.", "NEDEN_GEREKLI");
        d.KararVeren = kullanici; d.KararZamani = Simdi;
        if (!r.Onay) { d.Durum = DegisimDurumu.Reddedildi; d.RedNedeni = r.Neden!.Trim(); await db.SaveChangesAsync(); return; }

        var c = await db.Cizelgeler.FirstAsync(x => x.Id == d.CizelgeId);
        var b = await Baglam.KurAsync(db, c.BirimId, c.Yil, c.Ay);
        var (_, ihlal) = DegisimiDene(b, d);
        if (ihlal.Count > 0) throw new IslemHatasi(422, "Çizelge talepten sonra değişti: " + ihlal[0].Mesaj, "KURAL_IHLALI", ihlal);

        await using var tx = await db.Database.BeginTransactionAsync();
        // Koşullu güncelleme: atama hâlâ beklenen kişideyse
        var n = await db.Atamalar.Where(a => a.Id == d.VerilenAtamaId && a.PersonelId == d.TalepEdenId)
            .ExecuteUpdateAsync(s => s.SetProperty(a => a.PersonelId, d.KarsiTarafId).SetProperty(a => a.Kilitli, false));
        if (d.AlinanAtamaId is { } al)
            n += await db.Atamalar.Where(a => a.Id == al && a.PersonelId == d.KarsiTarafId)
                .ExecuteUpdateAsync(s => s.SetProperty(a => a.PersonelId, d.TalepEdenId).SetProperty(a => a.Kilitli, false));
        if (n != (d.AlinanAtamaId is null ? 1 : 2)) throw new IslemHatasi(409, "Nöbetler bu arada başka bir değişimle el değiştirmiş.", "ESZAMANLI");
        d.Durum = DegisimDurumu.Onaylandi;
        await db.SaveChangesAsync();
        // Aynı nöbetlere dayanan diğer açık talepler geçersizleşir
        var ilgili = new[] { d.VerilenAtamaId, d.AlinanAtamaId ?? -1 };
        await db.Degisimler.Where(x => x.Id != d.Id && (x.Durum == DegisimDurumu.KarsiTarafBekliyor || x.Durum == DegisimDurumu.SorumluBekliyor)
                && (ilgili.Contains(x.VerilenAtamaId) || ilgili.Contains(x.AlinanAtamaId ?? -2)))
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.Durum, DegisimDurumu.IptalEdildi).SetProperty(x => x.RedNedeni, "İlgili nöbet başka bir değişimle el değiştirdi."));
        await tx.CommitAsync();
    }

    public async Task DegisimIptalAsync(Degisim d)
    {
        if (d.Durum is not (DegisimDurumu.KarsiTarafBekliyor or DegisimDurumu.SorumluBekliyor)) throw new IslemHatasi(409, "Talep artık iptal edilemez.", "DURUM");
        d.Durum = DegisimDurumu.IptalEdildi;
        await db.SaveChangesAsync();
    }
}
