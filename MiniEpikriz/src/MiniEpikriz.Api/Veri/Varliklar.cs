namespace MiniEpikriz.Api.Veri;

public enum Cinsiyet { Kadin, Erkek }
public enum YatisDurumu { Yatan, Taburcu }
public enum TaniTuru { On, Kesin, Ek }
public enum NotTuru { Muayene, Vizit, Konsultasyon, Hemsire }
public enum EpikrizDurumu { Taslak, Onaylandi }
public enum Uretici { Kural, Claude, Hekim }

public class Servis
{
    public int Id { get; set; }
    public required string Kod { get; set; }
    public required string Ad { get; set; }
}

/// <summary>Sentetik hasta. Gerçek kimlik verisi yoktur; Claude'a ad/protokol gönderilmez.</summary>
public class Hasta
{
    public int Id { get; set; }
    public required string ProtokolNo { get; set; }
    public required string AdSoyad { get; set; }
    public DateOnly DogumTarihi { get; set; }
    public Cinsiyet Cinsiyet { get; set; }
}

public class Yatis
{
    public int Id { get; set; }
    public int HastaId { get; set; }
    public Hasta Hasta { get; set; } = null!;
    public int ServisId { get; set; }
    public Servis Servis { get; set; } = null!;
    public required string SorumluHekim { get; set; }
    public DateTime YatisZamani { get; set; }
    public DateTime? TaburcuZamani { get; set; }
    public required string Sikayet { get; set; }
    public YatisDurumu Durum { get; set; }

    public List<Tani> Tanilar { get; set; } = [];
    public List<Vital> Vitaller { get; set; } = [];
    public List<LabSonuc> Labler { get; set; } = [];
    public List<Order> Orderlar { get; set; } = [];
    public List<KlinikNot> Notlar { get; set; } = [];
    public List<Islem> Islemler { get; set; } = [];
}

/// <summary>ICD-10 kataloğu; Anahtarlar notlardan tanı önerisi için virgülle ayrılmış eş anlamlılar.</summary>
public class IcdKod
{
    public required string Kod { get; set; }
    public required string Ad { get; set; }
    public string Anahtarlar { get; set; } = "";
}

public class Tani
{
    public int Id { get; set; }
    public int YatisId { get; set; }
    public required string IcdKod { get; set; }
    public IcdKod Icd { get; set; } = null!;
    public TaniTuru Tur { get; set; }
    public DateTime Zaman { get; set; }
}

public class Vital
{
    public int Id { get; set; }
    public int YatisId { get; set; }
    public DateTime Zaman { get; set; }
    public decimal Ates { get; set; }
    public int Nabiz { get; set; }
    public int Sistolik { get; set; }
    public int Diastolik { get; set; }
    public int SpO2 { get; set; }
}

public class LabTest
{
    public required string Kod { get; set; }
    public required string Ad { get; set; }
    public required string Birim { get; set; }
    public decimal? RefAlt { get; set; }
    public decimal? RefUst { get; set; }
}

public class LabSonuc
{
    public int Id { get; set; }
    public int YatisId { get; set; }
    public required string TestKod { get; set; }
    public LabTest Test { get; set; } = null!;
    public DateTime Zaman { get; set; }
    public decimal Deger { get; set; }
}

public class Order
{
    public int Id { get; set; }
    public int YatisId { get; set; }
    public required string Ilac { get; set; }
    public required string Doz { get; set; }
    public required string Yol { get; set; }
    public required string Siklik { get; set; }
    public DateTime Baslangic { get; set; }
    public DateTime? Bitis { get; set; }
    /// <summary>Hekim bu ilacın taburcu sonrası devam edeceğini işaretledi.</summary>
    public bool TaburcudaDevam { get; set; }
}

public class KlinikNot
{
    public int Id { get; set; }
    public int YatisId { get; set; }
    public NotTuru Tur { get; set; }
    public DateTime Zaman { get; set; }
    public required string Yazar { get; set; }
    public required string Metin { get; set; }
}

public class Islem
{
    public int Id { get; set; }
    public int YatisId { get; set; }
    public required string Ad { get; set; }
    public DateTime Zaman { get; set; }
    public required string Sonuc { get; set; }
}

public class Epikriz
{
    public int Id { get; set; }
    public int YatisId { get; set; }
    public Yatis Yatis { get; set; } = null!;
    public EpikrizDurumu Durum { get; set; }
    public int AktifSurum { get; set; }
    public string? Onaylayan { get; set; }
    public DateTime? OnayZamani { get; set; }
    public byte[] RowVersion { get; set; } = [];
    public List<EpikrizSurum> Surumler { get; set; } = [];
}

/// <summary>Her üretim/düzenleme yeni sürüm; eski sürümler değişmez (denetim izi).</summary>
public class EpikrizSurum
{
    public int Id { get; set; }
    public int EpikrizId { get; set; }
    public int SurumNo { get; set; }
    public Uretici Uretici { get; set; }
    public required string Olusturan { get; set; }
    public DateTime Zaman { get; set; }
    public required string IcerikJson { get; set; }
    /// <summary>İçeriğin SHA-256 özeti; onaylı metnin sonradan değişmediğini kanıtlar.</summary>
    public required string Ozet { get; set; }
    public int HataSayisi { get; set; }
    public int UyariSayisi { get; set; }
    /// <summary>Kural üreticisine göre değiştirilen cümle oranı (0-1); hekim düzenleme yükü göstergesi.</summary>
    public decimal DegisimOrani { get; set; }
    public string? Not { get; set; }
    public List<SurumBulgu> Bulgular { get; set; } = [];
}

/// <summary>Sürüm kaydedilirken çalışan doğrulamanın sonucu (raporlama için satır satır).</summary>
public class SurumBulgu
{
    public int Id { get; set; }
    public int SurumId { get; set; }
    public required string Kod { get; set; }
    public required string Seviye { get; set; }
    public string? Bolum { get; set; }
}

public class Kullanici
{
    public int Id { get; set; }
    public required string KullaniciAdi { get; set; }
    public required string AdSoyad { get; set; }
    public required string SifreHash { get; set; }
    public required string Rol { get; set; }
    public int? ServisId { get; set; }
}
