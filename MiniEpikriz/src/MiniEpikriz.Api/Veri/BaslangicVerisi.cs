using System.Diagnostics;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using MiniEpikriz.Api.Alan;
using MiniEpikriz.Api.Guvenlik;

namespace MiniEpikriz.Api.Veri;

/// <summary>
/// Sentetik klinik veri: 3 servis, 11 vaka şablonundan ~40 yatış (son 5 hafta). Eski taburcuların epikrizi
/// onaylı (bazılarında hekim düzeltmesiyle), yeni taburcular taslakta ya da bekliyor, yatanlar için ara taslaklar var.
/// </summary>
public sealed class BaslangicVerisi(EpikrizDbContext db, EpikrizServisi servis, TimeProvider zaman, ILogger<BaslangicVerisi> log)
{
    public const string DemoSifre = "Demo.2026!";
    private readonly Random rnd = new(42);

    private sealed record Lab(string Test, decimal Bas, decimal? Zirve, decimal Son);
    private sealed record Ilac(string Ad, string Doz, string Yol, string Siklik, int BasGun, int? BitGun, bool Taburcu);
    private sealed record Senaryo(
        string Servis, string Sikayet, (string Kod, TaniTuru Tur)[] Tanilar, int YasMin, int YasMax, int SureMin, int SureMax,
        decimal Ates, int Nabiz, int Sistolik, int Diastolik, int SpO2, Lab[] Labler, Ilac[] Ilaclar,
        string Muayene, string[] Vizitler, string Oneri, (string Yazar, string Metin)? Konsultasyon = null, (string Ad, string Sonuc)? Islem = null);

    private static readonly Senaryo[] Senaryolar =
    [
        new("GOG", "ateş, öksürük ve balgam", [("J18.9", TaniTuru.Kesin)], 45, 85, 5, 8, 38.9m, 112, 105, 65, 90,
            [new("WBC", 16.4m, null, 8.3m), new("CRP", 168m, 195m, 14m), new("PCT", 2.4m, null, 0.3m), new("KRE", 1.1m, null, 0.9m), new("HGB", 13.1m, null, 12.8m)],
            [new("Seftriakson", "1 g", "IV", "2x1", 1, 5, false), new("Klaritromisin", "500 mg", "IV", "2x1", 1, 5, false),
             new("Amoksisilin-klavulanat", "1 g", "PO", "2x1", 5, null, true), new("Parasetamol", "500 mg", "PO", "gerektiğinde 3x1", 1, null, false)],
            "Üç gündür ateş, öksürük ve pürülan balgam yakınması var. Sağ akciğer alt zonda krepitan raller duyuldu. Akciğer grafisinde sağ alt lobda konsolidasyon izlendi.",
            ["Ateşi devam ediyor, oksijen desteği 2 L/dk ile satürasyonu yeterli.", "Ateşi düştü, öksürüğü azaldı; oral alımı iyi.", "Genel durumu iyi, oda havasında satürasyonu yeterli."],
            "Antibiyotik tedavisini 7 güne tamamlaması önerildi. 10 gün sonra göğüs hastalıkları polikliniği kontrolü ve kontrol akciğer grafisi planlandı.",
            Islem: ("Akciğer grafisi", "Sağ alt lob konsolidasyonu")),
        new("GOG", "artan nefes darlığı", [("J44.1", TaniTuru.Kesin), ("J96.0", TaniTuru.Ek)], 55, 85, 4, 7, 37.2m, 104, 140, 85, 86,
            [new("PH", 7.31m, null, 7.39m), new("WBC", 11.8m, null, 9.1m), new("CRP", 32m, null, 6m), new("GLU", 112m, 186m, 128m)],
            [new("Metilprednizolon", "40 mg", "IV", "1x1", 1, 4, false), new("İpratropium-salbutamol nebül", "2,5 ml", "inhaler", "4x1", 1, null, false),
             new("Prednizolon", "32 mg", "PO", "1x1, azaltarak", 4, null, true), new("Tiotropium", "18 mcg", "inhaler", "1x1", 1, null, true)],
            "Kırk paket-yıl sigara öyküsü olan hastanın iki gündür nefes darlığı ve hışıltısı artmış. Bilateral yaygın ronküs ve ekspiryum uzaması mevcut.",
            ["Nebül tedavisiyle hışıltısı azaldı, nazal oksijen 2 L/dk ile izleniyor.", "Oksijen desteği kesildi, mobilize."],
            "Steroid dozunu 5 günde azaltarak kesmesi önerildi. Sigarayı bırakma polikliniğine yönlendirildi; 2 hafta sonra kontrol."),
        new("GOG", "ani başlayan nefes darlığı ve göğüs ağrısı", [("I26.9", TaniTuru.Kesin)], 30, 75, 5, 8, 37.4m, 118, 118, 74, 89,
            [new("TROP", 52m, null, 12m), new("BNP", 640m, null, 180m), new("KRE", 0.9m, null, 0.8m)],
            [new("Enoksaparin", "1 mg/kg", "SC", "2x1", 1, 5, false), new("Apiksaban", "5 mg", "PO", "2x1", 5, null, true)],
            "Uzun yolculuk sonrası ani başlayan nefes darlığı ve plöretik göğüs ağrısı var. Sol baldırda şişlik mevcut.",
            ["Taşikardisi geriledi, nefes darlığı azaldı.", "Oda havasında satürasyonu yeterli, mobilize."],
            "Antikoagülan tedaviye en az 3 ay devam etmesi önerildi. 1 ay sonra göğüs hastalıkları kontrolü.",
            Islem: ("BT pulmoner anjiyografi", "Sağ alt lob segmenter arterlerde dolum defekti")),
        new("DAH", "bulantı, kusma ve halsizlik", [("E11.1", TaniTuru.Kesin)], 18, 60, 3, 6, 37.0m, 118, 98, 60, 97,
            [new("GLU", 486m, null, 142m), new("PH", 7.16m, null, 7.38m), new("K", 5.6m, null, 3.2m), new("NA", 131m, null, 137m), new("KRE", 1.4m, null, 0.9m)],
            [new("İnsülin infüzyonu", "0,1 U/kg/saat", "IV", "sürekli", 1, 2, false), new("İzotonik", "1000 ml", "IV", "4x1", 1, 3, false),
             new("İnsülin glarjin", "20 U", "SC", "1x1", 2, null, true), new("İnsülin aspart", "6 U", "SC", "3x1", 2, null, true),
             new("Potasyum klorür", "20 mEq", "PO", "2x1", 3, null, true)],
            "On yıllık tip 2 diyabet öyküsü olan hastanın iki gündür insülin dozlarını atladığı öğrenildi. Kusma ve karın ağrısı mevcut; dehidrate görünümde.",
            ["İnsülin infüzyonu ile asidozu düzeldi, hipokalemi gelişti; potasyum replasmanı başlandı.", "Oral alımı iyi, subkutan insülin rejimine geçildi."],
            "Diyabet eğitim hemşiresi eğitim verdi. Evde günde 4 kez parmak ucu kan şekeri ölçmesi önerildi. 1 hafta sonra endokrinoloji kontrolü."),
        new("DAH", "ateş, titreme ve sağ yan ağrısı", [("N10", TaniTuru.Kesin)], 20, 75, 4, 6, 39.1m, 116, 108, 64, 96,
            [new("WBC", 18.2m, null, 9.4m), new("CRP", 142m, null, 18m), new("KRE", 1.5m, null, 1.0m)],
            [new("Seftriakson", "1 g", "IV", "2x1", 1, 4, false), new("Siprofloksasin", "500 mg", "PO", "2x1", 4, null, true)],
            "İki gündür ateş, titreme ve sağ yan ağrısı var. Sağ kostovertebral açı hassasiyeti pozitif.",
            ["Ateşi devam ediyor, idrar kültürü bekleniyor.", "İdrar kültüründe E. coli üredi, antibiyogramla tedavi uyumlu."],
            "Antibiyotiği toplam 14 güne tamamlaması önerildi. Tedavi bitiminde idrar kültürü ile dahiliye kontrolü."),
        new("DAH", "idrar miktarında azalma ve halsizlik", [("N17.9", TaniTuru.Kesin), ("I10", TaniTuru.Ek)], 60, 90, 4, 7, 36.8m, 92, 100, 60, 96,
            [new("KRE", 3.4m, 3.8m, 1.4m), new("BUN", 96m, null, 38m), new("K", 5.9m, null, 4.6m), new("NA", 134m, null, 138m)],
            [new("İzotonik", "1000 ml", "IV", "3x1", 1, 4, false), new("Ramipril", "5 mg", "PO", "1x1", 1, 1, false), new("Amlodipin", "5 mg", "PO", "1x1", 2, null, true)],
            "İshal sonrası oral alımı azalan hastanın üç gündür idrar miktarı azalmış. Ramipril kullanıyor. Mukozalar kuru.",
            ["Ramipril kesildi, hidrasyonla idrar çıkışı arttı.", "Böbrek fonksiyonları düzelmeye devam ediyor."],
            "Ramipril başlanmaması, bol sıvı alması önerildi. 1 hafta sonra böbrek fonksiyon testleriyle dahiliye kontrolü."),
        new("DAH", "siyah renkli dışkılama ve baş dönmesi", [("K92.2", TaniTuru.Kesin), ("D64.9", TaniTuru.Ek)], 45, 85, 3, 6, 36.7m, 108, 96, 58, 98,
            [new("HGB", 7.4m, 6.9m, 9.6m), new("BUN", 54m, null, 22m), new("PLT", 210m, null, 245m)],
            [new("Pantoprazol", "80 mg", "IV", "infüzyon", 1, 3, false), new("Eritrosit süspansiyonu", "2 ünite", "IV", "tek doz", 1, 1, false),
             new("Pantoprazol", "40 mg", "PO", "2x1", 3, null, true)],
            "İki gündür melena ve ayağa kalkınca baş dönmesi var. Nonsteroid antiinflamatuvar ilaç kullanım öyküsü mevcut.",
            ["İki ünite eritrosit süspansiyonu verildi, hemodinamisi stabil.", "Melenası olmadı, oral beslenmeye geçildi."],
            "Nonsteroid antiinflamatuvar ilaç kullanmaması önerildi. 8 hafta sonra kontrol endoskopi ile gastroenteroloji kontrolü.",
            ("Gastroenteroloji", "Endoskopide antrumda temiz tabanlı ülser izlendi, kanama bulgusu yok. Öneri: PPI tedavisi 8 hafta."),
            ("Üst GİS endoskopi", "Antrumda Forrest 3 ülser")),
        new("KAR", "nefes darlığı ve bacaklarda şişlik", [("I50.0", TaniTuru.Kesin), ("I10", TaniTuru.Ek)], 55, 90, 5, 9, 36.6m, 98, 150, 90, 91,
            [new("BNP", 6800m, null, 2100m), new("NA", 131m, null, 136m), new("KRE", 1.3m, 1.5m, 1.2m), new("K", 4.1m, null, 4.4m)],
            [new("Furosemid", "40 mg", "IV", "2x1", 1, 5, false), new("Furosemid", "40 mg", "PO", "1x1", 5, null, true),
             new("Spironolakton", "25 mg", "PO", "1x1", 2, null, true), new("Metoprolol süksinat", "25 mg", "PO", "1x1", 3, null, true)],
            "Bir haftadır artan efor dispnesi, ortopne ve bacaklarda şişlik var. Bilateral bazallerde ral ve pretibial gode ödem mevcut.",
            ["Diürezi iyi, ödemi geriliyor; hiponatremi izleniyor.", "Ortopnesi kalmadı, günlük tartı ile 4 kg verdi."],
            "Günlük tartı takibi ve tuz kısıtlaması önerildi. 1 hafta sonra kardiyoloji kontrolü.",
            Islem: ("Ekokardiyografi", "Sol ventrikül ejeksiyon fraksiyonu %30, orta mitral yetmezlik")),
        new("KAR", "göğüs ağrısı", [("I21.4", TaniTuru.Kesin), ("E11.9", TaniTuru.Ek)], 45, 80, 3, 5, 36.7m, 88, 145, 88, 97,
            [new("TROP", 480m, 2860m, 910m), new("GLU", 168m, null, 132m), new("HBA1C", 7.9m, null, 7.9m), new("KRE", 1.0m, null, 1.0m)],
            [new("Asetilsalisilik asit", "100 mg", "PO", "1x1", 1, null, true), new("Klopidogrel", "75 mg", "PO", "1x1", 1, null, true),
             new("Enoksaparin", "60 mg", "SC", "2x1", 1, 2, false), new("Atorvastatin", "80 mg", "PO", "1x1", 1, null, true),
             new("Metoprolol süksinat", "50 mg", "PO", "1x1", 2, null, true), new("Metformin", "1000 mg", "PO", "2x1", 3, null, true)],
            "Dinlenme halinde başlayan, 40 dakika süren baskı tarzında göğüs ağrısı var. EKG'de V4-V6 derivasyonlarında ST depresyonu izlendi.",
            ["Koroner anjiyografi sonrası göğüs ağrısı tekrarlamadı.", "Kardiyak rehabilitasyon eğitimi verildi."],
            "İkili antiplatelet tedaviye 12 ay devam etmesi önerildi. 2 hafta sonra kardiyoloji kontrolü.",
            Islem: ("Koroner anjiyografi", "Sol ön inen arter ortada %90 darlık; stent uygulandı")),
        new("KAR", "çarpıntı", [("I48", TaniTuru.Kesin)], 50, 85, 2, 4, 36.8m, 146, 132, 84, 96,
            [new("K", 3.4m, null, 4.2m), new("TSH", 1.8m, null, 1.8m), new("KRE", 0.9m, null, 0.9m)],
            [new("Diltiazem", "20 mg", "IV", "tek doz", 1, 1, false), new("Diltiazem", "60 mg", "PO", "3x1", 1, null, true), new("Apiksaban", "5 mg", "PO", "2x1", 1, null, true)],
            "Altı saattir süren çarpıntı yakınması var. EKG'de hızlı ventrikül yanıtlı atriyal fibrilasyon izlendi.",
            ["Hız kontrolü sağlandı."],
            "Antikoagülan tedaviyi aksatmaması önerildi. 1 ay sonra ritim holteri ile kardiyoloji kontrolü."),
        new("DAH", "ateş ve halsizlik", [("R50.9", TaniTuru.On)], 25, 70, 3, 5, 38.4m, 104, 112, 70, 97,
            [new("WBC", 12.1m, null, 9.0m), new("CRP", 58m, null, 22m), new("ALT", 88m, null, 61m)],
            [new("Parasetamol", "500 mg", "PO", "gerektiğinde 3x1", 1, null, false)],
            "Beş gündür ateş ve halsizlik yakınması var. Odak saptanmadı.",
            ["Kültür sonuçları bekleniyor, ateşi kontrol altında."],
            "Kültür sonuçlarıyla 1 hafta sonra dahiliye kontrolü."),
    ];

    private static readonly string[] Erkek = ["Ahmet", "Mehmet", "Mustafa", "Hüseyin", "İbrahim", "Hasan", "Ali", "Osman", "Yusuf", "Ömer", "Recep", "Kemal", "Halil", "Süleyman"];
    private static readonly string[] Kadin = ["Fatma", "Ayşe", "Emine", "Hatice", "Zeynep", "Elif", "Meryem", "Şerife", "Zehra", "Sultan", "Hanife", "Hacer", "Leyla", "Nuray"];
    private static readonly string[] Soyad = ["Yılmaz", "Kaya", "Demir", "Şahin", "Çelik", "Yıldız", "Aydın", "Öztürk", "Arslan", "Doğan", "Kılıç", "Aslan", "Çetin", "Kara", "Koç", "Kurt", "Özdemir", "Polat"];

    public async Task YukleAsync()
    {
        if (await db.Servisler.AnyAsync()) return;
        var sw = Stopwatch.StartNew();

        var servisler = new[] { new Servis { Kod = "DAH", Ad = "Dahiliye" }, new Servis { Kod = "KAR", Ad = "Kardiyoloji" }, new Servis { Kod = "GOG", Ad = "Göğüs Hastalıkları" } };
        db.Servisler.AddRange(servisler);
        db.LabTestleri.AddRange(
            T("WBC", "Lökosit", "10³/µL", 4, 10), T("HGB", "Hemoglobin", "g/dL", 12, 16), T("PLT", "Trombosit", "10³/µL", 150, 400),
            T("CRP", "CRP", "mg/L", null, 5), T("PCT", "Prokalsitonin", "ng/mL", null, 0.5m), T("GLU", "Glukoz", "mg/dL", 70, 100),
            T("KRE", "Kreatinin", "mg/dL", 0.6m, 1.2m), T("BUN", "Üre", "mg/dL", 17, 43), T("NA", "Sodyum", "mmol/L", 136, 145),
            T("K", "Potasyum", "mmol/L", 3.5m, 5.1m), T("TROP", "Troponin I", "ng/L", null, 34), T("BNP", "NT-proBNP", "pg/mL", null, 125),
            T("HBA1C", "HbA1c", "%", 4, 6), T("PH", "Kan pH", "", 7.35m, 7.45m), T("ALT", "ALT", "U/L", null, 40), T("TSH", "TSH", "mIU/L", 0.4m, 4));
        db.IcdKodlari.AddRange(
            I("J18.9", "Pnömoni, tanımlanmamış", "pnömoni"), I("J44.1", "KOAH, akut alevlenme ile", "koah"),
            I("J96.0", "Akut solunum yetmezliği", "solunum yetmezliği"), I("I26.9", "Pulmoner emboli, akut kor pulmonale olmaksızın", "pulmoner emboli"),
            I("E11.1", "Tip 2 diyabet, ketoasidoz ile", "ketoasidoz"), I("E11.9", "Tip 2 diyabet, komplikasyonsuz", ""),
            I("E87.6", "Hipokalemi", "hipokalemi"), I("E87.1", "Hiponatremi", "hiponatremi"), I("N10", "Akut piyelonefrit", "piyelonefrit"),
            I("N17.9", "Akut böbrek yetmezliği", "akut böbrek hasarı"), I("I10", "Esansiyel (primer) hipertansiyon", "hipertansiyon"),
            I("K92.2", "Gastrointestinal kanama", "melena"), I("D64.9", "Anemi", "anemi"), I("K25.9", "Mide ülseri", "ülser"),
            I("I50.0", "Konjestif kalp yetmezliği", "kalp yetmezliği"), I("I21.4", "Akut subendokardiyal miyokard enfarktüsü", "nstemi"),
            I("I48", "Atriyal fibrilasyon ve flatter", "atriyal fibrilasyon"), I("I25.1", "Aterosklerotik kalp hastalığı", "koroner arter hastalığı"),
            I("F17.2", "Tütün kullanımına bağlı bozukluk", "sigara"), I("R50.9", "Ateş, tanımlanmamış", ""), I("A41.9", "Sepsis, tanımlanmamış", "sepsis"));
        await db.SaveChangesAsync();
        var sv = servisler.ToDictionary(s => s.Kod);

        var hekimler = new Dictionary<string, (string Kadi, string Ad)>
        {
            ["DAH"] = ("dr.selin", "Dr. Selin Arslan"), ["KAR"] = ("dr.murat", "Dr. Murat Kaya"), ["GOG"] = ("dr.ayse", "Dr. Ayşe Demir"),
        };
        var asistanlar = new Dictionary<string, (string Kadi, string Ad)>
        {
            ["DAH"] = ("asistan.emre", "Dr. Emre Yıldız"), ["KAR"] = ("asistan.ceren", "Dr. Ceren Aksoy"), ["GOG"] = ("asistan.deniz", "Dr. Deniz Kurt"),
        };
        var kullanicilar = new List<Kullanici>();
        foreach (var (kod, h) in hekimler) kullanicilar.Add(new() { KullaniciAdi = h.Kadi, AdSoyad = h.Ad, Rol = Roller.Hekim, ServisId = sv[kod].Id, SifreHash = "" });
        foreach (var (kod, a) in asistanlar) kullanicilar.Add(new() { KullaniciAdi = a.Kadi, AdSoyad = a.Ad, Rol = Roller.Asistan, ServisId = sv[kod].Id, SifreHash = "" });
        kullanicilar.Add(new() { KullaniciAdi = "kalite", AdSoyad = "Kalite Birimi", Rol = Roller.Yonetici, SifreHash = "" });
        var hash = GirisUclari.Hashle(kullanicilar[0], DemoSifre);
        kullanicilar.ForEach(k => k.SifreHash = hash);
        db.Kullanicilar.AddRange(kullanicilar);

        // Yatışlar: her şablondan 3-4 vaka, son 35 güne yayılmış. Son günlerde yatanlar halen yatıyor.
        var bugun = zaman.GetLocalNow().DateTime.Date;
        var yatislar = new List<(Yatis Y, Senaryo S, bool OneriYok)>();
        var protokol = 26040100;
        for (var tur = 0; tur < 4; tur++)
            foreach (var s in Senaryolar)
            {
                if (tur == 3 && rnd.NextDouble() < 0.5) continue;
                var sure = rnd.Next(s.SureMin, s.SureMax + 1);
                var basGunu = rnd.Next(1, 36);
                var yatis = bugun.AddDays(-basGunu).AddHours(rnd.Next(9, 22)).AddMinutes(rnd.Next(0, 60));
                var taburcu = yatis.Date.AddDays(sure).AddHours(rnd.Next(11, 16));
                var yatan = taburcu > zaman.GetLocalNow().DateTime;
                var kadin = rnd.NextDouble() < 0.5;
                var h = new Hasta
                {
                    ProtokolNo = (protokol += rnd.Next(7, 90)).ToString(),
                    AdSoyad = $"{(kadin ? Kadin : Erkek)[rnd.Next(14)]} {Soyad[rnd.Next(Soyad.Length)]}",
                    Cinsiyet = kadin ? Cinsiyet.Kadin : Cinsiyet.Erkek,
                    DogumTarihi = DateOnly.FromDateTime(yatis.AddYears(-rnd.Next(s.YasMin, s.YasMax + 1)).AddDays(-rnd.Next(1, 360))),
                };
                var y = new Yatis
                {
                    Hasta = h, ServisId = sv[s.Servis].Id, SorumluHekim = hekimler[s.Servis].Ad, YatisZamani = yatis,
                    TaburcuZamani = yatan ? null : taburcu, Durum = yatan ? YatisDurumu.Yatan : YatisDurumu.Taburcu, Sikayet = s.Sikayet,
                };
                var oneriYok = rnd.NextDouble() < 0.15;
                Doldur(y, s, sure, yatan ? (bugun - yatis.Date).Days + 1 : sure + 1, hekimler[s.Servis].Ad, asistanlar[s.Servis].Ad, oneriYok);
                yatislar.Add((y, s, oneriYok));
            }
        db.Yatislar.AddRange(yatislar.Select(x => x.Y));
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        // Epikriz geçmişi
        var simdi = zaman.GetLocalNow().DateTime;
        int onayli = 0, taslak = 0;
        foreach (var (y, s, _) in yatislar.OrderBy(x => x.Y.YatisZamani))
        {
            var hekim = Kisi(kullanicilar.First(k => k.KullaniciAdi == hekimler[s.Servis].Kadi));
            var asistan = Kisi(kullanicilar.First(k => k.KullaniciAdi == asistanlar[s.Servis].Kadi));
            if (y.Durum == YatisDurumu.Yatan)
            {
                if (rnd.NextDouble() < 0.4) { await servis.UretAsync(y.Id, Uretici.Kural, asistan); await Zamanla(y.Id, simdi.AddHours(-3)); taslak++; }
                continue;
            }
            var gecen = (simdi - y.TaburcuZamani!.Value).TotalDays;
            if (gecen < 2 && rnd.NextDouble() < 0.5) continue;   // taburcu oldu, epikriz bekliyor

            var eId = await servis.UretAsync(y.Id, Uretici.Kural, asistan);
            var t0 = y.TaburcuZamani.Value.AddHours(-2);
            await Zamanla(y.Id, t0);
            var zar = rnd.NextDouble();
            if (zar < 0.45)
            {
                // Hekim düzeltmesi: bir kaynaklı cümleyi kısaltır, bir kaynaksız cümle ekler.
                var g = (await servis.GorunumAsync(y.Id, hekim))!;
                var bolumler = g.Icerik.Bolumler.Select(b => b.Kod == "SEYIR"
                    ? b with { Cumleler = [.. b.Cumleler, new Cumle("Genel durumu iyi olarak taburcu edildi.", [])] }
                    : b.Kod == "OYKU" && b.Cumleler.Count > 2 ? b with { Cumleler = b.Cumleler.Take(b.Cumleler.Count - 1).ToList() } : b).ToList();
                await servis.DuzenleAsync(eId, g.AktifSurum, bolumler, hekim);
                await Zamanla(y.Id, t0.AddMinutes(25));
            }
            else if (zar < 0.55)
            {
                // Hatalı elle düzeltme: kaynakta olmayan bir değer yazılmış; taslak uyarıyla bekliyor.
                var g = (await servis.GorunumAsync(y.Id, hekim))!;
                var bolumler = g.Icerik.Bolumler.Select(b => b.Kod == "YATIS"
                    ? b with { Cumleler = [.. b.Cumleler, new Cumle($"Yatışta {g.Icerik["SEYIR"]!.Cumleler.Count + 2} gün antibiyotik aldı.", [b.Cumleler[0].Kaynaklar[0]])] }
                    : b).ToList();
                await servis.DuzenleAsync(eId, g.AktifSurum, bolumler, asistan);
                await Zamanla(y.Id, t0.AddMinutes(40));
                taslak++;
                continue;
            }
            if (gecen >= 2)
            {
                var g = (await servis.GorunumAsync(y.Id, hekim))!;
                if (g.Bulgular.All(b => b.Seviye != Seviye.Hata))
                {
                    await servis.OnaylaAsync(eId, g.AktifSurum, hekim);
                    await db.Epikrizler.Where(e => e.Id == eId).ExecuteUpdateAsync(u => u.SetProperty(e => e.OnayZamani, t0.AddHours(rnd.Next(1, 30)).ToUniversalTime()));
                    onayli++;
                    continue;
                }
            }
            taslak++;
        }
        log.LogInformation("Demo verisi yüklendi: {Yatis} yatış, {Onay} onaylı, {Taslak} taslak epikriz ({Sure} ms).", yatislar.Count, onayli, taslak, sw.ElapsedMilliseconds);
    }

    private static LabTest T(string kod, string ad, string birim, decimal? alt, decimal? ust) => new() { Kod = kod, Ad = ad, Birim = birim, RefAlt = alt, RefUst = ust };
    private static IcdKod I(string kod, string ad, string anahtar) => new() { Kod = kod, Ad = ad, Anahtarlar = anahtar };

    private static ClaimsPrincipal Kisi(Kullanici k) => new(new ClaimsIdentity(
    [
        new Claim("unique_name", k.KullaniciAdi), new Claim(ClaimTypes.Role, k.Rol),
        .. (k.ServisId is { } s ? new[] { new Claim("servis", s.ToString()) } : []),
    ], "seed", "unique_name", ClaimTypes.Role));

    /// <summary>Seed sırasında son sürümün ve epikrizin zamanını geçmişe taşır (raporlar gerçekçi görünsün).</summary>
    private async Task Zamanla(int yatisId, DateTime yerel)
    {
        var e = await db.Epikrizler.Where(x => x.YatisId == yatisId).Select(x => new { x.Id, x.AktifSurum }).FirstAsync();
        await db.Surumler.Where(s => s.EpikrizId == e.Id && s.SurumNo == e.AktifSurum)
            .ExecuteUpdateAsync(u => u.SetProperty(s => s.Zaman, yerel.ToUniversalTime()));
    }

    private void Doldur(Yatis y, Senaryo s, int sure, int gunSayisi, string hekim, string asistan, bool oneriYok)
    {
        decimal Oyna(decimal d, decimal oran = 0.08m) => d * (1 + (decimal)(rnd.NextDouble() * 2 - 1) * oran);
        DateTime Gun(int g, int saat) => y.YatisZamani.Date.AddDays(g - 1).AddHours(saat).AddMinutes(rnd.Next(0, 50));
        var iyilesme = Math.Max(2, (int)Math.Ceiling(sure * 0.6));

        foreach (var (kod, tur) in s.Tanilar)
            y.Tanilar.Add(new Tani { IcdKod = kod, Tur = tur, Zaman = y.YatisZamani.AddHours(tur == TaniTuru.Ek ? 20 : 2) });

        // Vitaller: günde 2 ölçüm; ilk %60'lık sürede başlangıçtan normale doğru, sonra stabil.
        for (var g = 1; g <= gunSayisi; g++)
            foreach (var saat in new[] { 8, 20 })
            {
                var z = g == 1 ? y.YatisZamani.AddMinutes(30) : Gun(g, saat);
                if (g == 1 && saat == 20 && z <= y.YatisZamani.AddHours(2)) continue;
                if (y.TaburcuZamani is { } tz && z > tz) continue;
                if (z > zaman.GetLocalNow().DateTime) continue;
                var k = Math.Min(1m, (g - 1 + (saat == 20 ? 0.5m : 0)) / iyilesme);
                y.Vitaller.Add(new Vital
                {
                    Zaman = z,
                    Ates = Math.Round(s.Ates + (36.7m - s.Ates) * k + (decimal)(rnd.NextDouble() * 0.4 - 0.2), 1),
                    Nabiz = (int)Math.Round(s.Nabiz + (78 - s.Nabiz) * k + rnd.Next(-4, 5)),
                    Sistolik = (int)Math.Round(s.Sistolik + (122 - s.Sistolik) * k + rnd.Next(-5, 6)),
                    Diastolik = (int)Math.Round(s.Diastolik + (76 - s.Diastolik) * k + rnd.Next(-3, 4)),
                    SpO2 = Math.Min(99, (int)Math.Round(s.SpO2 + (96 - s.SpO2) * k + rnd.Next(-1, 2))),
                });
            }
        if (y.Vitaller.Count > 0) y.Vitaller[0].Ates = Math.Max(y.Vitaller[0].Ates, s.Ates);

        // Laboratuvar: 1., 2. (zirve), orta ve son gün.
        var labGunleri = new[] { 1, 2, Math.Max(3, (sure + 1) / 2 + 1), sure }.Where(g => g <= gunSayisi).Distinct().OrderBy(g => g).ToList();
        foreach (var l in s.Labler)
        {
            var gunler = l.Bas == l.Son && l.Zirve is null ? new List<int> { 1 } : labGunleri;
            var oran = l.Test == "PH" ? 0.003m : 0.08m; // pH logaritmik: %8 oynama klinik olarak anlamsız
            var bas = Oyna(l.Bas, oran); var son = Oyna(l.Son, oran); var zirve = l.Zirve is { } zv ? Oyna(zv, oran) : bas;
            for (var i = 0; i < gunler.Count; i++)
            {
                var g = gunler[i];
                var d = g == 1 ? bas : g == 2 && l.Zirve is not null ? zirve : (zirve + (son - zirve) * (g - 2m) / Math.Max(1, sure - 2));
                var z = g == 1 ? y.YatisZamani.AddMinutes(50) : Gun(g, 6);
                if (z > zaman.GetLocalNow().DateTime) continue;
                y.Labler.Add(new LabSonuc { TestKod = l.Test, Zaman = z, Deger = Math.Round(d, d < 10 ? 2 : d < 100 ? 1 : 0) });
            }
        }

        foreach (var o in s.Ilaclar.Where(o => o.BasGun <= gunSayisi))
        {
            var bitti = o.BitGun is { } b && b <= gunSayisi;
            var basla = o.BasGun == 1 ? y.YatisZamani.AddHours(1) : Gun(o.BasGun, 10);
            DateTime? bitis = bitti ? Gun(o.BitGun!.Value, 9) : null;
            if (bitis < basla.AddHours(2)) bitis = basla.AddHours(2);
            if (bitis > zaman.GetLocalNow().DateTime || bitis > y.TaburcuZamani) bitis = null;
            y.Orderlar.Add(new Order
            {
                Ilac = o.Ad, Doz = o.Doz, Yol = o.Yol, Siklik = o.Siklik, Baslangic = basla,
                Bitis = bitis, TaburcudaDevam = o.Taburcu && y.TaburcuZamani is not null,
            });
        }

        y.Notlar.Add(new KlinikNot { Tur = NotTuru.Muayene, Zaman = y.YatisZamani.AddMinutes(40), Yazar = asistan, Metin = s.Muayene });
        for (var i = 0; i < s.Vizitler.Length; i++)
        {
            var g = Math.Min(sure, 2 + i * Math.Max(1, (sure - 1) / Math.Max(1, s.Vizitler.Length)));
            if (g > gunSayisi || Gun(g, 9) > zaman.GetLocalNow().DateTime) break;
            var sonVizit = i == s.Vizitler.Length - 1 && y.TaburcuZamani is not null;
            y.Notlar.Add(new KlinikNot
            {
                Tur = NotTuru.Vizit, Zaman = Gun(g, 9), Yazar = hekim,
                Metin = s.Vizitler[i] + (sonVizit && !oneriYok ? " Öneri: " + s.Oneri : ""),
            });
        }
        if (y.TaburcuZamani is not null && !y.Notlar.Any(n => n.Metin.Contains("Öneri:")) && !oneriYok)
            y.Notlar.Add(new KlinikNot { Tur = NotTuru.Vizit, Zaman = y.TaburcuZamani.Value.AddHours(-3), Yazar = hekim, Metin = "Taburcu planlandı. Öneri: " + s.Oneri });
        if (s.Konsultasyon is { } k2 && gunSayisi >= 2)
            y.Notlar.Add(new KlinikNot { Tur = NotTuru.Konsultasyon, Zaman = Gun(2, 14), Yazar = k2.Yazar, Metin = k2.Metin });
        if (s.Islem is { } isl)
            y.Islemler.Add(new Islem { Ad = isl.Ad, Zaman = Gun(Math.Min(2, gunSayisi), 11), Sonuc = isl.Sonuc });
    }
}
