using Microsoft.EntityFrameworkCore;
using MiniHBYS.Api.Entegrasyon;
using MiniHBYS.Api.Servisler;
using MiniHBYS.Core;
using MiniHBYS.Core.Faturalama;

namespace MiniHBYS.Api.Veri;

/// <summary>
/// Veritabanı boşsa referans verisini ve SENTETİK demo verisini yükler.
/// Hastalar gerçek kişi değildir; TCKN'ler algoritmik olarak geçerli ama "9" ile başlayan uydurma numaralardır.
/// Geçmiş 14 günün başvurularının bir kısmına bilerek hata (eksik endikasyon, mükerrer işlem...) eklenir;
/// böylece raporlarda ve ön fatura denetiminde gerçekçi bir tablo oluşur.
/// </summary>
public sealed class BaslangicVerisi(
    HbysDbContext db,
    FaturaDenetimServisi faturaDenetimi,
    ENabizPaketUretici paketUretici,
    DenetimServisi denetim,
    ILogger<BaslangicVerisi> log)
{
    private readonly Random _r = new(42);

    private static readonly string[] ErkekAdlari = ["Ahmet", "Mehmet", "Mustafa", "Ali", "Hüseyin", "Hasan", "İbrahim", "Yusuf", "Ömer", "Emre", "Murat", "Kemal", "Serkan", "Onur", "Tolga"];
    private static readonly string[] KadinAdlari = ["Fatma", "Ayşe", "Emine", "Hatice", "Zeynep", "Elif", "Merve", "Büşra", "Esra", "Derya", "Gül", "Nur", "Sibel", "Özlem", "Yasemin"];
    private static readonly string[] Soyadlari = ["Yılmaz", "Kaya", "Demir", "Şahin", "Çelik", "Yıldız", "Yıldırım", "Öztürk", "Aydın", "Özdemir", "Arslan", "Doğan", "Kılıç", "Aslan", "Çetin", "Kara", "Koç", "Kurt", "Özkan", "Şimşek"];

    private sealed record IstemSablonu(string Sut, string? Endikasyon = null);
    private sealed record Senaryo(string Brans, string Sikayet, string Bulgu, string[] Tanilar, IstemSablonu[] Istemler, Cinsiyet? Cinsiyet = null);

    private static readonly Senaryo[] Senaryolar =
    [
        new("1100", "Ağız kuruluğu, sık idrara çıkma", "Genel durum iyi, bilinç açık. TA 130/80 mmHg.", ["E11.9"],
            [new("900200"), new("900890", "Tip 2 DM takibi, glisemik kontrol değerlendirmesi"), new("900920")]),
        new("1100", "Baş ağrısı, ense ağrısı", "TA 160/100 mmHg, nabız ritmik.", ["I10"],
            [new("900920"), new("901180"), new("701010")]),
        new("1100", "Halsizlik, çabuk yorulma", "Konjonktivalar soluk, taşikardi yok.", ["D50.9"],
            [new("901620")]),
        new("1100", "Kilo alma, üşüme, halsizlik", "Cilt kuru, tiroid palpasyonu normal.", ["E03.9"],
            [new("904150", "Hipotiroidi şüphesi, tiroid fonksiyon değerlendirmesi"), new("901620")]),
        new("1200", "Ateş, burun akıntısı, öksürük", "Farinks hiperemik, akciğer sesleri doğal.", ["J06.9"],
            [new("901620"), new("901450")]),
        new("1200", "Boğaz ağrısı, yutma güçlüğü", "Tonsiller hipertrofik ve hiperemik.", ["J02.9"],
            [new("530010")]),
        new("1500", "Sağ üst karın ağrısı, yağlı yemek sonrası artıyor", "Murphy bulgusu şüpheli pozitif.", ["K80.2", "R10.4"],
            [new("804010", "Sağ üst kadran ağrısı, kolelitiazis şüphesi"), new("900260")]),
        new("1500", "Sol memede ele gelen kitle", "Sol meme üst dış kadranda 2 cm mobil kitle.", ["N63"],
            [new("803200", "Sol memede ele gelen kitle, malignite dışlanması")], Cinsiyet.Kadin),
        new("1700", "Rutin kontrol, meme taraması", "Jinekolojik muayene doğal.", ["Z12.3"],
            [new("803200", "40 yaş üstü tarama, aile öyküsünde meme kanseri")], Cinsiyet.Kadin),
        new("1800", "Eforla gelen göğüs ağrısı", "Kalp sesleri ritmik, üfürüm yok.", ["R07.4", "I20.9"],
            [new("701010"), new("800010"), new("900810")]),
        new("1800", "Çarpıntı, nefes darlığı", "Nabız aritmik, TA 140/90 mmHg.", ["I48"],
            [new("701010"), new("901180")]),
        new("2000", "Son 3 ayda artan baş ağrısı", "Nörolojik muayene doğal, ense sertliği yok.", ["R51", "G43.9"],
            [new("805110", "Karakter değiştiren baş ağrısı, yer kaplayan lezyon dışlanması")]),
        new("2600", "Boğaz ağrısı, ateş", "Tonsillerde eksüda, servikal LAP.", ["J03.9"],
            [new("901620"), new("901450")]),
        new("3000", "Sık idrara çıkma, idrar yapmada zorlanma", "Rektal tuşede prostat büyümüş, nodül yok.", ["N40"],
            [new("904570", "Alt üriner sistem semptomları, prostat büyümesi"), new("804010", "Prostat hacmi ve rezidü idrar değerlendirmesi")], Cinsiyet.Erkek),
    ];

    /// <summary>Tüm demo kullanıcılarının şifresi (yalnızca geliştirme/demo; README'de belirtilir).</summary>
    public const string DemoSifre = "Demo.2026!";

    public async Task YukleAsync(CancellationToken ct = default)
    {
        await VeriYukleAsync(ct);
        await KullanicilariYukleAsync(ct);
    }

    /// <summary>Her role bir demo kullanıcısı. İki hekim farklı branşta: hekim sahipliği kuralı gösterilebilsin.</summary>
    private async Task KullanicilariYukleAsync(CancellationToken ct)
    {
        if (await db.Kullanicilar.AnyAsync(ct)) return;
        var kaplan = await db.Hekimler.FirstAsync(h => h.Ad == "Ayşe" && h.Soyad == "Kaplan", ct);
        var polat = await db.Hekimler.FirstAsync(h => h.Ad == "Emre" && h.Soyad == "Polat", ct);
        Kullanici[] liste =
        [
            new() { KullaniciAdi = "sekreter", AdSoyad = "Selin Arıkan (Hasta Kabul)", Rol = Guvenlik.Roller.Sekreter },
            new() { KullaniciAdi = "dr.kaplan", AdSoyad = "Dr. Ayşe Kaplan", Rol = Guvenlik.Roller.Hekim, HekimId = kaplan.Id },
            new() { KullaniciAdi = "dr.polat", AdSoyad = "Dr. Emre Polat", Rol = Guvenlik.Roller.Hekim, HekimId = polat.Id },
            new() { KullaniciAdi = "faturaci", AdSoyad = "Cem Tunalı (Faturalama)", Rol = Guvenlik.Roller.Faturaci },
            new() { KullaniciAdi = "yonetici", AdSoyad = "Nihan Ergin (Başhekim Yrd.)", Rol = Guvenlik.Roller.Yonetici },
        ];
        foreach (var k in liste) k.SifreHash = Guvenlik.GirisServisi.SifreHashle(k, DemoSifre);
        db.Kullanicilar.AddRange(liste);
        await db.SaveChangesAsync(ct);
        log.LogInformation("{Sayi} demo kullanıcısı oluşturuldu.", liste.Length);
    }

    private async Task VeriYukleAsync(CancellationToken ct)
    {
        if (await db.Branslar.AnyAsync(ct))
        {
            log.LogInformation("Veritabanında veri var, başlangıç verisi yüklenmedi.");
            return;
        }

        log.LogInformation("Referans ve sentetik demo verisi yükleniyor...");
        // Tek transaction: yükleme yarıda kalırsa veritabanı boş kalır, bir sonraki açılışta baştan denenir.
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.Branslar.AddRange(ReferansVeri.Branslar);
        db.Icd10Kodlari.AddRange(ReferansVeri.Icd10Kodlari);
        db.LoincTestleri.AddRange(ReferansVeri.LoincTestleri);
        db.SutIslemleri.AddRange(ReferansVeri.SutIslemleri);
        var tescil = 100_001;
        db.Hekimler.AddRange(ReferansVeri.Hekimler.Select(h => new Hekim
            { Ad = h.Ad, Soyad = h.Soyad, BransKodu = h.Brans, TescilNo = (tescil++).ToString() }));
        await db.SaveChangesAsync(ct);

        var hastalar = HastalarUret(60);
        db.Hastalar.AddRange(hastalar);
        await db.SaveChangesAsync(ct);

        var hekimler = await db.Hekimler.ToListAsync(ct);
        var sut = await db.SutIslemleri.ToDictionaryAsync(s => s.Kod, ct);
        var loinc = await db.LoincTestleri.ToDictionaryAsync(l => l.Kod, ct);

        var bugun = DateTime.Today;
        for (var gun = 14; gun >= 0; gun--)
        {
            var tarih = bugun.AddDays(-gun);
            if (tarih.DayOfWeek == DayOfWeek.Sunday) continue;
            var adet = gun == 0 ? 6 : _r.Next(8, 15);
            for (var i = 0; i < adet; i++)
                await GecmisBasvuruUretAsync(tarih, gun == 0, hastalar, hekimler, sut, loinc, ct);
        }

        await denetim.YazAsync("SEED", "Sistem", "-", new { Aciklama = "Sentetik demo verisi yüklendi" }, ct);
        await tx.CommitAsync(ct);
        log.LogInformation("Başlangıç verisi yüklendi.");
    }

    private List<Hasta> HastalarUret(int sayi)
    {
        var liste = new List<Hasta>
        {
            new()
            {
                Tckn = Contracts.Medula.MedulaSabitleri.TestTckn, Ad = "TEST", Soyad = "HASTA",
                DogumTarihi = new DateOnly(1980, 1, 1), Cinsiyet = Cinsiyet.Erkek, Guvence = SosyalGuvence.SGK,
                KayitZamani = DateTime.Now.AddMonths(-6),
            },
        };
        var kullanilan = new HashSet<string> { liste[0].Tckn };

        while (liste.Count < sayi)
        {
            // İlk 9 hane: "9" + 8 rastgele hane. 9. hane 0 ise mock MEDULA "müstehaklık yok" der —
            // demo için bunu yalnızca birkaç hastada bilerek bırakıyoruz.
            var govde = "9" + _r.NextInt64(10_000_000, 99_999_999);
            var mustehakDegil = liste.Count is 7 or 23;
            govde = govde[..8] + (mustehakDegil ? '0' : (char)('1' + _r.Next(9)));
            var tckn = Tckn.Uret(govde);
            if (!kullanilan.Add(tckn)) continue;

            var kadin = _r.Next(2) == 0;
            var guvenceZar = _r.NextDouble();
            liste.Add(new Hasta
            {
                Tckn = tckn,
                Ad = kadin ? KadinAdlari[_r.Next(KadinAdlari.Length)] : ErkekAdlari[_r.Next(ErkekAdlari.Length)],
                Soyad = Soyadlari[_r.Next(Soyadlari.Length)],
                DogumTarihi = DateOnly.FromDateTime(DateTime.Today.AddDays(-_r.Next(2 * 365, 85 * 365))),
                Cinsiyet = kadin ? Cinsiyet.Kadin : Cinsiyet.Erkek,
                Telefon = "05" + _r.Next(30, 56) + _r.Next(1_000_000, 9_999_999),
                Guvence = guvenceZar < 0.8 ? SosyalGuvence.SGK : guvenceZar < 0.92 ? SosyalGuvence.Ucretli : SosyalGuvence.OzelSigorta,
                KayitZamani = DateTime.Now.AddDays(-_r.Next(15, 900)),
            });
        }
        return liste;
    }

    private async Task GecmisBasvuruUretAsync(DateTime tarih, bool bugunMu, List<Hasta> hastalar, List<Hekim> hekimler,
        Dictionary<string, SutIslem> sut, Dictionary<string, LoincTest> loinc, CancellationToken ct)
    {
        var s = Senaryolar[_r.Next(Senaryolar.Length)];
        var hataTipi = _r.NextDouble() < 0.3 ? _r.Next(8) : -1;

        // Cinsiyet hatası senaryosunda bilerek karşı cinsten hasta seçilir.
        var istenenCinsiyet = s.Cinsiyet;
        if (hataTipi == 4 && istenenCinsiyet is not null)
            istenenCinsiyet = istenenCinsiyet == Cinsiyet.Kadin ? Cinsiyet.Erkek : Cinsiyet.Kadin;
        var adaylar = hastalar.Where(h => istenenCinsiyet is null || h.Cinsiyet == istenenCinsiyet)
            .Where(h => h.Tckn[8] != '0').ToList();
        var hasta = adaylar[_r.Next(adaylar.Count)];
        var hekim = hekimler.Where(h => h.BransKodu == s.Brans).ElementAt(_r.Next(2));

        var zaman = tarih.AddHours(8).AddMinutes(_r.Next(0, 8 * 60));
        var b = new Basvuru
        {
            ProtokolNo = await Sira.ProtokolNoAsync(db, tarih, ct),
            HastaId = hasta.Id, Hasta = hasta, BransKodu = s.Brans, HekimId = hekim.Id, Hekim = hekim,
            BasvuruZamani = zaman,
            ProvizyonDurumu = hasta.Guvence == SosyalGuvence.SGK ? ProvizyonDurumu.Alindi : ProvizyonDurumu.Gerekmiyor,
            ProvizyonTakipNo = hasta.Guvence == SosyalGuvence.SGK ? "S" + _r.Next(100_000, 999_999) : null,
        };
        if (hataTipi == 6 && hasta.Guvence == SosyalGuvence.SGK)
        {
            b.ProvizyonDurumu = ProvizyonDurumu.Basarisiz;
            b.ProvizyonTakipNo = null;
            b.ProvizyonMesaji = "[ZAMAN_ASIMI] MEDULA yanıt vermedi (zaman aşımı).";
        }

        b.Istemler.Add(new HizmetIstemi { SutKodu = ReferansVeri.MuayeneSutKodu, SutIslem = sut[ReferansVeri.MuayeneSutKodu], IstemZamani = zaman });

        // Bugünün başvurularının çoğu henüz muayene olmamış (bekleyen hasta).
        if (bugunMu && _r.NextDouble() < 0.6)
        {
            db.Basvurular.Add(b);
            await db.SaveChangesAsync(ct);
            return;
        }

        b.Muayene = new Muayene
        {
            Sikayet = s.Sikayet,
            Bulgu = hataTipi == 1 ? null : s.Bulgu,
            GuncellemeZamani = zaman.AddMinutes(10),
        };
        if (hataTipi != 2)
            foreach (var (kod, idx) in s.Tanilar.Select((k, i) => (k, i)))
                b.Tanilar.Add(new Tani { Icd10Kodu = kod, Tip = idx == 0 ? TaniTipi.Kesin : TaniTipi.On, EklenmeZamani = zaman.AddMinutes(12) });

        var istemZamani = zaman.AddMinutes(15);
        foreach (var i in s.Istemler)
        {
            var endikasyon = hataTipi == 0 && sut[i.Sut].EndikasyonZorunlu ? null : i.Endikasyon;
            b.Istemler.Add(new HizmetIstemi { SutKodu = i.Sut, SutIslem = sut[i.Sut], Endikasyon = endikasyon, IstemZamani = istemZamani });
        }
        if (hataTipi == 3) // mükerrer
        {
            var ilk = b.Istemler.Last();
            b.Istemler.Add(new HizmetIstemi { SutKodu = ilk.SutKodu, SutIslem = ilk.SutIslem, Endikasyon = ilk.Endikasyon, IstemZamani = istemZamani.AddMinutes(30) });
        }
        if (hataTipi == 5) // tanı-işlem uyumsuzluğu: tiroid tanısı olmadan TSH
            b.Istemler.Add(new HizmetIstemi { SutKodu = "904150", SutIslem = sut["904150"], Endikasyon = "Rutin kontrol amaçlı istendi", IstemZamani = istemZamani });

        // Sonuçlar (hata tipi 7: sonuç girilmemiş)
        foreach (var istem in b.Istemler.Where(x => hataTipi != 7))
        {
            var islem = sut[istem.SutKodu];
            if (islem.Kategori == IslemKategorisi.Laboratuvar)
            {
                foreach (var lk in islem.LoincKodlari)
                {
                    var t = loinc[lk];
                    var alt = t.RefAlt ?? 0; var ust = t.RefUst ?? alt * 2 + 1;
                    var deger = Math.Round(alt + (ust - alt) * (decimal)(_r.NextDouble() * 1.4 - 0.2), 2);
                    var (refDisi, panik) = LabDegerlendirme.Degerlendir(t, deger);
                    istem.Sonuclar.Add(new LabSonuc { LoincKodu = lk, LoincTest = t, Deger = deger, ReferansDisi = refDisi, Panik = panik, SonucZamani = istemZamani.AddHours(2) });
                }
            }
            else if (islem.Kategori == IslemKategorisi.Goruntuleme)
            {
                istem.SonucRaporu = "Belirgin patolojik bulgu saptanmadı. (Sentetik rapor)";
            }
        }

        // Önce kaydet ki istem satırları gerçek Id alsın; kural motoru satırları Id ile ayırt eder.
        b.Durum = BasvuruDurumu.MuayeneTamamlandi;
        db.Basvurular.Add(b);
        await db.SaveChangesAsync(ct);

        var sonuc = faturaDenetimi.Denetle(b);
        if (sonuc.FaturalanabilirMi && !bugunMu)
        {
            b.Durum = BasvuruDurumu.Faturalandi;
            b.FaturaZamani = zaman.AddHours(4);
            await db.SaveChangesAsync(ct);
        }

        // e-Nabız paketleri: geçmiş günler gönderilmiş sayılır, birkaçı başarısız kalmış olur.
        var paketler = new List<ENabizPaket>
        {
            ENabizPaketUretici.YeniPaket(b.Id, ENabizPaketUretici.Muayene, paketUretici.MuayenePaketi(b), zaman.AddMinutes(20)),
        };
        foreach (var istem in b.Istemler.Where(x => x.Sonuclar.Count > 0))
            paketler.Add(ENabizPaketUretici.YeniPaket(b.Id, ENabizPaketUretici.LabSonuc, paketUretici.LabSonucPaketi(b, istem), istemZamani.AddHours(2)));
        if (b.Durum == BasvuruDurumu.Faturalandi)
            paketler.Add(ENabizPaketUretici.YeniPaket(b.Id, ENabizPaketUretici.Cikis, paketUretici.CikisPaketi(b, b.FaturaZamani!.Value), b.FaturaZamani.Value));

        foreach (var p in paketler)
        {
            if (bugunMu) continue; // bugünküler gerçekten kuyruğa girsin, arka plan servisi göndersin
            p.DenemeSayisi = 1;
            if (_r.NextDouble() < 0.04)
            {
                p.Durum = PaketDurumu.Basarisiz;
                p.DenemeSayisi = 6;
                p.SonHata = "[E900] e-Nabız servisi geçici olarak yanıt veremiyor.";
            }
            else
            {
                p.Durum = PaketDurumu.Gonderildi;
                p.GonderimZamani = p.OlusturmaZamani.AddSeconds(_r.Next(1, 30));
                p.SysTakipNo = $"SYS{p.OlusturmaZamani:yyMMdd}{_r.Next(100000, 999999)}";
            }
        }
        db.ENabizPaketleri.AddRange(paketler);
        await db.SaveChangesAsync(ct);
    }
}
