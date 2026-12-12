using Microsoft.EntityFrameworkCore;
using MiniStok.Api.Veri;

namespace MiniStok.Api.Alan;

/// <summary>İş kuralı ihlali: HTTP durum koduyla birlikte istemciye ProblemDetails olarak döner.</summary>
public sealed class IslemHatasi(int durum, string mesaj, string? kod = null, object? ek = null) : Exception(mesaj)
{
    public int Durum => durum;
    public string? Kod => kod;
    public object? Ek => ek;
}

public sealed record KabulKalemi(string? Karekod, int? MalzemeId, string? LotNo, DateOnly? Skt, int Miktar = 1);
public sealed record MalKabulIstegi(string BelgeNo, string Tedarikci, List<KabulKalemi> Kalemler, string? KisaMiadGerekcesi);
public sealed record TransferIstegi(int KaynakDepoId, int HedefDepoId, int MalzemeId, int Miktar, int? PartiId, string? Gerekce);
public sealed record SarfIstegi(int DepoId, string? Karekod, int? MalzemeId, int Miktar, string HastaProtokol, string? Gerekce);
public sealed record ImhaIstegi(int DepoId, int PartiId, int? Miktar, string Gerekce);

public sealed record CikisKalemi(int PartiId, string LotNo, DateOnly Skt, int Miktar);
public sealed record IslemSonucu(string Mesaj, IReadOnlyList<CikisKalemi> Kalemler, int Eksik = 0, string? Uyari = null);

public sealed class DepoServisi(StokDbContext db, TimeProvider saat)
{
    /// <summary>Tedarikçiden gelen ürünün SKT'sine bundan az gün kalmışsa kabul gerekçe ister.</summary>
    public const int KisaMiadGun = 90;
    public const int TuketimPenceresiGun = 30;

    public DateTime Simdi => saat.GetLocalNow().DateTime;
    public DateOnly Bugun => DateOnly.FromDateTime(Simdi);

    public async Task<Depo> AnaDepoAsync() =>
        await db.Depolar.FirstAsync(d => d.Tur == DepoTuru.Ana);

    // ------------------------------------------------------------------ stok çekirdeği

    /// <summary>Koşullu UPDATE: yeterli miktar yoksa hiçbir satır etkilenmez. Okuma ile yazma arasında yarış olamaz.</summary>
    private async Task Azalt(int depoId, int partiId, int miktar)
    {
        var n = await db.Stoklar.Where(s => s.DepoId == depoId && s.PartiId == partiId && s.Miktar >= miktar)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.Miktar, x => x.Miktar - miktar));
        if (n == 0) throw new IslemHatasi(409, "Stok bu arada değişti veya yetersiz; işlemi yeniden deneyin.", "STOK_YETERSIZ");
    }

    private async Task Artir(int depoId, int partiId, int miktar)
    {
        var n = await db.Stoklar.Where(s => s.DepoId == depoId && s.PartiId == partiId)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.Miktar, x => x.Miktar + miktar));
        if (n == 0)
        {
            db.Stoklar.Add(new Stok { DepoId = depoId, PartiId = partiId, Miktar = miktar });
            await db.SaveChangesAsync();
        }
    }

    public Task<List<PartiStok>> PartiStoklariAsync(int depoId, int malzemeId) =>
        db.Stoklar.AsNoTracking().Where(s => s.DepoId == depoId && s.Parti!.MalzemeId == malzemeId && s.Miktar > 0)
            .Select(s => new PartiStok(s.PartiId, s.Parti!.LotNo, s.Parti.Skt, s.Miktar)).ToListAsync();

    private async Task<Malzeme> MalzemeAsync(int id) =>
        await db.Malzemeler.FindAsync(id) ?? throw new IslemHatasi(404, "Malzeme bulunamadı.");

    private async Task<Depo> DepoAsync(int id) =>
        await db.Depolar.FindAsync(id) ?? throw new IslemHatasi(404, "Depo bulunamadı.");

    /// <summary>İTS takipli partide stoktaki n kutuyu yeni duruma geçirir (birim-stok mutabakatı korunur).</summary>
    private async Task BirimleriKapat(int partiId, int n, BirimDurumu durum)
    {
        var simdi = Simdi;
        var adet = await db.KarekodBirimleri.Where(b => b.PartiId == partiId && b.Durum == BirimDurumu.Stokta)
            .OrderBy(b => b.Id).Take(n)
            .ExecuteUpdateAsync(s => s.SetProperty(b => b.Durum, durum).SetProperty(b => b.KullanimZamani, simdi));
        if (adet != n) throw new IslemHatasi(409, "Karekod kayıtları stokla uyuşmuyor (İTS mutabakatı).", "ITS_MUTABAKAT");
    }

    private Hareket Hareket(HareketTuru tur, int partiId, int miktar, string kullanici, int? kaynak = null, int? hedef = null) =>
        new() { Zaman = Simdi, Tur = tur, PartiId = partiId, Miktar = miktar, Kullanici = kullanici, KaynakDepoId = kaynak, HedefDepoId = hedef };

    /// <summary>Elle seçilen parti FEFO'ya aykırıysa gerekçe zorunlu (409 FEFO_UYARI ile istemci gerekçe sorar).</summary>
    private void FefoDenetle(IEnumerable<PartiStok> stok, int partiId, string? gerekce)
    {
        var erken = Fefo.DahaErkenParti(stok, partiId, Bugun);
        if (erken is not null && string.IsNullOrWhiteSpace(gerekce))
            throw new IslemHatasi(409,
                $"FEFO: bu depoda daha erken miatlı parti var (lot {erken.LotNo}, SKT {erken.Skt:dd.MM.yyyy}, {erken.Miktar} adet). " +
                "Önce onu kullanın ya da gerekçe girin.", "FEFO_UYARI", new { erken.PartiId, erken.LotNo, erken.Skt, erken.Miktar });
    }

    // ------------------------------------------------------------------ mal kabul

    public async Task<IslemSonucu> MalKabulAsync(MalKabulIstegi g, string kullanici)
    {
        if (string.IsNullOrWhiteSpace(g.BelgeNo)) throw new IslemHatasi(400, "İrsaliye/fatura numarası zorunlu.");
        if (g.Kalemler is not { Count: > 0 }) throw new IslemHatasi(400, "En az bir kalem gerekli.");
        var ana = await AnaDepoAsync();
        var bugun = Bugun;

        // 1) Kalemleri çöz ve doğrula (veritabanına yazmadan önce hepsi geçerli olmalı).
        var satirlar = new List<(Malzeme M, string Lot, DateOnly Skt, int Miktar, Karekod? K)>();
        var hatalar = new List<string>();
        var gorulenSeri = new HashSet<string>();
        for (var i = 0; i < g.Kalemler.Count; i++)
        {
            var k = g.Kalemler[i];
            var no = $"{i + 1}. kalem";
            try
            {
                if (!string.IsNullOrWhiteSpace(k.Karekod))
                {
                    var kk = KarekodCozucu.Coz(k.Karekod);
                    var m = await db.Malzemeler.FirstOrDefaultAsync(x => x.Gtin == kk.Gtin)
                        ?? throw new KarekodHatasi($"GTIN {kk.Gtin} malzeme kartlarında yok.");
                    if (kk.Skt is null || kk.LotNo is null) throw new KarekodHatasi("Karekodda SKT (17) veya lot (10) yok.");
                    if (m.ItsTakipli && kk.SeriNo is null) throw new KarekodHatasi("İTS takipli ilaçta seri no (21) zorunlu.");
                    if (kk.SeriNo is not null && !gorulenSeri.Add(kk.Gtin + "|" + kk.SeriNo))
                        throw new KarekodHatasi($"Aynı kutu bu kabulde iki kez okutuldu (seri {kk.SeriNo}).");
                    satirlar.Add((m, kk.LotNo, kk.Skt.Value, 1, kk));
                }
                else
                {
                    if (k.MalzemeId is null || string.IsNullOrWhiteSpace(k.LotNo) || k.Skt is null || k.Miktar <= 0)
                        throw new KarekodHatasi("Karekodsuz kalemde malzeme, lot, SKT ve pozitif miktar zorunlu.");
                    var m = await MalzemeAsync(k.MalzemeId.Value);
                    if (m.ItsTakipli) throw new KarekodHatasi($"{m.Ad} İTS takipli; kutular karekod okutularak kabul edilmeli.");
                    satirlar.Add((m, k.LotNo.Trim().ToUpperInvariant(), k.Skt.Value, k.Miktar, null));
                }
            }
            catch (KarekodHatasi e) { hatalar.Add($"{no}: {e.Message}"); }
        }

        foreach (var s in satirlar.Where(s => s.Skt < bugun))
            hatalar.Add($"{s.M.Ad} lot {s.Lot}: miadı geçmiş ({s.Skt:dd.MM.yyyy}), kabul edilemez.");
        if (hatalar.Count > 0) throw new IslemHatasi(422, string.Join(" ", hatalar), "KABUL_HATASI", hatalar);

        var kisa = satirlar.Where(s => s.Skt.DayNumber - bugun.DayNumber < KisaMiadGun)
            .Select(s => $"{s.M.Ad} lot {s.Lot} (SKT {s.Skt:dd.MM.yyyy})").Distinct().ToList();
        if (kisa.Count > 0 && string.IsNullOrWhiteSpace(g.KisaMiadGerekcesi))
            throw new IslemHatasi(409, $"Kısa miatlı ürün (SKT'ye {KisaMiadGun} günden az): {string.Join(", ", kisa)}. Kabul için gerekçe girin.",
                "KISA_MIAD", kisa);

        // 2) Tek transaction: parti bul/oluştur, karekod birimleri, stok ve hareket.
        await using var tx = await db.Database.BeginTransactionAsync();
        var seriler = satirlar.Where(s => s.K?.SeriNo is not null).Select(s => s.K!.Gtin + s.K.SeriNo).ToList();
        if (seriler.Count > 0)
        {
            var mukerrer = await db.KarekodBirimleri.Where(b => seriler.Contains(b.Gtin + b.SeriNo)).Select(b => b.SeriNo).ToListAsync();
            if (mukerrer.Count > 0)
                throw new IslemHatasi(409, $"Bu karekodlar daha önce kabul edilmiş (mükerrer): {string.Join(", ", mukerrer)}.", "MUKERRER_KAREKOD", mukerrer);
        }

        var ozet = new List<CikisKalemi>();
        foreach (var grup in satirlar.GroupBy(s => (s.M.Id, s.Lot)))
        {
            var ilk = grup.First();
            var parti = await db.Partiler.FirstOrDefaultAsync(p => p.MalzemeId == ilk.M.Id && p.LotNo == ilk.Lot);
            if (parti is null)
            {
                parti = new Parti { MalzemeId = ilk.M.Id, LotNo = ilk.Lot, Skt = ilk.Skt };
                db.Partiler.Add(parti);
                await db.SaveChangesAsync();
            }
            else if (grup.Any(s => s.Skt != parti.Skt))
                throw new IslemHatasi(422, $"{ilk.M.Ad} lot {ilk.Lot} sistemde SKT {parti.Skt:dd.MM.yyyy} ile kayıtlı; okutulan SKT farklı.", "LOT_SKT_CELISKI");
            if (grup.Select(s => s.Skt).Distinct().Count() > 1)
                throw new IslemHatasi(422, $"{ilk.M.Ad} lot {ilk.Lot} için farklı SKT'ler okutuldu.", "LOT_SKT_CELISKI");

            foreach (var s in grup.Where(s => s.K?.SeriNo is not null))
                db.KarekodBirimleri.Add(new KarekodBirim { Gtin = s.K!.Gtin, SeriNo = s.K.SeriNo!, PartiId = parti.Id, Durum = BirimDurumu.Stokta, KabulZamani = Simdi });

            var miktar = grup.Sum(s => s.Miktar);
            var h = Hareket(HareketTuru.Giris, parti.Id, miktar, kullanici, hedef: ana.Id);
            h.BelgeNo = g.BelgeNo.Trim();
            h.Aciklama = $"Tedarikçi: {g.Tedarikci}" + (kisa.Count > 0 ? $" · Kısa miat gerekçesi: {g.KisaMiadGerekcesi}" : "");
            db.Hareketler.Add(h);
            await db.SaveChangesAsync();
            await Artir(ana.Id, parti.Id, miktar);
            ozet.Add(new CikisKalemi(parti.Id, parti.LotNo, parti.Skt, miktar));
        }
        await tx.CommitAsync();
        return new IslemSonucu($"{ozet.Sum(o => o.Miktar)} birim {ana.Ad}'ya alındı.", ozet);
    }

    // ------------------------------------------------------------------ transfer

    public async Task<IslemSonucu> TransferAsync(TransferIstegi g, string kullanici, long? talepId = null, bool kismiKabul = false)
    {
        if (g.Miktar <= 0) throw new IslemHatasi(400, "Miktar pozitif olmalı.");
        if (g.KaynakDepoId == g.HedefDepoId) throw new IslemHatasi(400, "Kaynak ve hedef depo aynı olamaz.");
        var kaynak = await DepoAsync(g.KaynakDepoId);
        var hedef = await DepoAsync(g.HedefDepoId);
        await MalzemeAsync(g.MalzemeId);
        var stok = await PartiStoklariAsync(kaynak.Id, g.MalzemeId);

        List<CikisKalemi> kalemler;
        var fefoIhlali = false;
        if (g.PartiId is { } pid)
        {
            var p = stok.FirstOrDefault(x => x.PartiId == pid) ?? throw new IslemHatasi(409, "Seçilen parti bu depoda yok.", "STOK_YETERSIZ");
            if (Fefo.MiadiGecmis(p.Skt, Bugun)) throw new IslemHatasi(422, "Miadı geçmiş parti transfer edilemez; imha edin.", "MIAD_GECMIS");
            if (p.Miktar < g.Miktar) throw new IslemHatasi(409, $"Partide {p.Miktar} adet var.", "STOK_YETERSIZ");
            FefoDenetle(stok, pid, g.Gerekce);
            fefoIhlali = Fefo.DahaErkenParti(stok, pid, Bugun) is not null;
            kalemler = [new CikisKalemi(p.PartiId, p.LotNo, p.Skt, g.Miktar)];
        }
        else
        {
            var d = Fefo.Dagit(stok, g.Miktar, Bugun);
            if (d.Eksik > 0 && !kismiKabul)
                throw new IslemHatasi(409, $"{kaynak.Ad}'da kullanılabilir {d.Karsilanan} adet var, {g.Miktar} istendi.", "STOK_YETERSIZ");
            kalemler = d.Kalemler.Select(k => new CikisKalemi(k.PartiId, k.LotNo, k.Skt, k.Miktar)).ToList();
        }

        await using var tx = db.Database.CurrentTransaction is null ? await db.Database.BeginTransactionAsync() : null;
        foreach (var k in kalemler)
        {
            await Azalt(kaynak.Id, k.PartiId, k.Miktar);
            await Artir(hedef.Id, k.PartiId, k.Miktar);
            var h = Hareket(HareketTuru.Transfer, k.PartiId, k.Miktar, kullanici, kaynak.Id, hedef.Id);
            h.FefoIhlali = fefoIhlali;
            h.Aciklama = g.Gerekce;
            h.TalepId = talepId;
            db.Hareketler.Add(h);
        }
        await db.SaveChangesAsync();
        if (tx is not null) await tx.CommitAsync();
        var toplam = kalemler.Sum(k => k.Miktar);
        return new IslemSonucu($"{toplam} adet {kaynak.Ad} → {hedef.Ad} aktarıldı.", kalemler, g.Miktar - toplam);
    }

    // ------------------------------------------------------------------ sarf (hastaya kullanım)

    public async Task<IslemSonucu> SarfAsync(SarfIstegi g, string kullanici)
    {
        if (string.IsNullOrWhiteSpace(g.HastaProtokol)) throw new IslemHatasi(400, "Hasta protokol numarası zorunlu.");
        var depo = await DepoAsync(g.DepoId);

        if (!string.IsNullOrWhiteSpace(g.Karekod))
        {
            Karekod kk;
            try { kk = KarekodCozucu.Coz(g.Karekod); } catch (KarekodHatasi e) { throw new IslemHatasi(422, e.Message, "KAREKOD"); }
            var birim = await db.KarekodBirimleri.Include(b => b.Parti).ThenInclude(p => p!.Malzeme)
                .FirstOrDefaultAsync(b => b.Gtin == kk.Gtin && b.SeriNo == kk.SeriNo)
                ?? throw new IslemHatasi(404, "Bu karekod hastane stoğunda kayıtlı değil (kabul yapılmamış).", "KAREKOD_YOK");
            if (birim.Durum != BirimDurumu.Stokta)
                throw new IslemHatasi(409, $"Bu kutu daha önce {(birim.Durum == BirimDurumu.Kullanildi ? "kullanılmış" : "imha edilmiş")} ({birim.KullanimZamani:dd.MM.yyyy HH:mm}).", "KAREKOD_KULLANILMIS");
            var parti = birim.Parti!;
            if (Fefo.MiadiGecmis(parti.Skt, Bugun)) throw new IslemHatasi(422, $"Miadı geçmiş ilaç! SKT {parti.Skt:dd.MM.yyyy}. Hastaya uygulamayın.", "MIAD_GECMIS");
            var stok = await PartiStoklariAsync(depo.Id, parti.MalzemeId);
            if (stok.All(s => s.PartiId != parti.Id)) throw new IslemHatasi(409, $"Lot {parti.LotNo} {depo.Ad} stoğunda görünmüyor.", "STOK_YETERSIZ");
            FefoDenetle(stok, parti.Id, g.Gerekce);

            await using var tx = await db.Database.BeginTransactionAsync();
            await Azalt(depo.Id, parti.Id, 1);
            birim.Durum = BirimDurumu.Kullanildi;
            birim.KullanimZamani = Simdi;
            var h = Hareket(HareketTuru.Sarf, parti.Id, 1, kullanici, kaynak: depo.Id);
            h.HastaProtokol = g.HastaProtokol.Trim();
            h.FefoIhlali = Fefo.DahaErkenParti(stok, parti.Id, Bugun) is not null;
            h.Aciklama = g.Gerekce;
            db.Hareketler.Add(h);
            await db.SaveChangesAsync();
            await tx.CommitAsync();
            var kalanGun = parti.Skt.DayNumber - Bugun.DayNumber;
            return new IslemSonucu($"{parti.Malzeme!.Ad} (lot {parti.LotNo}) hastaya uygulandı.", [new CikisKalemi(parti.Id, parti.LotNo, parti.Skt, 1)],
                Uyari: kalanGun <= 30 ? $"Dikkat: bu partinin SKT'sine {kalanGun} gün kaldı." : null);
        }

        if (g.MalzemeId is null || g.Miktar <= 0) throw new IslemHatasi(400, "Karekod ya da malzeme ve miktar gerekli.");
        var m = await MalzemeAsync(g.MalzemeId.Value);
        if (m.ItsTakipli) throw new IslemHatasi(422, $"{m.Ad} İTS takipli: hastaya uygulama kutu karekodu okutularak yapılır.", "KAREKOD_GEREKLI");
        var d = Fefo.Dagit(await PartiStoklariAsync(depo.Id, m.Id), g.Miktar, Bugun);
        if (d.Eksik > 0) throw new IslemHatasi(409, $"{depo.Ad}'da kullanılabilir {d.Karsilanan} {m.Birim} var.", "STOK_YETERSIZ");

        await using (var tx = await db.Database.BeginTransactionAsync())
        {
            foreach (var k in d.Kalemler)
            {
                await Azalt(depo.Id, k.PartiId, k.Miktar);
                var h = Hareket(HareketTuru.Sarf, k.PartiId, k.Miktar, kullanici, kaynak: depo.Id);
                h.HastaProtokol = g.HastaProtokol.Trim();
                db.Hareketler.Add(h);
            }
            await db.SaveChangesAsync();
            await tx.CommitAsync();
        }
        return new IslemSonucu($"{g.Miktar} {m.Birim} {m.Ad} sarf edildi (FEFO).", d.Kalemler.Select(k => new CikisKalemi(k.PartiId, k.LotNo, k.Skt, k.Miktar)).ToList());
    }

    // ------------------------------------------------------------------ imha

    public async Task<IslemSonucu> ImhaAsync(ImhaIstegi g, string kullanici)
    {
        if (string.IsNullOrWhiteSpace(g.Gerekce)) throw new IslemHatasi(400, "İmha gerekçesi zorunlu.");
        var depo = await DepoAsync(g.DepoId);
        var s = await db.Stoklar.Include(x => x.Parti).ThenInclude(p => p!.Malzeme).AsNoTracking()
            .FirstOrDefaultAsync(x => x.DepoId == depo.Id && x.PartiId == g.PartiId && x.Miktar > 0)
            ?? throw new IslemHatasi(404, "Bu depoda bu partiden stok yok.");
        var miktar = g.Miktar ?? s.Miktar;
        if (miktar <= 0 || miktar > s.Miktar) throw new IslemHatasi(400, $"İmha miktarı 1–{s.Miktar} olmalı.");
        // Miadı geçmemiş ürün yalnızca hasar/kırılma/soğuk zincir kırılması gibi gerekçeyle imha edilir (gerekçe yukarıda zorunlu).

        await using var tx = await db.Database.BeginTransactionAsync();
        await Azalt(depo.Id, s.PartiId, miktar);
        if (s.Parti!.Malzeme!.ItsTakipli) await BirimleriKapat(s.PartiId, miktar, BirimDurumu.Imha);
        var h = Hareket(HareketTuru.Imha, s.PartiId, miktar, kullanici, kaynak: depo.Id);
        h.Aciklama = g.Gerekce.Trim();
        db.Hareketler.Add(h);
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return new IslemSonucu($"{miktar} {s.Parti.Malzeme.Birim} {s.Parti.Malzeme.Ad} (lot {s.Parti.LotNo}) imha edildi: {miktar * s.Parti.Malzeme.BirimFiyat:N2} TL.",
            [new CikisKalemi(s.PartiId, s.Parti.LotNo, s.Parti.Skt, miktar)]);
    }

    // ------------------------------------------------------------------ talep

    public async Task<IslemSonucu> TalepKarsilaAsync(long talepId, string kullanici)
    {
        var t = await db.Talepler.Include(x => x.Malzeme).FirstOrDefaultAsync(x => x.Id == talepId)
            ?? throw new IslemHatasi(404, "Talep bulunamadı.");
        if (t.Durum != TalepDurumu.Bekliyor) throw new IslemHatasi(409, "Talep zaten sonuçlanmış.", "TALEP_KAPALI");
        var ana = await AnaDepoAsync();

        await using var tx = await db.Database.BeginTransactionAsync();
        var sonuc = await TransferAsync(new TransferIstegi(ana.Id, t.ServisDepoId, t.MalzemeId, t.Miktar - t.KarsilananMiktar, null, null),
            kullanici, t.Id, kismiKabul: true);
        var verilen = sonuc.Kalemler.Sum(k => k.Miktar);
        if (verilen == 0) throw new IslemHatasi(409, $"Ana depoda kullanılabilir {t.Malzeme!.Ad} yok.", "STOK_YETERSIZ");
        t.KarsilananMiktar += verilen;
        t.Durum = t.KarsilananMiktar == t.Miktar ? TalepDurumu.Karsilandi : TalepDurumu.KismiKarsilandi;
        t.Karsilayan = kullanici;
        t.KarsilamaZamani = Simdi;
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateConcurrencyException) { throw new IslemHatasi(409, "Talep başka bir kullanıcı tarafından işlendi.", "CAKISMA"); }
        await tx.CommitAsync();
        return sonuc with { Mesaj = t.Durum == TalepDurumu.Karsilandi ? sonuc.Mesaj : $"Kısmi karşılandı: {verilen}/{t.Miktar}. {sonuc.Mesaj}" };
    }

    // ------------------------------------------------------------------ tüketim hızı ve risk

    /// <summary>Son 30 günde depodan çıkan (sarf + transfer) miktar / 30. İmha tüketim sayılmaz.</summary>
    public async Task<Dictionary<(int DepoId, int MalzemeId), double>> TuketimHizlariAsync()
    {
        var bas = Simdi.AddDays(-TuketimPenceresiGun);
        var satirlar = await db.Hareketler.AsNoTracking()
            .Where(h => h.Zaman >= bas && h.KaynakDepoId != null && (h.Tur == HareketTuru.Sarf || h.Tur == HareketTuru.Transfer))
            .GroupBy(h => new { DepoId = h.KaynakDepoId!.Value, h.Parti!.MalzemeId })
            .Select(x => new { x.Key.DepoId, x.Key.MalzemeId, Toplam = x.Sum(h => h.Miktar) })
            .ToListAsync();
        return satirlar.ToDictionary(x => (x.DepoId, x.MalzemeId), x => (double)x.Toplam / TuketimPenceresiGun);
    }
}
