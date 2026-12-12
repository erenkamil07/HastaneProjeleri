using MiniHBYS.Core.Faturalama;

namespace MiniHBYS.Api.Veri;

/// <summary>
/// Referans (kodlama) verisi.
/// - ICD-10 kodları WHO ICD-10 sınıflamasından küçük bir alt kümedir.
/// - LOINC kodları gerçek LOINC kodlarıdır; referans/panik aralıkları eğitim amaçlı yaklaşık değerlerdir.
/// - SUT ve branş kodları ile fiyatlar TEMSİLİDİR; gerçek SUT eklerinden doğrulanmadan kullanılmamalıdır.
/// </summary>
public static class ReferansVeri
{
    public static readonly Brans[] Branslar =
    [
        new() { Kod = "1100", Ad = "İç Hastalıkları" },
        new() { Kod = "1200", Ad = "Çocuk Sağlığı ve Hastalıkları" },
        new() { Kod = "1500", Ad = "Genel Cerrahi" },
        new() { Kod = "1700", Ad = "Kadın Hastalıkları ve Doğum" },
        new() { Kod = "1800", Ad = "Kardiyoloji" },
        new() { Kod = "2000", Ad = "Nöroloji" },
        new() { Kod = "2600", Ad = "Kulak Burun Boğaz" },
        new() { Kod = "3000", Ad = "Üroloji" },
    ];

    public static readonly Icd10[] Icd10Kodlari =
    [
        new() { Kod = "A09", Ad = "İnfeksiyöz olduğu düşünülen gastroenterit ve kolit" },
        new() { Kod = "B34.9", Ad = "Viral enfeksiyon, tanımlanmamış" },
        new() { Kod = "C50.9", Ad = "Meme malign neoplazmı, tanımlanmamış" },
        new() { Kod = "C61", Ad = "Prostat malign neoplazmı" },
        new() { Kod = "D50.9", Ad = "Demir eksikliği anemisi, tanımlanmamış" },
        new() { Kod = "E03.9", Ad = "Hipotiroidizm, tanımlanmamış" },
        new() { Kod = "E05.9", Ad = "Tirotoksikoz, tanımlanmamış" },
        new() { Kod = "E11.9", Ad = "Tip 2 diabetes mellitus, komplikasyonsuz" },
        new() { Kod = "E66.9", Ad = "Obezite, tanımlanmamış" },
        new() { Kod = "E78.5", Ad = "Hiperlipidemi, tanımlanmamış" },
        new() { Kod = "F32.9", Ad = "Depresif epizod, tanımlanmamış" },
        new() { Kod = "F41.1", Ad = "Yaygın anksiyete bozukluğu" },
        new() { Kod = "G43.9", Ad = "Migren, tanımlanmamış" },
        new() { Kod = "G44.2", Ad = "Gerilim tipi baş ağrısı" },
        new() { Kod = "I10", Ad = "Esansiyel (primer) hipertansiyon" },
        new() { Kod = "I20.9", Ad = "Angina pektoris, tanımlanmamış" },
        new() { Kod = "I25.1", Ad = "Aterosklerotik kalp hastalığı" },
        new() { Kod = "I48", Ad = "Atriyal fibrilasyon ve flutter" },
        new() { Kod = "J02.9", Ad = "Akut farenjit, tanımlanmamış" },
        new() { Kod = "J03.9", Ad = "Akut tonsillit, tanımlanmamış" },
        new() { Kod = "J06.9", Ad = "Akut üst solunum yolu enfeksiyonu, tanımlanmamış" },
        new() { Kod = "J18.9", Ad = "Pnömoni, tanımlanmamış" },
        new() { Kod = "J20.9", Ad = "Akut bronşit, tanımlanmamış" },
        new() { Kod = "J45.9", Ad = "Astım, tanımlanmamış" },
        new() { Kod = "K21.9", Ad = "Gastro-özofageal reflü hastalığı, özofajitsiz" },
        new() { Kod = "K29.7", Ad = "Gastrit, tanımlanmamış" },
        new() { Kod = "K80.2", Ad = "Safra kesesi taşı, kolesistitsiz" },
        new() { Kod = "M17.9", Ad = "Gonartroz, tanımlanmamış" },
        new() { Kod = "M54.5", Ad = "Bel ağrısı" },
        new() { Kod = "N20.0", Ad = "Böbrek taşı" },
        new() { Kod = "N39.0", Ad = "İdrar yolu enfeksiyonu, yeri belirtilmemiş" },
        new() { Kod = "N40", Ad = "Prostat hiperplazisi" },
        new() { Kod = "N63", Ad = "Memede tanımlanmamış kitle" },
        new() { Kod = "R05", Ad = "Öksürük" },
        new() { Kod = "R07.4", Ad = "Göğüs ağrısı, tanımlanmamış" },
        new() { Kod = "R10.4", Ad = "Karın ağrısı, diğer ve tanımlanmamış" },
        new() { Kod = "R42", Ad = "Baş dönmesi" },
        new() { Kod = "R50.9", Ad = "Ateş, tanımlanmamış" },
        new() { Kod = "R51", Ad = "Baş ağrısı" },
        new() { Kod = "R73.0", Ad = "Anormal glukoz tolerans testi" },
        new() { Kod = "Z00.0", Ad = "Genel tıbbi muayene" },
        new() { Kod = "Z12.3", Ad = "Meme neoplazmı için özel tarama muayenesi" },
        new() { Kod = "Z12.5", Ad = "Prostat neoplazmı için özel tarama muayenesi" },
    ];

    public static readonly LoincTest[] LoincTestleri =
    [
        new() { Kod = "718-7", Ad = "Hemoglobin", Birim = "g/dL", RefAlt = 12, RefUst = 17, PanikAlt = 7, PanikUst = 20 },
        new() { Kod = "6690-2", Ad = "Lökosit (WBC)", Birim = "10^3/µL", RefAlt = 4, RefUst = 10, PanikAlt = 2, PanikUst = 30 },
        new() { Kod = "777-3", Ad = "Trombosit", Birim = "10^3/µL", RefAlt = 150, RefUst = 400, PanikAlt = 20, PanikUst = 1000 },
        new() { Kod = "2345-7", Ad = "Glukoz (serum)", Birim = "mg/dL", RefAlt = 70, RefUst = 100, PanikAlt = 40, PanikUst = 500 },
        new() { Kod = "4548-4", Ad = "HbA1c", Birim = "%", RefAlt = 4, RefUst = 5.6m },
        new() { Kod = "2160-0", Ad = "Kreatinin", Birim = "mg/dL", RefAlt = 0.6m, RefUst = 1.2m, PanikUst = 7 },
        new() { Kod = "2951-2", Ad = "Sodyum", Birim = "mmol/L", RefAlt = 136, RefUst = 145, PanikAlt = 120, PanikUst = 160 },
        new() { Kod = "2823-3", Ad = "Potasyum", Birim = "mmol/L", RefAlt = 3.5m, RefUst = 5.1m, PanikAlt = 2.8m, PanikUst = 6.2m },
        new() { Kod = "1742-6", Ad = "ALT", Birim = "U/L", RefAlt = 7, RefUst = 56 },
        new() { Kod = "3016-3", Ad = "TSH", Birim = "mIU/L", RefAlt = 0.4m, RefUst = 4 },
        new() { Kod = "1988-5", Ad = "CRP", Birim = "mg/L", RefAlt = 0, RefUst = 5 },
        new() { Kod = "2093-3", Ad = "Total kolesterol", Birim = "mg/dL", RefAlt = 0, RefUst = 200 },
        new() { Kod = "2857-1", Ad = "PSA (total)", Birim = "ng/mL", RefAlt = 0, RefUst = 4 },
    ];

    public const string MuayeneSutKodu = "520030";

    public static readonly SutIslem[] SutIslemleri =
    [
        // Muayene
        new() { Kod = MuayeneSutKodu, Ad = "Normal poliklinik muayenesi", Kategori = IslemKategorisi.Muayene, Fiyat = 150 },

        // Laboratuvar
        new() { Kod = "901620", Ad = "Hemogram (tam kan sayımı)", Kategori = IslemKategorisi.Laboratuvar, Fiyat = 45, LoincKodlari = ["718-7", "6690-2", "777-3"] },
        new() { Kod = "900200", Ad = "Glukoz", Kategori = IslemKategorisi.Laboratuvar, Fiyat = 20, LoincKodlari = ["2345-7"] },
        new() { Kod = "900890", Ad = "Hemoglobin A1c", Kategori = IslemKategorisi.Laboratuvar, Fiyat = 80, EndikasyonZorunlu = true, UyumluTaniOnekleri = ["E10", "E11", "E12", "E13", "E14", "R73", "O24"], LoincKodlari = ["4548-4"] },
        new() { Kod = "900920", Ad = "Kreatinin", Kategori = IslemKategorisi.Laboratuvar, Fiyat = 20, LoincKodlari = ["2160-0"] },
        new() { Kod = "901180", Ad = "Elektrolitler (Na, K)", Kategori = IslemKategorisi.Laboratuvar, Fiyat = 25, LoincKodlari = ["2951-2", "2823-3"] },
        new() { Kod = "900260", Ad = "ALT", Kategori = IslemKategorisi.Laboratuvar, Fiyat = 20, LoincKodlari = ["1742-6"] },
        new() { Kod = "904150", Ad = "TSH", Kategori = IslemKategorisi.Laboratuvar, Fiyat = 60, EndikasyonZorunlu = true, UyumluTaniOnekleri = ["E0", "R00", "R63", "F32", "F41"], LoincKodlari = ["3016-3"] },
        new() { Kod = "901450", Ad = "CRP", Kategori = IslemKategorisi.Laboratuvar, Fiyat = 30, LoincKodlari = ["1988-5"] },
        new() { Kod = "900810", Ad = "Total kolesterol", Kategori = IslemKategorisi.Laboratuvar, Fiyat = 20, LoincKodlari = ["2093-3"] },
        new() { Kod = "904570", Ad = "PSA (total)", Kategori = IslemKategorisi.Laboratuvar, Fiyat = 70, EndikasyonZorunlu = true, CinsiyetKisiti = Cinsiyet.Erkek, UyumluTaniOnekleri = ["N40", "C61", "R39", "Z12.5"], LoincKodlari = ["2857-1"] },

        // Görüntüleme
        new() { Kod = "800010", Ad = "Akciğer grafisi (PA)", Kategori = IslemKategorisi.Goruntuleme, Fiyat = 60, UyumluTaniOnekleri = ["J", "R05", "R06", "R07", "R50", "I"] },
        new() { Kod = "804010", Ad = "Tüm batın ultrasonografi", Kategori = IslemKategorisi.Goruntuleme, Fiyat = 200, EndikasyonZorunlu = true, UyumluTaniOnekleri = ["K", "R10", "N20", "N39", "N40", "A09"] },
        new() { Kod = "803200", Ad = "Mamografi (bilateral)", Kategori = IslemKategorisi.Goruntuleme, Fiyat = 250, EndikasyonZorunlu = true, CinsiyetKisiti = Cinsiyet.Kadin, UyumluTaniOnekleri = ["C50", "N6", "Z12.3", "R92"] },
        new() { Kod = "805110", Ad = "Beyin MR (kontrastsız)", Kategori = IslemKategorisi.Goruntuleme, Fiyat = 900, EndikasyonZorunlu = true, MinBasamak = 2, UyumluTaniOnekleri = ["G", "R51", "R42", "I6", "S06"] },
        new() { Kod = "806300", Ad = "PET-BT (tüm vücut)", Kategori = IslemKategorisi.Goruntuleme, Fiyat = 6000, EndikasyonZorunlu = true, MinBasamak = 3, UyumluTaniOnekleri = ["C"] },

        // Girişimsel / diğer
        new() { Kod = "701010", Ad = "EKG çekimi ve değerlendirmesi", Kategori = IslemKategorisi.Girisimsel, Fiyat = 40, GunlukMaxAdet = 2 },
        new() { Kod = "530010", Ad = "Kas içi enjeksiyon", Kategori = IslemKategorisi.Girisimsel, Fiyat = 15, GunlukMaxAdet = 3 },
        new() { Kod = "530200", Ad = "Küçük pansuman", Kategori = IslemKategorisi.Girisimsel, Fiyat = 30, GunlukMaxAdet = 2 },
        new() { Kod = "703040", Ad = "Koroner anjiyografi", Kategori = IslemKategorisi.Girisimsel, Fiyat = 5000, EndikasyonZorunlu = true, MinBasamak = 3, UyumluTaniOnekleri = ["I20", "I21", "I25", "R07"] },
    ];

    public static readonly (string Ad, string Soyad, string Brans)[] Hekimler =
    [
        ("Ayşe", "Kaplan", "1100"), ("Mehmet", "Aydın", "1100"),
        ("Zeynep", "Arslan", "1200"), ("Can", "Öztürk", "1200"),
        ("Burak", "Şahin", "1500"), ("Elif", "Yıldız", "1500"),
        ("Selin", "Demir", "1700"), ("Deniz", "Koç", "1700"),
        ("Murat", "Çelik", "1800"), ("Gizem", "Aksoy", "1800"),
        ("Emre", "Polat", "2000"), ("Cansu", "Erdem", "2000"),
        ("Oğuz", "Kurt", "2600"), ("Ebru", "Taş", "2600"),
        ("Hakan", "Bulut", "3000"), ("Seda", "Güneş", "3000"),
    ];
}
