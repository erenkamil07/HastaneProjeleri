namespace MiniLBYS.Api.Veri;

public enum Cinsiyet { Erkek, Kadin }
public enum NumuneTipi { Serum, TamKan }
public enum Oncelik { Rutin, Acil }

public enum NumuneDurumu { Kabul, Cihazda, Sonuclandi, Onaylandi, Red }

public enum TetkikDurumu
{
    Istendi,          // cihaza henüz gitmedi
    CihazaGonderildi, // cihaz sorguladı, iş listesine aldı
    SonucGeldi,       // teknisyen onayı bekliyor
    TeknikOnayli,     // teknisyen (veya otomatik onay) geçti, uzman onayı bekliyor
    Onaylandi,        // uzman onayladı, rapor çıktı
    TekrarIstendi,    // teknisyen tekrar çalışma istedi
}

public class Hasta
{
    public int Id { get; set; }
    public string Tckn { get; set; } = "";
    public string Ad { get; set; } = "";
    public string Soyad { get; set; } = "";
    public DateOnly DogumTarihi { get; set; }
    public Cinsiyet Cinsiyet { get; set; }
}

/// <summary>LBYS test tanımı. Kod LOINC'tir; referans ve panik aralıkları laboratuvarın kendi değerleridir.</summary>
public class Test
{
    public string LoincKodu { get; set; } = "";
    public string Ad { get; set; } = "";
    public string KisaAd { get; set; } = "";
    public string Bolum { get; set; } = "";        // Biyokimya, Hematoloji
    public NumuneTipi NumuneTipi { get; set; }
    public string Birim { get; set; } = "";
    public int Ondalik { get; set; }
    public decimal? RefAlt { get; set; }
    public decimal? RefUst { get; set; }
    public decimal? PanikAlt { get; set; }
    public decimal? PanikUst { get; set; }
    /// <summary>Delta kontrolü eşiği (önceki onaylı sonuca göre % değişim). Boşsa delta kontrolü yapılmaz.</summary>
    public decimal? DeltaEsikYuzde { get; set; }
    /// <summary>Kurallardan geçen sonuç teknisyen onayı beklemeden teknik onaylı sayılsın mı?</summary>
    public bool OtomatikOnay { get; set; } = true;
    public int Sira { get; set; }
}

public class Cihaz
{
    public string Kod { get; set; } = "";
    public string Ad { get; set; } = "";
    public string Protokol { get; set; } = "";     // ASTM, HL7
    public int Port { get; set; }
    public NumuneTipi NumuneTipi { get; set; }
    public bool Aktif { get; set; } = true;
    public List<CihazTestEslesme> Eslesmeler { get; set; } = [];
}

/// <summary>
/// Cihazın test kodu → LBYS testi (LOINC). Cihazlar kendi kodlarını ve birimlerini kullanır;
/// Carpan cihaz birimini LBYS birimine çevirir (örn. hemoglobin g/L → g/dL için 0,1).
/// </summary>
public class CihazTestEslesme
{
    public string CihazKodu { get; set; } = "";
    public string CihazTestKodu { get; set; } = "";
    public string LoincKodu { get; set; } = "";
    public Test? Test { get; set; }
    public decimal Carpan { get; set; } = 1;
}

public class Numune
{
    public int Id { get; set; }
    public string Barkod { get; set; } = "";
    public int HastaId { get; set; }
    public Hasta? Hasta { get; set; }
    public NumuneTipi NumuneTipi { get; set; }
    public Oncelik Oncelik { get; set; }
    public string IsteyenBirim { get; set; } = "";
    public DateTime IstemZamani { get; set; }
    public DateTime KabulZamani { get; set; }
    public string KabulEden { get; set; } = "";
    public NumuneDurumu Durum { get; set; }
    public string? RedNedeni { get; set; }
    public DateTime? OnayZamani { get; set; }
    public List<Tetkik> Tetkikler { get; set; } = [];
    public byte[] SatirVersiyonu { get; set; } = [];
}

public class Tetkik
{
    public int Id { get; set; }
    public int NumuneId { get; set; }
    public Numune? Numune { get; set; }
    public string LoincKodu { get; set; } = "";
    public Test? Test { get; set; }
    public TetkikDurumu Durum { get; set; }
    public List<Sonuc> Sonuclar { get; set; } = [];
}

/// <summary>
/// Cihazdan gelen bir ölçüm. Tekrar çalışmada eski sonuç silinmez, Aktif=false olur (iz kalır).
/// </summary>
public class Sonuc
{
    public long Id { get; set; }
    public int TetkikId { get; set; }
    public Tetkik? Tetkik { get; set; }
    public string CihazKodu { get; set; } = "";
    public string HamDeger { get; set; } = "";
    public decimal? Deger { get; set; }
    public string CihazBayragi { get; set; } = "";
    public string? CihazNotu { get; set; }
    public DateTime OlcumZamani { get; set; }
    public DateTime AlinmaZamani { get; set; }

    // LBYS değerlendirmesi
    public string Bayrak { get; set; } = "N";       // N, L, H, LL, HH, A
    public bool Panik { get; set; }
    public decimal? OncekiDeger { get; set; }
    public decimal? DeltaYuzde { get; set; }
    public bool DeltaAsildi { get; set; }
    public bool OtomatikOnaylandi { get; set; }
    /// <summary>Otomatik onaydan geçmediyse nedenleri (kural kodlarıyla), noktalı virgülle ayrılmış.</summary>
    public string? OnayEngelleri { get; set; }
    public bool Aktif { get; set; } = true;

    public string? TeknikOnaylayan { get; set; }
    public DateTime? TeknikOnayZamani { get; set; }
    public string? UzmanOnaylayan { get; set; }
    public DateTime? UzmanOnayZamani { get; set; }

    public PanikBildirim? PanikBildirim { get; set; }
}

/// <summary>
/// Kritik (panik) değer bildirimi. Sağlıkta Kalite Standartları gereği: kime, ne zaman bildirildi,
/// karşı taraf sonucu geri okudu mu (read-back) kayıt altına alınır.
/// </summary>
public class PanikBildirim
{
    public int Id { get; set; }
    public long SonucId { get; set; }
    public Sonuc? Sonuc { get; set; }
    public string BildirilenKisi { get; set; } = "";
    public string BildirimYolu { get; set; } = "";  // Telefon, Yüz yüze
    public bool GeriOkumaYapildi { get; set; }
    public string? Not { get; set; }
    public DateTime BildirimZamani { get; set; }
    public string Bildiren { get; set; } = "";
}

/// <summary>Cihazla alışverişi yapılan her mesajın ham hali (sorun incelemesi için).</summary>
public class CihazMesaji
{
    public long Id { get; set; }
    public string CihazKodu { get; set; } = "";
    public DateTime Zaman { get; set; }
    public string Yon { get; set; } = "";          // Gelen, Giden
    public string Tur { get; set; } = "";          // Sorgu, Siparis, Sonuc, ACK
    public string? Barkod { get; set; }
    public string Ham { get; set; } = "";
    public bool Basarili { get; set; } = true;
    public string? Hata { get; set; }
}

public class Kullanici
{
    public int Id { get; set; }
    public string KullaniciAdi { get; set; } = "";
    public string AdSoyad { get; set; } = "";
    public string SifreHash { get; set; } = "";
    public string Rol { get; set; } = "";
}
