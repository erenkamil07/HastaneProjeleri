using Microsoft.EntityFrameworkCore;
using MiniStok.Api.Alan;
using MiniStok.Api.Guvenlik;

namespace MiniStok.Api.Veri;

/// <summary>
/// Sentetik örnek veri. Stok rakamları elle yazılmaz: son 60 gün gün gün simüle edilir (tedarikçi girişleri, servislere
/// FEFO ile ikmal, servis sarfı, ay başı imha). Böylece hareket defteri ile anlık stok birbirini tutar ve tüketim
/// hızları gerçekçi çıkar. GTIN'ler 0869999 ile başlayan uydurma numaralardır; ürün adları jeneriktir.
/// </summary>
public sealed class BaslangicVerisi(StokDbContext db, TimeProvider saat)
{
    private const int Gun = 60;
    private readonly Random r = new(2026);

    // Malzeme: ad, tür, birim, fiyat, İTS, soğuk zincir, kritik stok; servis hızları (Acil, Dahiliye, Yoğun bakım, Cerrahi) adet/gün
    private static readonly (string Ad, MalzemeTuru Tur, string Birim, decimal Fiyat, bool Its, bool Soguk, int Kritik, double[] Hiz)[] Katalog =
    [
        ("Seftriakson 1 g IM/IV flakon", MalzemeTuru.Ilac, "Flakon", 48.60m, true, false, 120, [8, 1, 3, 2]),
        ("Parasetamol 10 mg/ml 100 ml IV infüzyon", MalzemeTuru.Ilac, "Şişe", 34.90m, true, false, 150, [10, 4, 5, 6]),
        ("Enoksaparin 4000 IU/0,4 ml enjektör", MalzemeTuru.Ilac, "Enjektör", 94.75m, true, false, 80, [2, 3, 4, 0.3]),
        ("Pantoprazol 40 mg IV flakon", MalzemeTuru.Ilac, "Flakon", 29.40m, true, false, 100, [5, 4, 4, 3]),
        ("Metoklopramid 10 mg/2 ml ampul", MalzemeTuru.Ilac, "Ampul", 6.20m, true, false, 60, [6, 2, 1, 2]),
        ("Furosemid 20 mg/2 ml ampul", MalzemeTuru.Ilac, "Ampul", 5.35m, true, false, 60, [3, 2, 4, 0.5]),
        ("Adrenalin 1 mg/ml ampul", MalzemeTuru.Ilac, "Ampul", 11.80m, true, false, 30, [0.8, 0.1, 0.5, 0.1]),
        ("İnsülin glarjin 100 IU/ml kalem", MalzemeTuru.Ilac, "Kalem", 318.00m, true, true, 15, [0.2, 0.6, 0.3, 0.2]),
        ("Amoksisilin-klavulanik asit 1,2 g IV flakon", MalzemeTuru.Ilac, "Flakon", 71.30m, true, false, 60, [3, 1.5, 1, 4]),
        ("Tramadol 100 mg/2 ml ampul", MalzemeTuru.Ilac, "Ampul", 8.90m, true, false, 60, [4, 1, 1, 5]),
        ("Deksametazon 8 mg/2 ml ampul", MalzemeTuru.Ilac, "Ampul", 7.15m, true, false, 40, [3, 1, 1, 0.5]),
        ("Meropenem 1 g IV flakon", MalzemeTuru.Ilac, "Flakon", 262.50m, true, false, 30, [0.5, 0.3, 2, 0.2]),
        ("IV kanül 20G", MalzemeTuru.TibbiMalzeme, "Adet", 4.10m, false, false, 400, [25, 8, 6, 10]),
        ("Enjektör 5 ml", MalzemeTuru.TibbiMalzeme, "Adet", 1.25m, false, false, 1000, [60, 30, 40, 25]),
        ("Steril cerrahi eldiven No:7,5", MalzemeTuru.TibbiMalzeme, "Çift", 6.40m, false, false, 600, [40, 15, 30, 35]),
        ("Foley idrar sondası 16F", MalzemeTuru.TibbiMalzeme, "Adet", 18.20m, false, false, 50, [2, 1, 2, 2]),
    ];

    public async Task YukleAsync()
    {
        if (await db.Depolar.AnyAsync()) return;
        var simdi = saat.GetLocalNow().DateTime;
        var bugun = DateOnly.FromDateTime(simdi);

        var ana = new Depo { Kod = "ANA", Ad = "Ana Depo (Eczane)", Tur = DepoTuru.Ana };
        Depo[] servisler =
        [
            new() { Kod = "ACIL", Ad = "Acil Servis", Tur = DepoTuru.Servis },
            new() { Kod = "DAH", Ad = "Dahiliye Servisi", Tur = DepoTuru.Servis },
            new() { Kod = "YBU", Ad = "Genel Yoğun Bakım", Tur = DepoTuru.Servis },
            new() { Kod = "CER", Ad = "Genel Cerrahi Servisi", Tur = DepoTuru.Servis },
        ];
        db.Depolar.Add(ana);
        db.Depolar.AddRange(servisler);

        var malzemeler = Katalog.Select((k, i) => new Malzeme
        {
            Ad = k.Ad, Tur = k.Tur, Birim = k.Birim, BirimFiyat = k.Fiyat, ItsTakipli = k.Its, SogukZincir = k.Soguk, KritikStok = k.Kritik,
            Gtin = KarekodCozucu.GtinTamamla($"0869999{100001 + i:D6}"),
        }).ToList();
        db.Malzemeler.AddRange(malzemeler);
        await db.SaveChangesAsync();

        // ---------------- bellek içi simülasyon ----------------
        var partiler = new List<Parti>();
        var stok = new Dictionary<(int Depo, Parti P), int>();
        var hareketler = new List<Hareket>();
        var talepler = new List<Talep>();
        int Kullanilabilir(int depo, int mId, DateOnly gun) =>
            stok.Where(s => s.Key.Depo == depo && s.Key.P.MalzemeId == mId && s.Value > 0 && s.Key.P.Skt >= gun).Sum(s => s.Value);
        List<PartiStok> Partiler(int depo, int mId) =>
            stok.Where(s => s.Key.Depo == depo && s.Key.P.MalzemeId == mId && s.Value > 0)
                .Select(s => new PartiStok(partiler.IndexOf(s.Key.P), s.Key.P.LotNo, s.Key.P.Skt, s.Value)).ToList();
        void Ekle(int depo, Parti p, int n) => stok[(depo, p)] = stok.GetValueOrDefault((depo, p)) + n;
        DateTime Zaman(DateOnly g, int saatBas, int saatSon) => g.ToDateTime(new TimeOnly(r.Next(saatBas, saatSon), r.Next(60)));

        Parti YeniParti(Malzeme m, DateOnly gun, int sktGun)
        {
            var skt = gun.AddDays(sktGun);
            skt = new DateOnly(skt.Year, skt.Month, DateTime.DaysInMonth(skt.Year, skt.Month));
            var p = new Parti { MalzemeId = m.Id, Malzeme = m, LotNo = $"{m.Ad[..2].ToUpperInvariant().Replace('İ', 'I')}{gun:yyMM}{r.Next(100, 999)}", Skt = skt };
            partiler.Add(p);
            return p;
        }
        void Giris(Malzeme m, DateOnly gun, int miktar, int sktGun, Parti? p = null)
        {
            p ??= YeniParti(m, gun, sktGun);
            Ekle(ana.Id, p, miktar);
            hareketler.Add(new Hareket { Zaman = Zaman(gun, 9, 12), Tur = HareketTuru.Giris, Parti = p, HedefDepoId = ana.Id, Miktar = miktar,
                Kullanici = "eczaci", BelgeNo = $"IRS-{gun:yyMMdd}-{r.Next(1000, 9999)}", Aciklama = "Tedarikçi: Örnek Ecza Deposu A.Ş." });
        }
        void Cikis(int kaynak, int? hedef, Malzeme m, DateOnly gun, int miktar, HareketTuru tur, Talep? talep = null)
        {
            foreach (var k in Fefo.Dagit(Partiler(kaynak, m.Id), miktar, gun).Kalemler)
            {
                var p = partiler[k.PartiId];
                stok[(kaynak, p)] -= k.Miktar;
                if (hedef is { } h) Ekle(h, p, k.Miktar);
                hareketler.Add(new Hareket
                {
                    Zaman = Zaman(gun, tur == HareketTuru.Sarf ? 0 : 13, tur == HareketTuru.Sarf ? 24 : 16), Tur = tur, Parti = p, KaynakDepoId = kaynak,
                    HedefDepoId = hedef, Miktar = k.Miktar, Kullanici = tur == HareketTuru.Sarf ? Hemsire(kaynak) : "eczaci",
                    HastaProtokol = tur == HareketTuru.Sarf ? $"2026{r.Next(100000, 999999)}" : null, Talep = talep,
                });
            }
        }
        string Hemsire(int depo) => depo == servisler[0].Id ? "hemsire.acil" : depo == servisler[1].Id ? "hemsire.dahiliye" : "hemsire";
        int Poisson(double l)
        {
            if (l > 30) return Math.Max(0, (int)Math.Round(l + Math.Sqrt(l) * (r.NextDouble() * 2 - 1) * 1.7));
            double L = Math.Exp(-l), p = 1; var k = 0;
            do { k++; p *= r.NextDouble(); } while (p > L);
            return k - 1;
        }

        var bas = bugun.AddDays(-Gun);
        // Başlangıç stokları: ana depo ~45 günlük, servisler ~7 günlük.
        for (var i = 0; i < malzemeler.Count; i++)
        {
            var m = malzemeler[i];
            var toplamHiz = Katalog[i].Hiz.Sum();
            Giris(m, bas.AddDays(-20), (int)(toplamHiz * 30) + 20, r.Next(200, 400));
            Giris(m, bas.AddDays(-5), (int)(toplamHiz * 25) + 20, r.Next(300, 700));
            for (var s = 0; s < servisler.Length; s++)
                if (Katalog[i].Hiz[s] > 0) Cikis(ana.Id, servisler[s].Id, m, bas.AddDays(-1), (int)Math.Ceiling(Katalog[i].Hiz[s] * 7) + 2, HareketTuru.Transfer);
        }

        // Eski, kısa miatlı partiler: bir kısmı tüketilemeden miadını doldurur → ay başı imha geçmişi oluşur.
        foreach (var i in new[] { 4, 9, 12, 14 })
        {
            var p = YeniParti(malzemeler[i], bas.AddDays(-30), 0);
            p.Skt = bas.AddDays(20 + i);
            Giris(malzemeler[i], bas.AddDays(-30), (int)(Katalog[i].Hiz.Sum() * 32), 0, p);
        }

        // Demo senaryoları: (malzeme, giriş günü, giriş miktarı, SKT günü [bugüne göre], hedef servis, transfer miktarı, talep notu)
        (int M, int Giris, int Miktar, int Skt, int? Servis, int Transfer, string? Not)[] senaryolar =
        [
            // Dahiliye'ye yanlışlıkla fazla seftriakson gitti; SKT'si yakın parti yavaş tüketen serviste kalıyor → Acil'e aktarılmalı.
            (0, -25, 200, 42, 1, 150, "Aylık ihtiyaç (hatalı: 15 yerine 150 girildi)"),
            // Cerrahi'de az kullanılan enoksaparin partisi miadını doldurdu (imha bekliyor).
            (2, -57, 40, -4, 3, 30, null),
            // Soğuk zincirli insülin: Dahiliye 20 günde tüketemeyecek.
            (7, -15, 20, 20, 1, 16, null),
            // SKT'si 50 gün sonra ama ana depo hızlı dağıtıyor: sabit eşik "riskli" der, tüketim hızı "risk yok" der.
            (3, -10, 300, 50, null, 0, null),
        ];
        var senaryoPartileri = senaryolar.Select(x =>
        {
            var p = YeniParti(malzemeler[x.M], bugun.AddDays(x.Giris), 0);
            p.Skt = bugun.AddDays(x.Skt);
            return p;
        }).ToArray();

        for (var g = bas; g < bugun; g = g.AddDays(1))
        {
            var gunNo = g.DayNumber - bas.DayNumber;
            for (var k = 0; k < senaryolar.Length; k++)
            {
                var (mi, girisGun, miktar, _, servis, transfer, not) = senaryolar[k];
                var p = senaryoPartileri[k];
                if (g == bugun.AddDays(girisGun)) Giris(malzemeler[mi], g, miktar, 0, p);
                if (servis is { } si && g == bugun.AddDays(girisGun + 3))
                {
                    var t = new Talep { ServisDepoId = servisler[si].Id, MalzemeId = malzemeler[mi].Id, Miktar = transfer, KarsilananMiktar = transfer,
                        Durum = TalepDurumu.Karsilandi, Zaman = Zaman(g, 8, 10), Isteyen = Hemsire(servisler[si].Id), Karsilayan = "eczaci",
                        KarsilamaZamani = Zaman(g, 13, 16), Not = not };
                    talepler.Add(t);
                    stok[(ana.Id, p)] -= transfer;
                    Ekle(servisler[si].Id, p, transfer);
                    hareketler.Add(new Hareket { Zaman = t.KarsilamaZamani!.Value, Tur = HareketTuru.Transfer, Parti = p, KaynakDepoId = ana.Id,
                        HedefDepoId = servisler[si].Id, Miktar = transfer, Kullanici = "eczaci", Talep = t });
                }
            }

            for (var i = 0; i < malzemeler.Count; i++)
            {
                var m = malzemeler[i];
                for (var s = 0; s < servisler.Length; s++)
                {
                    var hiz = Katalog[i].Hiz[s];
                    if (hiz <= 0) continue;
                    // Sarf: kullanılabilir stok kadar (stok yetmezse o gün eksik kalır).
                    var n = Math.Min(Poisson(hiz), Kullanilabilir(servisler[s].Id, m.Id, g));
                    if (n > 0) Cikis(servisler[s].Id, null, m, g, n, HareketTuru.Sarf);
                    // İkmal: 3 günde bir, 5 günlükten azsa 8 günlüğe tamamla (talep + karşılama).
                    if (gunNo % 3 == s % 3 && Kullanilabilir(servisler[s].Id, m.Id, g) < hiz * 5)
                    {
                        var iste = (int)Math.Ceiling(hiz * 8) - Kullanilabilir(servisler[s].Id, m.Id, g);
                        var verilebilir = Math.Min(iste, Kullanilabilir(ana.Id, m.Id, g));
                        if (iste <= 0 || verilebilir <= 0) continue;
                        var t = new Talep { ServisDepoId = servisler[s].Id, MalzemeId = m.Id, Miktar = iste, KarsilananMiktar = verilebilir,
                            Durum = verilebilir == iste ? TalepDurumu.Karsilandi : TalepDurumu.KismiKarsilandi, Zaman = Zaman(g, 8, 10),
                            Isteyen = Hemsire(servisler[s].Id), Karsilayan = "eczaci", KarsilamaZamani = Zaman(g, 13, 16) };
                        talepler.Add(t);
                        Cikis(ana.Id, servisler[s].Id, m, g, verilebilir, HareketTuru.Transfer, t);
                    }
                }
                // Ana depo siparişi: 12 günlükten az kalınca 35 günlük.
                var toplamHiz = Katalog[i].Hiz.Sum();
                if (Kullanilabilir(ana.Id, m.Id, g) < toplamHiz * 12)
                    Giris(m, g, (int)(toplamHiz * 35) + 10, r.Next(0, 10) == 0 ? r.Next(100, 150) : r.Next(240, 720));
            }

            // Ay başı imha: miadı geçmiş stok (o gün itibarıyla) imha edilir.
            if (g.Day == 1)
                foreach (var ((depo, p), n) in stok.Where(x => x.Value > 0 && x.Key.P.Skt < g).ToList())
                {
                    stok[(depo, p)] = 0;
                    hareketler.Add(new Hareket { Zaman = Zaman(g, 10, 12), Tur = HareketTuru.Imha, Parti = p, KaynakDepoId = depo, Miktar = n,
                        Kullanici = "eczaci", Aciklama = "Miadı dolmuş ürün imhası (tutanaklı)" });
                }
        }

        // Bekleyen talepler (eczacının karşılayacağı).
        talepler.Add(new Talep { ServisDepoId = servisler[0].Id, MalzemeId = malzemeler[0].Id, Miktar = 40, Durum = TalepDurumu.Bekliyor,
            Zaman = simdi.AddMinutes(-50), Isteyen = "hemsire.acil", Not = "Hafta sonu ihtiyacı" });
        talepler.Add(new Talep { ServisDepoId = servisler[2].Id, MalzemeId = malzemeler[11].Id, Miktar = 10, Durum = TalepDurumu.Bekliyor,
            Zaman = simdi.AddMinutes(-20), Isteyen = "hemsire" });

        // ---------------- veritabanına yaz ----------------
        // Malzeme nesneleri zaten izleniyor; parti → hareket → talep ilişkilerini EF sıralayıp yazar.
        db.Partiler.AddRange(partiler);
        db.Talepler.AddRange(talepler);
        db.Hareketler.AddRange(hareketler.OrderBy(h => h.Zaman));
        await db.SaveChangesAsync();
        db.Stoklar.AddRange(stok.Where(s => s.Value > 0).Select(s => new Stok { DepoId = s.Key.Depo, PartiId = s.Key.P.Id, Miktar = s.Value }));
        // İTS takipli partilerde stoktaki her kutu için tekil karekod (GTIN + seri).
        foreach (var g in stok.Where(s => s.Value > 0 && s.Key.P.Malzeme!.ItsTakipli).GroupBy(s => s.Key.P))
            for (var i = 0; i < g.Sum(x => x.Value); i++)
                db.KarekodBirimleri.Add(new KarekodBirim { Gtin = g.Key.Malzeme!.Gtin, SeriNo = $"{g.Key.Id:D4}{r.Next():X8}"[..12], PartiId = g.Key.Id,
                    Durum = BirimDurumu.Stokta, KabulZamani = simdi.AddDays(-10) });
        await db.SaveChangesAsync();

        foreach (var (ad, adSoyad, rol, depo) in new[]
                 {
                     ("eczaci", "Ecz. Deniz Aydın", Roller.Eczaci, (int?)null),
                     ("hemsire.acil", "Hemş. Selin Koç", Roller.Hemsire, servisler[0].Id),
                     ("hemsire.dahiliye", "Hemş. Burak Yıldız", Roller.Hemsire, servisler[1].Id),
                     ("yonetici", "Uzm. Dr. Canan Erdem (Başhekim Yrd.)", Roller.Yonetici, null),
                 })
        {
            var k = new Kullanici { KullaniciAdi = ad, AdSoyad = adSoyad, Rol = rol, DepoId = depo };
            k.SifreHash = GirisUclari.Hashle(k, "Demo.2026!");
            db.Kullanicilar.Add(k);
        }
        await db.SaveChangesAsync();
    }
}
