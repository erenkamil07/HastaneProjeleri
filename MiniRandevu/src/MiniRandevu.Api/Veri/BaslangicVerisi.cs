using Microsoft.EntityFrameworkCore;
using MiniRandevu.Api.Alan;
using MiniRandevu.Api.Guvenlik;

namespace MiniRandevu.Api.Veri;

/// <summary>
/// Sentetik geçmiş: ~150 günlük poliklinik randevusu, gün gün ve kronolojik üretilir.
/// 1) İlk dönemde hatırlatma yok (eski düzen). 2) 8 hafta önce v1 modeli eğitilip "yayına alınır": o günden sonra
/// her randevu bir gün önce skorlanır, sekreterler politikaya (SMS onayı / arama) kısmen uyar, sonuçlar buna göre oluşur.
/// 3) Dün akşamına kadarki veriyle v2 eğitilir ve aktif edilir. 4) Bugün ve sonraki ~2 hafta planlı randevularla doldurulur.
/// </summary>
public sealed class BaslangicVerisi(RandevuDbContext db, TimeProvider zaman, ILogger<BaslangicVerisi> log)
{
    public const string DemoSifre = "Demo.2026!";
    private const int GecmisGun = 150, YayinHafta = 8, HastaSayisi = 4000;

    private static readonly (string Kod, string Ad, (string Ad, int Slot)[] Hekimler, double Doluluk, double BeklemeOrt)[] PolTanim =
    [
        ("DAH", "Dahiliye", [("Uzm. Dr. Selin Aydemir", 20), ("Uzm. Dr. Kerem Yalçın", 20)], 0.92, 8),
        ("KBB", "Kulak Burun Boğaz", [("Op. Dr. Murat Ekinci", 15)], 0.88, 10),
        ("GOZ", "Göz Hastalıkları", [("Op. Dr. Elif Karaca", 15), ("Op. Dr. Tuncay Bilgin", 15)], 0.9, 12),
        ("ORT", "Ortopedi", [("Op. Dr. Hakan Demirtaş", 20), ("Op. Dr. Ayşe Gürel", 20)], 0.9, 9),
        ("PSK", "Psikiyatri", [("Uzm. Dr. Deniz Akın", 30)], 0.85, 18),
        ("DRM", "Dermatoloji", [("Uzm. Dr. Zeynep Oral", 15)], 0.88, 16),
    ];

    private static readonly (string Ad, double Km)[] Ilceler =
    [
        ("Merkez", 4), ("Yenişehir", 7), ("Bahçelievler", 9), ("Kuzeykent", 12), ("Sanayi", 16), ("Gölbaşı", 24), ("Akyurt", 32), ("Kalecik", 55),
    ];

    private static readonly string[] Adlar = ["Ahmet", "Mehmet", "Ayşe", "Fatma", "Mustafa", "Emine", "Ali", "Hatice", "Hüseyin", "Zeynep", "Hasan", "Elif",
        "İbrahim", "Meryem", "Murat", "Şerife", "Ömer", "Zehra", "Yusuf", "Sultan", "Emre", "Esra", "Burak", "Merve", "Can", "Selin", "Kaan", "Derya",
        "Oğuz", "Gül", "Eren", "Büşra", "Cem", "İrem", "Deniz", "Ece", "Barış", "Sibel", "Kemal", "Nur"];
    private static readonly string[] Soyadlar = ["Yılmaz", "Kaya", "Demir", "Şahin", "Çelik", "Yıldız", "Yıldırım", "Öztürk", "Aydın", "Özdemir", "Arslan",
        "Doğan", "Kılıç", "Aslan", "Çetin", "Kara", "Koç", "Kurt", "Özkan", "Şimşek", "Polat", "Korkmaz", "Erdem", "Aksoy", "Tekin", "Güneş", "Bulut", "Keskin"];

    public async Task YukleAsync()
    {
        if (await db.Poliklinikler.AnyAsync()) return;
        var saat = System.Diagnostics.Stopwatch.StartNew();
        var rnd = new Random(2026);
        var simdi = zaman.GetLocalNow().DateTime;
        var bugun = DateOnly.FromDateTime(simdi);

        // ---------- Tanımlar ----------
        var polikinikler = PolTanim.Select(p => new Poliklinik
        {
            Kod = p.Kod, Ad = p.Ad, Doktorlar = p.Hekimler.Select(h => new Doktor { AdSoyad = h.Ad, SlotDakika = h.Slot }).ToList(),
        }).ToList();
        db.Poliklinikler.AddRange(polikinikler);

        var hastalar = Enumerable.Range(0, HastaSayisi).Select(i =>
        {
            var yas = YasUret(rnd);
            var ilce = Ilceler[Math.Min(Ilceler.Length - 1, (int)Math.Floor(Math.Abs(Normal(rnd)) * 2.6))];
            return new Hasta
            {
                ProtokolNo = $"P{100001 + i}",
                AdSoyad = $"{Adlar[rnd.Next(Adlar.Length)]} {Soyadlar[rnd.Next(Soyadlar.Length)]}",
                DogumTarihi = bugun.AddYears(-yas).AddDays(-rnd.Next(365)),
                Cinsiyet = rnd.Next(2) == 0 ? 'K' : 'E',
                Ilce = ilce.Ad,
                MesafeKm = Math.Round(Math.Max(1, ilce.Km * (0.6 + rnd.NextDouble() * 0.8)), 1),
                Telefon = $"05{rnd.Next(30, 56)}{rnd.Next(1000000, 9999999)}",
                SimEgilim = Normal(rnd) * 0.95,
            };
        }).ToList();
        db.Hastalar.AddRange(hastalar);
        await db.SaveChangesAsync();

        // Sık gelen hasta (kronik, yaşlı) daha çok randevu alır
        var agirlik = hastalar.Select(h => Math.Exp(Normal(rnd) * 0.8) * (Ozellikler.Yas(h.DogumTarihi, bugun) >= 60 ? 2.0 : 1.0)).ToArray();
        var kumulatif = new double[agirlik.Length];
        double toplam = 0;
        for (var i = 0; i < agirlik.Length; i++) kumulatif[i] = toplam += agirlik[i];
        Hasta HastaSec()
        {
            var x = Array.BinarySearch(kumulatif, rnd.NextDouble() * toplam);
            return hastalar[Math.Min(x < 0 ? ~x : x, hastalar.Count - 1)];
        }

        var doktorlar = polikinikler.SelectMany(p => p.Doktorlar.Select(d => (Doktor: d, Pol: p, Tanim: PolTanim.First(t => t.Kod == p.Kod)))).ToList();
        var basGun = bugun.AddDays(-GecmisGun);
        var yayinGun = bugun.AddDays(-7 * YayinHafta);
        while (yayinGun.DayOfWeek != DayOfWeek.Monday) yayinGun = yayinGun.AddDays(1);

        var randevular = new List<Randevu>();
        var kayitlar = new List<RandevuKaydi>();   // randevular ile aynı sıra
        var ziyaret = new HashSet<(int, int)>();   // (hasta, poliklinik) daha önce muayene oldu
        LojistikModel? v1 = null;
        ModelSurumu? v1Surum = null;

        RandevuKaydi Kayit(Randevu r, string pol, int idx) => new(idx, r.HastaId, r.Zaman, r.OlusturmaZamani, r.Kanal, r.IlkMuayene, r.Durum,
            pol, hastalar[r.HastaId - hastalar[0].Id].DogumTarihi, hastalar[r.HastaId - hastalar[0].Id].MesafeKm, r.Hatirlatmalar.Count > 0);

        for (var gun = basGun; gun <= bugun.AddDays(16); gun = gun.AddDays(1))
        {
            if (!Takvim.IsGunu(gun)) continue;
            var gelecek = gun >= bugun;

            if (gun == yayinGun)
            {
                var egitim = ModelEgitimi.Egit(kayitlar);
                v1 = egitim.Model;
                v1Surum = ModelEgitimi.Surume(egitim, "v1", "yonetici", yayinGun.AddDays(-3).ToDateTime(new TimeOnly(18, 40)));
                log.LogInformation("v1 eğitildi: AUC {Auc}, taban oran {Oran}", egitim.Test.Auc, egitim.Test.TabanOran);
            }

            var gunBasi = gun.ToDateTime(TimeOnly.MinValue);
            var gunluk = new List<(Randevu R, string Pol)>();
            foreach (var (doktor, pol, tanim) in doktorlar)
            {
                var doluluk = gelecek ? Math.Max(0.35, tanim.Doluluk - 0.05 * (gun.DayNumber - bugun.DayNumber)) : tanim.Doluluk;
                foreach (var slot in Takvim.Slotlar(gun, doktor.SlotDakika))
                {
                    if (rnd.NextDouble() > doluluk) continue;
                    var hasta = HastaSec();
                    var once = ziyaret.Contains((hasta.Id, pol.Id));
                    var u = rnd.NextDouble();
                    var kanal = u < 0.62 ? RandevuKanali.Mhrs : u < 0.75 ? RandevuKanali.Telefon : u < 0.93 && once ? RandevuKanali.Kontrol
                        : !gelecek && slot.Hour >= 9 ? RandevuKanali.Gise : RandevuKanali.Mhrs;
                    var bekleme = kanal switch
                    {
                        RandevuKanali.Gise => 0,
                        RandevuKanali.Kontrol => rnd.Next(14, 43),
                        RandevuKanali.Telefon => 1 + (int)Math.Min(30, -Math.Log(1 - rnd.NextDouble()) * 5),
                        _ => 1 + (int)Math.Min(60, -Math.Log(1 - rnd.NextDouble()) * tanim.BeklemeOrt),
                    };
                    var olusturma = kanal == RandevuKanali.Gise
                        ? slot.AddMinutes(-rnd.Next(20, 90))
                        : slot.Date.AddDays(-bekleme).AddHours(rnd.Next(8, 21)).AddMinutes(rnd.Next(60));
                    if (olusturma > simdi) olusturma = simdi.AddMinutes(-rnd.Next(5, 600));
                    if (olusturma > slot) olusturma = slot.AddMinutes(-30);
                    var r = new Randevu
                    {
                        HastaId = hasta.Id, DoktorId = doktor.Id, Zaman = slot, OlusturmaZamani = olusturma, Kanal = kanal,
                        IlkMuayene = !once, Durum = RandevuDurumu.Planli,
                    };
                    gunluk.Add((r, pol.Kod));
                }
            }

            if (gelecek)
            {
                foreach (var (r, pol) in gunluk) { randevular.Add(r); kayitlar.Add(Kayit(r, pol, kayitlar.Count)); }
                continue;
            }

            // Yayın döneminde: gün başında v1 ile skorla, politikaya göre hatırlat
            GecmisIndeksi? indeks = v1 is null ? null : ModelEgitimi.Indeks(kayitlar);
            foreach (var (r, pol) in gunluk)
            {
                var hasta = hastalar[r.HastaId - hastalar[0].Id];
                var girdi = new RandevuGirdisi(r.Zaman, r.OlusturmaZamani, hasta.DogumTarihi, hasta.MesafeKm, r.IlkMuayene, r.Kanal, pol, HastaGecmisi.Bos);
                var tabanLogit = Simulasyon.GercekLogit(hasta.SimEgilim, girdi);
                var sonuclar = new List<HatirlatmaSonucu>();

                if (rnd.NextDouble() < 0.035)
                {
                    r.Durum = RandevuDurumu.IptalHasta;
                    r.IptalNedeni = "MHRS üzerinden iptal";
                    r.DurumZamani = r.Zaman.AddDays(-rnd.Next(1, 4));
                }
                else if (v1 is not null && ModelEgitimi.Modellenir(r.Kanal))
                {
                    var tahmin = v1.Olasilik(Ozellikler.Cikar(ModelEgitimi.Girdi(Kayit(r, pol, -1), indeks!, gunBasi.AddDays(-1).AddHours(18))));
                    r.RiskSkoru = Math.Round(tahmin, 4);
                    r.ModelSurumu = v1Surum;
                    r.SkorZamani = gunBasi.AddDays(-1).AddHours(18);
                    var aksiyon = RiskPolitikasi.Oneri(tahmin);
                    var hatirlatmaZamani = gunBasi.AddDays(-1).AddHours(rnd.Next(10, 17)).AddMinutes(rnd.Next(60));
                    var gercekP = LojistikModel.Sigmoid(tabanLogit);
                    if (aksiyon == Aksiyon.SmsOnay && rnd.NextDouble() < 0.9)
                    {
                        var s = rnd.NextDouble() < gercekP * 0.3 ? HatirlatmaSonucu.IptalEtti : rnd.NextDouble() < 0.5 ? HatirlatmaSonucu.Onayladi : HatirlatmaSonucu.Gonderildi;
                        r.Hatirlatmalar.Add(new Hatirlatma { Tur = HatirlatmaTuru.Sms, Sonuc = s, Zaman = hatirlatmaZamani, Kullanici = "sms-servisi" });
                        sonuclar.Add(s);
                    }
                    else if (aksiyon is Aksiyon.Arama or Aksiyon.AramaVeEk && rnd.NextDouble() < 0.8)
                    {
                        var s = rnd.NextDouble() < 0.3 ? HatirlatmaSonucu.Ulasilamadi
                            : rnd.NextDouble() < gercekP * 0.45 ? HatirlatmaSonucu.IptalEtti : HatirlatmaSonucu.Onayladi;
                        r.Hatirlatmalar.Add(new Hatirlatma { Tur = HatirlatmaTuru.Arama, Sonuc = s, Zaman = hatirlatmaZamani, Kullanici = $"sekreter.{pol.ToLowerInvariant()}" });
                        sonuclar.Add(s);
                    }
                    if (sonuclar.Contains(HatirlatmaSonucu.IptalEtti))
                    {
                        r.Durum = RandevuDurumu.IptalHasta;
                        r.IptalNedeni = "Hatırlatmada gelemeyeceğini bildirdi";
                        r.DurumZamani = hatirlatmaZamani;
                    }
                }

                if (r.Durum == RandevuDurumu.Planli)
                {
                    var yok = rnd.NextDouble() < LojistikModel.Sigmoid(Simulasyon.GercekLogit(hasta.SimEgilim, girdi, sonuclar));
                    r.Durum = yok ? RandevuDurumu.Gelmedi : RandevuDurumu.Geldi;
                    r.DurumZamani = r.Zaman.AddMinutes(yok ? 30 : rnd.Next(-20, 10));
                    r.DurumKullanici = "sekreter";
                    if (!yok) ziyaret.Add((r.HastaId, doktorlar.First(d => d.Doktor.Id == r.DoktorId).Pol.Id));
                }
                randevular.Add(r);
                kayitlar.Add(Kayit(r, pol, kayitlar.Count));
            }
        }

        // ---------- v2: dün akşamına kadar tüm veri; aktif ----------
        var gecmisKayit = kayitlar.Where(k => k.Zaman < bugun.ToDateTime(TimeOnly.MinValue)).ToList();
        var e2 = ModelEgitimi.Egit(gecmisKayit);
        var v2 = ModelEgitimi.Surume(e2, "v2", "yonetici", bugun.AddDays(-1).ToDateTime(new TimeOnly(19, 5)));
        v2.Aktif = true;
        db.ModelSurumleri.AddRange(v1Surum!, v2);

        // Gelecek planlı randevular v2 ile skorlanır (geçmiş: şu ana kadar sonuçlananlar)
        var indeks2 = ModelEgitimi.Indeks(gecmisKayit);
        for (var i = 0; i < randevular.Count; i++)
        {
            var r = randevular[i];
            if (r.Durum != RandevuDurumu.Planli || !ModelEgitimi.Modellenir(r.Kanal)) continue;
            r.RiskSkoru = Math.Round(e2.Model.Olasilik(Ozellikler.Cikar(ModelEgitimi.Girdi(kayitlar[i], indeks2, simdi))), 4);
            r.ModelSurumu = v2;
            r.SkorZamani = simdi;
        }

        db.ChangeTracker.AutoDetectChangesEnabled = false;
        db.Randevular.AddRange(randevular);
        db.Kullanicilar.AddRange(
            Kullanici("sekreter.dahiliye", "Gamze Uçar", Roller.Sekreter, polikinikler.First(p => p.Kod == "DAH").Id),
            Kullanici("sekreter.psikiyatri", "Okan Er", Roller.Sekreter, polikinikler.First(p => p.Kod == "PSK").Id),
            Kullanici("yonetici", "Dr. Leyla Sarı (Başhekim Yrd.)", Roller.Yonetici, null));
        db.ChangeTracker.DetectChanges();
        await db.SaveChangesAsync();
        db.ChangeTracker.AutoDetectChangesEnabled = true;
        db.ChangeTracker.Clear();

        log.LogInformation("Başlangıç verisi: {Hasta} hasta, {Randevu} randevu, v1 AUC {A1}, v2 AUC {A2} ({Sure} sn)",
            hastalar.Count, randevular.Count, v1Surum!.Auc, v2.Auc, saat.Elapsed.TotalSeconds.ToString("0.0"));
    }

    private static Kullanici Kullanici(string ad, string adSoyad, string rol, int? pol)
    {
        var k = new Kullanici { KullaniciAdi = ad, AdSoyad = adSoyad, Rol = rol, PoliklinikId = pol };
        k.SifreHash = GirisUclari.Hashle(k, DemoSifre);
        return k;
    }

    private static double Normal(Random r) => Math.Sqrt(-2 * Math.Log(1 - r.NextDouble())) * Math.Cos(2 * Math.PI * r.NextDouble());

    private static int YasUret(Random r)
    {
        var u = r.NextDouble();
        return u < 0.12 ? r.Next(2, 18) : u < 0.38 ? r.Next(18, 35) : u < 0.75 ? r.Next(35, 65) : r.Next(65, 90);
    }
}
