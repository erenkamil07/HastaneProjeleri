using System.Diagnostics;
using System.Globalization;
using System.Text;
using Microsoft.EntityFrameworkCore;
using MiniNobet.Api.Alan;
using MiniNobet.Api.Guvenlik;

namespace MiniNobet.Api.Veri;

/// <summary>
/// Sentetik demo verisi: 3 birim, ~50 hekim. Bugünden geriye 3 ay kapanmış (bakiye oluşmuş), bu ay yayında
/// (geçmiş ve bekleyen nöbet değişimleriyle), gelecek ay için izin ve tercihler girilmiş ama çizelge henüz yok.
/// </summary>
public sealed class BaslangicVerisi(NobetDbContext db, NobetServisi servis, ILogger<BaslangicVerisi> log)
{
    public const string DemoSifre = "Demo.2026!";
    private readonly Random rnd = new(2026);

    private static readonly string[] Erkek = ["Ahmet", "Mehmet", "Can", "Emre", "Burak", "Mert", "Kerem", "Onur", "Serkan", "Tolga", "Umut", "Barış", "Cem", "Deniz", "Eren", "Furkan", "Hakan", "Kaan", "Oğuz", "Sinan"];
    private static readonly string[] Kadin = ["Elif", "Zeynep", "Ayşe", "Merve", "Selin", "Büşra", "Gizem", "Esra", "İrem", "Ceren", "Derya", "Ebru", "Gamze", "Nazlı", "Pınar", "Seda", "Tuğba", "Yasemin", "Duygu", "Ece"];
    private static readonly string[] Soyad = ["Yılmaz", "Kaya", "Demir", "Şahin", "Çelik", "Yıldız", "Aydın", "Öztürk", "Arslan", "Doğan", "Kılıç", "Aslan", "Çetin", "Kara", "Koç", "Kurt", "Özdemir", "Polat", "Erdoğan", "Güneş", "Aksoy", "Bulut", "Tekin", "Keskin", "Ünal"];

    public async Task YukleAsync()
    {
        if (await db.Birimler.AnyAsync()) return;
        var sw = Stopwatch.StartNew();
        await TatilleriEkle();

        var birimler = new[]
        {
            new Birim { Kod = "ACL", Ad = "Acil Tıp", KidemliGerekli = true, Gereksinimler =
                [new() { Tur = NobetTuru.Nobet, Unvan = Unvan.Asistan, HaftaIciAdet = 3, HaftaSonuAdet = 3 },
                 new() { Tur = NobetTuru.Nobet, Unvan = Unvan.Uzman, HaftaIciAdet = 1, HaftaSonuAdet = 1 }] },
            new Birim { Kod = "DAH", Ad = "İç Hastalıkları", KidemliGerekli = true, Gereksinimler =
                [new() { Tur = NobetTuru.Nobet, Unvan = Unvan.Asistan, HaftaIciAdet = 2, HaftaSonuAdet = 2 },
                 new() { Tur = NobetTuru.Icap, Unvan = Unvan.Uzman, HaftaIciAdet = 1, HaftaSonuAdet = 1 }] },
            new Birim { Kod = "CRR", Ad = "Genel Cerrahi", KidemliGerekli = false, Gereksinimler =
                [new() { Tur = NobetTuru.Nobet, Unvan = Unvan.Asistan, HaftaIciAdet = 1, HaftaSonuAdet = 2 },
                 new() { Tur = NobetTuru.Icap, Unvan = Unvan.Uzman, HaftaIciAdet = 1, HaftaSonuAdet = 1 }] },
        };
        db.Birimler.AddRange(birimler);
        await db.SaveChangesAsync();

        var adlar = new HashSet<string>();
        Personel Kisi(Birim b, Unvan u, int kidem, string? ad = null, decimal katsayi = 1, bool muaf = false) => new()
        {
            BirimId = b.Id, AdSoyad = ad ?? YeniAd(adlar), Unvan = u, Kidem = kidem, YukKatsayisi = katsayi, Muaf = muaf,
            AylikEnFazla = u == Unvan.Asistan ? 8 : b.Kod == "ACL" ? 7 : 10,
        };
        adlar.UnionWith(["Elif Aydın", "Can Demir", "Zeynep Koç"]);
        int[] aclKidem = [5, 5, 4, 4, 3, 3, 3, 2, 2, 2, 2, 1, 1, 1, 1];
        var personel = new List<Personel>
        {
            Kisi(birimler[0], Unvan.Asistan, 3, "Elif Aydın"),
            Kisi(birimler[0], Unvan.Asistan, 1, "Can Demir"),
            Kisi(birimler[0], Unvan.Asistan, 2, katsayi: 0.5m),
        };
        personel.AddRange(aclKidem.Skip(3).Select(k => Kisi(birimler[0], Unvan.Asistan, k)));
        personel.AddRange(Enumerable.Range(0, 6).Select(i => Kisi(birimler[0], Unvan.Uzman, 2 + i * 2)));
        personel.Add(Kisi(birimler[1], Unvan.Asistan, 4, "Zeynep Koç"));
        personel.AddRange(new[] { 5, 4, 3, 3, 2, 2, 1, 1, 1 }.Select(k => Kisi(birimler[1], Unvan.Asistan, k)));
        personel.Add(Kisi(birimler[1], Unvan.Asistan, 2, muaf: true));
        personel.AddRange(Enumerable.Range(0, 5).Select(i => Kisi(birimler[1], Unvan.Uzman, 1 + i * 3)));
        personel.AddRange(new[] { 5, 4, 3, 2, 2, 1, 1 }.Select(k => Kisi(birimler[2], Unvan.Asistan, k)));
        personel.AddRange(Enumerable.Range(0, 4).Select(i => Kisi(birimler[2], Unvan.Uzman, 3 + i * 4)));
        db.Personeller.AddRange(personel);
        await db.SaveChangesAsync();

        // Demo kolaylığı: tek bir hash tüm hesaplarda (PasswordHasher tuzu hash'in içinde taşır).
        var hash = GirisUclari.Hashle(new Kullanici { KullaniciAdi = "", AdSoyad = "", SifreHash = "", Rol = "" }, DemoSifre);
        var kullanicilar = new List<Kullanici>
        {
            new() { KullaniciAdi = "yonetici", AdSoyad = "Başhekim Yardımcısı", Rol = Roller.Yonetici, SifreHash = hash },
            new() { KullaniciAdi = "sorumlu.acil", AdSoyad = "Acil Tıp Sorumlusu", Rol = Roller.Sorumlu, BirimId = birimler[0].Id, SifreHash = hash },
            new() { KullaniciAdi = "sorumlu.dahiliye", AdSoyad = "İç Hastalıkları Sorumlusu", Rol = Roller.Sorumlu, BirimId = birimler[1].Id, SifreHash = hash },
            new() { KullaniciAdi = "sorumlu.cerrahi", AdSoyad = "Genel Cerrahi Sorumlusu", Rol = Roller.Sorumlu, BirimId = birimler[2].Id, SifreHash = hash },
        };
        var kadlar = new HashSet<string>();
        foreach (var p in personel)
        {
            var ka = Ascii(p.AdSoyad.Replace(' ', '.'));
            for (var i = 2; !kadlar.Add(ka); i++) ka = Ascii(p.AdSoyad.Replace(' ', '.')) + i;
            kullanicilar.Add(new() { KullaniciAdi = ka, AdSoyad = p.AdSoyad, Rol = Roller.Personel, BirimId = p.BirimId, PersonelId = p.Id, SifreHash = hash });
        }
        db.Kullanicilar.AddRange(kullanicilar);
        await db.SaveChangesAsync();

        var bugun = servis.Bugun;
        var buAy = new DateOnly(bugun.Year, bugun.Month, 1);
        foreach (var ay in new[] { buAy.AddMonths(-3), buAy.AddMonths(-2), buAy.AddMonths(-1), buAy })
        {
            foreach (var b in birimler)
            {
                var kisiler = personel.Where(p => p.BirimId == b.Id).ToList();
                await IzinVeTercihUret(kisiler, ay, onayli: true, tercihOrani: 0.5);
                var (c, _) = await servis.UretAsync(new OlusturIstegi(b.Id, ay.Year, ay.Month, rnd.Next(1, 99_999), 150_000), null, $"sorumlu.{SorumluEki(b)}");
                c.OlusturmaZamani = ay.AddDays(-12).ToDateTime(new TimeOnly(10, 0));
                c.Durum = CizelgeDurumu.Yayinda; c.YayinZamani = ay.AddDays(-10).ToDateTime(new TimeOnly(15, 30)); c.Yayinlayan = c.Olusturan;
                await db.SaveChangesAsync();
                await GecmisDegisimler(c, ay, ay == buAy ? bugun : ay.AddMonths(1));
                if (ay < buAy) await servis.KapatIcAsync(c);
            }
        }

        // Bu ayın açık değişim talepleri (gerçek iş akışıyla, kurallar denetlenerek)
        await AcikTalepler(birimler, personel, bugun);

        // Gelecek ay: izinler (bir kısmı bekliyor) ve tercihler; çizelge sorumlunun oluşturması için boş bırakılır
        var sonraki = buAy.AddMonths(1);
        foreach (var b in birimler)
            await IzinVeTercihUret(personel.Where(p => p.BirimId == b.Id).ToList(), sonraki, onayli: false, tercihOrani: 0.65);
        log.LogInformation("Başlangıç verisi {Sure} ms'de yüklendi: {Personel} personel, {Atama} atama.", sw.ElapsedMilliseconds, personel.Count, await db.Atamalar.CountAsync());
    }

    private static string SorumluEki(Birim b) => b.Kod switch { "ACL" => "acil", "DAH" => "dahiliye", _ => "cerrahi" };

    private string YeniAd(HashSet<string> kullanilan)
    {
        while (true)
        {
            var ad = (rnd.Next(2) == 0 ? Erkek : Kadin)[rnd.Next(20)] + " " + Soyad[rnd.Next(Soyad.Length)];
            if (kullanilan.Add(ad)) return ad;
        }
    }

    public static string Ascii(string s)
    {
        var sb = new StringBuilder();
        foreach (var ch in s.ToLower(new CultureInfo("tr-TR")))
            sb.Append(ch switch { 'ç' => 'c', 'ğ' => 'g', 'ı' => 'i', 'ö' => 'o', 'ş' => 's', 'ü' => 'u', _ => ch });
        return sb.ToString();
    }

    private async Task IzinVeTercihUret(List<Personel> kisiler, DateOnly ay, bool onayli, double tercihOrani)
    {
        var gunSayisi = DateTime.DaysInMonth(ay.Year, ay.Month);
        var bekleyen = 0;
        foreach (var p in kisiler.Where(p => !p.Muaf))
        {
            var r = rnd.NextDouble();
            if (r < 0.22)
            {
                var (tur, uzunluk) = r < 0.04 ? (IzinTuru.Rapor, rnd.Next(2, 4)) : r < 0.07 ? (IzinTuru.Kongre, rnd.Next(3, 5)) : (IzinTuru.Yillik, rnd.Next(4, 9));
                var bas = ay.AddDays(rnd.Next(0, gunSayisi - uzunluk));
                var durum = onayli || bekleyen >= 2 || rnd.NextDouble() < 0.6 ? TalepDurumu.Onaylandi : TalepDurumu.Bekliyor;
                if (durum == TalepDurumu.Bekliyor) bekleyen++;
                db.Izinler.Add(new Izin
                {
                    PersonelId = p.Id, Baslangic = bas, Bitis = bas.AddDays(uzunluk - 1), Tur = tur, Durum = durum,
                    KararVeren = durum == TalepDurumu.Onaylandi ? "sorumlu" : null, TalepZamani = ay.AddDays(-25 + rnd.Next(10)).ToDateTime(new TimeOnly(9, 0)),
                    Aciklama = tur switch { IzinTuru.Kongre => "Ulusal kongre", IzinTuru.Rapor => "Sağlık raporu", _ => null },
                });
            }
            if (rnd.NextDouble() < tercihOrani)
            {
                var gunler = Enumerable.Range(0, gunSayisi).OrderBy(_ => rnd.Next()).Take(rnd.Next(1, 7)).ToList();
                for (var i = 0; i < gunler.Count; i++)
                    db.Tercihler.Add(new Tercih { PersonelId = p.Id, Tarih = ay.AddDays(gunler[i]), Tur = i < 4 && rnd.NextDouble() < 0.75 ? TercihTuru.Istemiyor : TercihTuru.Istiyor });
                // Sınır: en fazla 4 + 4
                var son = db.ChangeTracker.Entries<Tercih>().Where(e => e.State == EntityState.Added && e.Entity.PersonelId == p.Id).ToList();
                foreach (var tur in Enum.GetValues<TercihTuru>())
                    foreach (var fazla in son.Where(e => e.Entity.Tur == tur).Skip(4)) fazla.State = EntityState.Detached;
            }
        }
        await db.SaveChangesAsync();
    }

    /// <summary>Ay içinde gerçekleşmiş değişimler: devirler bakiyede fark yaratır, sonraki aylarda çözücü bunu dengeler.</summary>
    private async Task GecmisDegisimler(Cizelge c, DateOnly ay, DateOnly sinir)
    {
        var adet = rnd.Next(4, 9);
        for (var deneme = 0; deneme < adet * 6 && adet > 0; deneme++)
        {
            var b = await Baglam.KurAsync(db, c.BirimId, c.Yil, c.Ay);
            var adaylar = Enumerable.Range(0, b.Slotlar.Count).Where(i => b.Atamalar[i] >= 0 && b.Slotlar[i].Tarih < sinir).ToList();
            if (adaylar.Count == 0) return;
            var s1 = adaylar[rnd.Next(adaylar.Count)];
            var talepEden = b.Atamalar[s1];
            var esler = Enumerable.Range(0, b.Kisiler.Count).Where(k => k != talepEden && b.Kisiler[k].Unvan == b.Slotlar[s1].Unvan && !b.Kisiler[k].Muaf).ToList();
            var karsi = esler[rnd.Next(esler.Count)];
            var yeni = (int[])b.Atamalar.Clone();
            yeni[s1] = karsi;
            int? s2 = null;
            if (rnd.NextDouble() < 0.45)
            {
                var onun = Enumerable.Range(0, b.Slotlar.Count).Where(i => b.Atamalar[i] == karsi && b.Slotlar[i].Tarih < sinir && b.Slotlar[i].Tarih != b.Slotlar[s1].Tarih).ToList();
                if (onun.Count > 0) { s2 = onun[rnd.Next(onun.Count)]; yeni[s2.Value] = talepEden; }
            }
            var reddedilir = rnd.NextDouble() < 0.15;
            if (!reddedilir && b.YeniSertIhlaller(yeni).Count > 0) continue;
            var tarih = b.Slotlar[s1].Tarih.AddDays(-rnd.Next(2, 9)).ToDateTime(new TimeOnly(rnd.Next(8, 18), rnd.Next(60)));
            db.Degisimler.Add(new Degisim
            {
                CizelgeId = c.Id, TalepEdenId = b.Kisiler[talepEden].Id, KarsiTarafId = b.Kisiler[karsi].Id,
                VerilenAtamaId = b.AtamaIdleri[s1], AlinanAtamaId = s2 is { } x ? b.AtamaIdleri[x] : null,
                Durum = reddedilir ? DegisimDurumu.Reddedildi : DegisimDurumu.Onaylandi, TalepZamani = tarih,
                YanitZamani = tarih.AddHours(rnd.Next(1, 12)), KararZamani = tarih.AddHours(rnd.Next(12, 40)), KararVeren = c.Olusturan,
                Aciklama = s2 is null ? "Ailevi nedenle devir" : "Karşılıklı takas", RedNedeni = reddedilir ? "Servis ihtiyacı nedeniyle uygun görülmedi." : null,
            });
            if (!reddedilir)
            {
                await db.Atamalar.Where(a => a.Id == b.AtamaIdleri[s1]).ExecuteUpdateAsync(u => u.SetProperty(a => a.PersonelId, b.Kisiler[karsi].Id));
                if (s2 is { } y) await db.Atamalar.Where(a => a.Id == b.AtamaIdleri[y]).ExecuteUpdateAsync(u => u.SetProperty(a => a.PersonelId, b.Kisiler[talepEden].Id));
            }
            await db.SaveChangesAsync();
            adet--;
        }
    }

    private async Task AcikTalepler(Birim[] birimler, List<Personel> personel, DateOnly bugun)
    {
        var elif = personel.First(p => p.AdSoyad == "Elif Aydın");
        var can = personel.First(p => p.AdSoyad == "Can Demir");
        var zeynep = personel.First(p => p.AdSoyad == "Zeynep Koç");
        var olusan = 0;
        // Elif'e gelen talep (Elif yanıt verecek), Elif'in gönderdiği talep (Can yanıt verecek), sorumlu onayı bekleyenler
        foreach (var (talepEden, karsi, durum) in new[]
        {
            (can, elif, DegisimDurumu.KarsiTarafBekliyor), (elif, can, DegisimDurumu.KarsiTarafBekliyor),
            (personel.First(p => p.BirimId == birimler[0].Id && p.Unvan == Unvan.Asistan && p.Kidem == 4), elif, DegisimDurumu.SorumluBekliyor),
            (personel.First(p => p.BirimId == birimler[1].Id && p.Unvan == Unvan.Asistan && p.Kidem == 1), zeynep, DegisimDurumu.SorumluBekliyor),
        })
        {
            var verilenler = await db.Atamalar.Where(a => a.PersonelId == talepEden.Id && a.Tarih > bugun.AddDays(2)
                && db.Cizelgeler.Any(c => c.Id == a.CizelgeId && c.Durum == CizelgeDurumu.Yayinda)).Select(a => a.Id).ToListAsync();
            foreach (var v in verilenler.OrderBy(_ => rnd.Next()))
            {
                try
                {
                    var d = await servis.DegisimTalepAsync(talepEden.Id, new DegisimIstegi(v, karsi.Id, null, "Bu tarihte düğünüm var, devredebilir miyiz?"));
                    if (durum == DegisimDurumu.SorumluBekliyor) await servis.DegisimYanitAsync(d, true);
                    olusan++;
                    break;
                }
                catch (IslemHatasi) { db.ChangeTracker.Clear(); }
            }
        }
        log.LogInformation("{Adet} açık değişim talebi oluşturuldu.", olusan);
    }

    private async Task TatilleriEkle()
    {
        (string Tarih, string Ad, bool Yarim)[] l =
        [
            ("2026-01-01", "Yılbaşı", false), ("2026-03-19", "Ramazan Bayramı Arifesi", true), ("2026-03-20", "Ramazan Bayramı 1. gün", false),
            ("2026-03-21", "Ramazan Bayramı 2. gün", false), ("2026-03-22", "Ramazan Bayramı 3. gün", false), ("2026-04-23", "Ulusal Egemenlik ve Çocuk Bayramı", false),
            ("2026-05-01", "Emek ve Dayanışma Günü", false), ("2026-05-19", "Atatürk'ü Anma, Gençlik ve Spor Bayramı", false), ("2026-05-26", "Kurban Bayramı Arifesi", true),
            ("2026-05-27", "Kurban Bayramı 1. gün", false), ("2026-05-28", "Kurban Bayramı 2. gün", false), ("2026-05-29", "Kurban Bayramı 3. gün", false),
            ("2026-05-30", "Kurban Bayramı 4. gün", false), ("2026-07-15", "Demokrasi ve Millî Birlik Günü", false), ("2026-08-30", "Zafer Bayramı", false),
            ("2026-10-28", "Cumhuriyet Bayramı Arifesi", true), ("2026-10-29", "Cumhuriyet Bayramı", false),
            ("2027-01-01", "Yılbaşı", false), ("2027-03-08", "Ramazan Bayramı Arifesi", true), ("2027-03-09", "Ramazan Bayramı 1. gün", false),
            ("2027-03-10", "Ramazan Bayramı 2. gün", false), ("2027-03-11", "Ramazan Bayramı 3. gün", false), ("2027-04-23", "Ulusal Egemenlik ve Çocuk Bayramı", false),
            ("2027-05-01", "Emek ve Dayanışma Günü", false), ("2027-05-15", "Kurban Bayramı Arifesi", true), ("2027-05-16", "Kurban Bayramı 1. gün", false),
            ("2027-05-17", "Kurban Bayramı 2. gün", false), ("2027-05-18", "Kurban Bayramı 3. gün", false), ("2027-05-19", "Kurban Bayramı 4. gün / 19 Mayıs", false),
            ("2027-07-15", "Demokrasi ve Millî Birlik Günü", false), ("2027-08-30", "Zafer Bayramı", false), ("2027-10-28", "Cumhuriyet Bayramı Arifesi", true),
            ("2027-10-29", "Cumhuriyet Bayramı", false),
        ];
        db.Tatiller.AddRange(l.Select(t => new Tatil { Tarih = DateOnly.Parse(t.Tarih, CultureInfo.InvariantCulture), Ad = t.Ad, YarimGun = t.Yarim }));
        await db.SaveChangesAsync();
    }
}
