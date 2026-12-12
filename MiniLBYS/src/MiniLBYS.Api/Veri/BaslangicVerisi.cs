using Microsoft.EntityFrameworkCore;
using MiniLBYS.Api.Alan;
using MiniLBYS.Api.Guvenlik;

namespace MiniLBYS.Api.Veri;

/// <summary>
/// Referans verisi (testler, cihazlar, eşleştirmeler), demo kullanıcıları ve SENTETİK geçmiş.
/// Geçmiş 10 günün onaylı sonuçları delta kontrolüne ve TAT raporuna veri sağlar. Hastalar gerçek değildir.
/// </summary>
public sealed class BaslangicVerisi(LbysDbContext db, ILogger<BaslangicVerisi> log)
{
    public const string DemoSifre = "Demo.2026!";
    private readonly Random _r = new(7);

    // LOINC, ad, kısa ad, bölüm, numune, birim, ondalık, ref alt/üst, panik alt/üst, delta eşiği %, otomatik onay
    private static readonly Test[] Testler =
    [
        T("2345-7", "Glukoz", "GLU", "Biyokimya", NumuneTipi.Serum, "mg/dL", 0, 70, 100, 40, 450, 50),
        T("3091-6", "Üre", "ÜRE", "Biyokimya", NumuneTipi.Serum, "mg/dL", 0, 17, 43, null, 200, 50),
        T("2160-0", "Kreatinin", "KREA", "Biyokimya", NumuneTipi.Serum, "mg/dL", 2, 0.6m, 1.2m, null, 7, 30),
        T("1742-6", "Alanin aminotransferaz", "ALT", "Biyokimya", NumuneTipi.Serum, "U/L", 0, 0, 41, null, 1000, 100),
        T("1920-8", "Aspartat aminotransferaz", "AST", "Biyokimya", NumuneTipi.Serum, "U/L", 0, 0, 40, null, 1000, 100),
        T("2951-2", "Sodyum", "Na", "Biyokimya", NumuneTipi.Serum, "mmol/L", 0, 136, 145, 120, 160, 5),
        T("2823-3", "Potasyum", "K", "Biyokimya", NumuneTipi.Serum, "mmol/L", 1, 3.5m, 5.1m, 2.8m, 6.2m, 20),
        T("1988-5", "C-reaktif protein", "CRP", "Biyokimya", NumuneTipi.Serum, "mg/L", 1, 0, 5, null, null, null),
        T("2093-3", "Total kolesterol", "KOL", "Biyokimya", NumuneTipi.Serum, "mg/dL", 0, null, 200, null, null, null),
        T("6690-2", "Lökosit (WBC)", "WBC", "Hematoloji", NumuneTipi.TamKan, "10³/µL", 2, 4, 10, 2, 30, 100),
        T("789-8", "Eritrosit (RBC)", "RBC", "Hematoloji", NumuneTipi.TamKan, "10⁶/µL", 2, 4.2m, 5.4m, null, null, 20),
        T("718-7", "Hemoglobin", "HGB", "Hematoloji", NumuneTipi.TamKan, "g/dL", 1, 12, 16, 7, 20, 20),
        T("4544-3", "Hematokrit", "HCT", "Hematoloji", NumuneTipi.TamKan, "%", 1, 36, 48, 20, 60, 20),
        T("787-2", "Ortalama eritrosit hacmi (MCV)", "MCV", "Hematoloji", NumuneTipi.TamKan, "fL", 1, 80, 100, null, null, 10),
        T("777-3", "Trombosit (PLT)", "PLT", "Hematoloji", NumuneTipi.TamKan, "10³/µL", 0, 150, 400, 50, 1000, 50),
    ];

    private static int _sira;
    private static Test T(string loinc, string ad, string kisa, string bolum, NumuneTipi n, string birim, int ondalik,
        decimal? ra, decimal? ru, decimal? pa, decimal? pu, decimal? delta) => new()
    {
        LoincKodu = loinc, Ad = ad, KisaAd = kisa, Bolum = bolum, NumuneTipi = n, Birim = birim, Ondalik = ondalik,
        RefAlt = ra, RefUst = ru, PanikAlt = pa, PanikUst = pu, DeltaEsikYuzde = delta, Sira = ++_sira,
        // CRP gibi klinik yoruma çok açık testler uzman isteğiyle otomatik onaya kapatılabilir.
        OtomatikOnay = loinc != "1988-5",
    };

    public async Task YukleAsync(CancellationToken ct = default)
    {
        if (await db.Testler.AnyAsync(ct)) return;
        log.LogInformation("Başlangıç verisi yükleniyor...");
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        db.Testler.AddRange(Testler);
        db.Cihazlar.AddRange(
            new Cihaz
            {
                Kod = "BIOKIM-1", Ad = "Biyokimya analizörü (sanal)", Protokol = "ASTM", Port = 7001, NumuneTipi = NumuneTipi.Serum,
                Eslesmeler =
                [
                    E("GLU", "2345-7"), E("UREA", "3091-6"), E("CREA", "2160-0"), E("ALT", "1742-6"), E("AST", "1920-8"),
                    E("NA", "2951-2"), E("K", "2823-3"), E("CRP", "1988-5"), E("CHOL", "2093-3"),
                ],
            },
            new Cihaz
            {
                Kod = "HEMATO-1", Ad = "Hemogram analizörü (sanal)", Protokol = "HL7", Port = 7002, NumuneTipi = NumuneTipi.TamKan,
                Eslesmeler =
                [
                    E("WBC", "6690-2"), E("RBC", "789-8"), E("HGB", "718-7", 0.1m), // cihaz g/L gönderir → g/dL
                    E("HCT", "4544-3"), E("MCV", "787-2"), E("PLT", "777-3"),
                ],
            });

        Kullanici[] kullanicilar =
        [
            new() { KullaniciAdi = "kabul", AdSoyad = "Deniz Aksoy (Numune Kabul)", Rol = Roller.Kabul },
            new() { KullaniciAdi = "teknisyen", AdSoyad = "Burak Yalçın (Lab. Teknisyeni)", Rol = Roller.Teknisyen },
            new() { KullaniciAdi = "uzman", AdSoyad = "Uzm. Dr. Elif Sarı (Biyokimya)", Rol = Roller.Uzman },
        ];
        foreach (var k in kullanicilar) k.SifreHash = GirisUclari.Hashle(k, DemoSifre);
        db.Kullanicilar.AddRange(kullanicilar);

        var hastalar = HastalarUret(40);
        db.Hastalar.AddRange(hastalar);
        await db.SaveChangesAsync(ct);

        await GecmisUretAsync(hastalar, ct);
        await tx.CommitAsync(ct);
        log.LogInformation("Başlangıç verisi yüklendi.");
    }

    private static CihazTestEslesme E(string cihazKodu, string loinc, decimal carpan = 1) =>
        new() { CihazTestKodu = cihazKodu, LoincKodu = loinc, Carpan = carpan };

    private List<Hasta> HastalarUret(int n)
    {
        string[] erkek = ["Ahmet", "Mehmet", "Mustafa", "Ali", "Hüseyin", "Yusuf", "Emre", "Murat", "Serkan", "Tolga"];
        string[] kadin = ["Fatma", "Ayşe", "Emine", "Zeynep", "Elif", "Merve", "Esra", "Derya", "Sibel", "Özlem"];
        string[] soyad = ["Yılmaz", "Kaya", "Demir", "Şahin", "Çelik", "Yıldız", "Öztürk", "Aydın", "Özdemir", "Arslan", "Doğan", "Kılıç"];
        var liste = new List<Hasta>();
        var tcknler = new HashSet<string>();
        while (liste.Count < n)
        {
            var e = _r.Next(2) == 0;
            var tckn = Tckn("9" + _r.Next(10_000_000, 99_999_999));
            if (!tcknler.Add(tckn)) continue;
            liste.Add(new Hasta
            {
                Tckn = tckn, Ad = (e ? erkek : kadin)[_r.Next(10)], Soyad = soyad[_r.Next(soyad.Length)],
                DogumTarihi = DateOnly.FromDateTime(DateTime.Today.AddDays(-_r.Next(18 * 365, 85 * 365))),
                Cinsiyet = e ? Cinsiyet.Erkek : Cinsiyet.Kadin,
            });
        }
        return liste;
    }

    /// <summary>İlk 9 haneden algoritmik olarak geçerli (sentetik) TCKN üretir.</summary>
    private static string Tckn(string ilk9)
    {
        var d = ilk9.Select(c => c - '0').ToArray();
        var d10 = (((d[0] + d[2] + d[4] + d[6] + d[8]) * 7 - (d[1] + d[3] + d[5] + d[7])) % 10 + 10) % 10;
        var d11 = (d.Sum() + d10) % 10;
        return ilk9 + d10 + d11;
    }

    /// <summary>
    /// Geçmiş günlerde kabul edilmiş, cihazdan geçmiş ve onaylanmış numuneler. Süreler (kabul → sonuç → onay)
    /// gerçekçi dağılımla üretilir; acil numuneler daha hızlıdır.
    /// </summary>
    private async Task GecmisUretAsync(List<Hasta> hastalar, CancellationToken ct)
    {
        var testler = await db.Testler.ToDictionaryAsync(t => t.LoincKodu, ct);
        var biyokimya = testler.Values.Where(t => t.NumuneTipi == NumuneTipi.Serum).ToList();
        var hemogram = testler.Values.Where(t => t.NumuneTipi == NumuneTipi.TamKan).ToList();
        string[] birimler = ["Dahiliye Polikliniği", "Acil Servis", "Kardiyoloji Polikliniği", "Genel Cerrahi Servisi", "Nefroloji Polikliniği"];
        var sira = 0;

        for (var gun = 10; gun >= 1; gun--)
        {
            var tarih = DateTime.Today.AddDays(-gun);
            for (var i = 0; i < 12; i++)
            {
                var hasta = hastalar[_r.Next(hastalar.Count)];
                var acil = _r.NextDouble() < 0.25;
                var kabul = tarih.AddHours(8).AddMinutes(_r.Next(0, 9 * 60));
                foreach (var (tip, havuz) in new[] { (NumuneTipi.Serum, biyokimya), (NumuneTipi.TamKan, hemogram) })
                {
                    if (tip == NumuneTipi.TamKan && _r.NextDouble() < 0.4) continue;
                    var secilen = tip == NumuneTipi.TamKan ? havuz : havuz.OrderBy(_ => _r.Next()).Take(_r.Next(3, 7)).ToList();
                    var analizDk = acil ? _r.Next(15, 45) : _r.Next(35, 120);
                    var onayDk = acil ? _r.Next(5, 25) : _r.Next(15, 180);
                    var sonucZ = kabul.AddMinutes(analizDk);
                    var onayZ = sonucZ.AddMinutes(onayDk);
                    var n = new Numune
                    {
                        Barkod = $"{tarih:yyMMdd}{9_0000 + ++sira:D5}", HastaId = hasta.Id, NumuneTipi = tip,
                        Oncelik = acil ? Oncelik.Acil : Oncelik.Rutin, IsteyenBirim = acil ? "Acil Servis" : birimler[_r.Next(birimler.Length)],
                        IstemZamani = kabul.AddMinutes(-_r.Next(5, 40)), KabulZamani = kabul, KabulEden = "kabul",
                        Durum = NumuneDurumu.Onaylandi, OnayZamani = onayZ,
                    };
                    foreach (var t in secilen)
                    {
                        var deger = Uret(t);
                        var dg = SonucDegerlendirici.Degerlendir(t, deger, "N", null, null, sonucZ);
                        var tetkik = new Tetkik { LoincKodu = t.LoincKodu, Durum = TetkikDurumu.Onaylandi };
                        var cihaz = tip == NumuneTipi.Serum ? "BIOKIM-1" : "HEMATO-1";
                        var sonuc = new Sonuc
                        {
                            CihazKodu = cihaz, HamDeger = deger.ToString(System.Globalization.CultureInfo.InvariantCulture), Deger = deger,
                            CihazBayragi = dg.Bayrak, OlcumZamani = sonucZ, AlinmaZamani = sonucZ, Bayrak = dg.Bayrak, Panik = dg.Panik,
                            OtomatikOnaylandi = dg.OtomatikOnay, OnayEngelleri = dg.Engeller.Count > 0 ? string.Join("; ", dg.Engeller) : null,
                            TeknikOnaylayan = dg.OtomatikOnay ? "OTOMATIK" : "teknisyen",
                            TeknikOnayZamani = dg.OtomatikOnay ? sonucZ : sonucZ.AddMinutes(onayDk / 2.0),
                            UzmanOnaylayan = "uzman", UzmanOnayZamani = onayZ,
                        };
                        if (dg.Panik)
                            sonuc.PanikBildirim = new PanikBildirim
                            {
                                BildirilenKisi = "Nöbetçi hekim", BildirimYolu = "Telefon", GeriOkumaYapildi = true,
                                BildirimZamani = sonucZ.AddMinutes(_r.Next(3, 45)), Bildiren = "teknisyen",
                            };
                        tetkik.Sonuclar.Add(sonuc);
                        n.Tetkikler.Add(tetkik);
                    }
                    db.Numuneler.Add(n);
                }
            }
        }
        await db.SaveChangesAsync(ct);
    }

    private decimal Uret(Test t)
    {
        var alt = t.RefAlt ?? 0;
        var ust = t.RefUst ?? alt * 2 + 10;
        var orta = (alt + ust) / 2;
        var yay = (ust - alt) / 2;
        var p = _r.NextDouble();
        var z = p < 0.02 ? 3.5 : p < 0.15 ? 1.4 : (_r.NextDouble() * 1.6 - 0.8);
        if (_r.Next(2) == 0) z = -z;
        return Math.Max(0, Math.Round(orta + (decimal)z * yay, t.Ondalik));
    }
}
