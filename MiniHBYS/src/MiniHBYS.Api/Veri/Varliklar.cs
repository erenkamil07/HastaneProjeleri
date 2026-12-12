using MiniHBYS.Core.Faturalama;

namespace MiniHBYS.Api.Veri;

// ---------- Referans (kodlama) tabloları ----------

public class Brans
{
    public string Kod { get; set; } = "";
    public string Ad { get; set; } = "";
}

public class Hekim
{
    public int Id { get; set; }
    public string Ad { get; set; } = "";
    public string Soyad { get; set; } = "";
    public string BransKodu { get; set; } = "";
    public Brans? Brans { get; set; }
    public string TescilNo { get; set; } = "";
}

public class Icd10
{
    public string Kod { get; set; } = "";
    public string Ad { get; set; } = "";
}

public class LoincTest
{
    public string Kod { get; set; } = "";
    public string Ad { get; set; } = "";
    public string Birim { get; set; } = "";
    public decimal? RefAlt { get; set; }
    public decimal? RefUst { get; set; }
    public decimal? PanikAlt { get; set; }
    public decimal? PanikUst { get; set; }
}

/// <summary>SUT (Sağlık Uygulama Tebliği) işlem kodu. Bu projedeki kodlar ve fiyatlar TEMSİLİDİR.</summary>
public class SutIslem
{
    public string Kod { get; set; } = "";
    public string Ad { get; set; } = "";
    public IslemKategorisi Kategori { get; set; }
    public decimal Fiyat { get; set; }
    public bool EndikasyonZorunlu { get; set; }
    public List<string> UyumluTaniOnekleri { get; set; } = [];
    public int GunlukMaxAdet { get; set; } = 1;
    public Cinsiyet? CinsiyetKisiti { get; set; }
    public int MinBasamak { get; set; } = 1;
    /// <summary>Laboratuvar işlemi ise sonucunda girilecek LOINC testleri.</summary>
    public List<string> LoincKodlari { get; set; } = [];

    public SutIslemTanimi Tanim() => new(Kod, Ad, Kategori, Fiyat, EndikasyonZorunlu,
        UyumluTaniOnekleri, GunlukMaxAdet, CinsiyetKisiti, MinBasamak);
}

// ---------- Klinik tablolar ----------

public class Hasta
{
    public int Id { get; set; }
    public string Tckn { get; set; } = "";
    public string Ad { get; set; } = "";
    public string Soyad { get; set; } = "";
    public DateOnly DogumTarihi { get; set; }
    public Cinsiyet Cinsiyet { get; set; }
    public string? Telefon { get; set; }
    public SosyalGuvence Guvence { get; set; }
    public DateTime KayitZamani { get; set; }
    public List<Basvuru> Basvurular { get; set; } = [];
}

public enum ProvizyonDurumu { Gerekmiyor = 0, Bekliyor = 1, Alindi = 2, Basarisiz = 3 }

public enum BasvuruDurumu { Acik = 1, MuayeneTamamlandi = 2, Faturalandi = 3, Iptal = 9 }

public class Basvuru
{
    public int Id { get; set; }
    public string ProtokolNo { get; set; } = "";
    public int HastaId { get; set; }
    public Hasta? Hasta { get; set; }
    public string BransKodu { get; set; } = "";
    public Brans? Brans { get; set; }
    public int HekimId { get; set; }
    public Hekim? Hekim { get; set; }
    public DateTime BasvuruZamani { get; set; }
    public BasvuruDurumu Durum { get; set; } = BasvuruDurumu.Acik;

    public ProvizyonDurumu ProvizyonDurumu { get; set; }
    public string? ProvizyonTakipNo { get; set; }
    public string? ProvizyonMesaji { get; set; }

    public DateTime? FaturaZamani { get; set; }

    public Muayene? Muayene { get; set; }
    public List<Tani> Tanilar { get; set; } = [];
    public List<HizmetIstemi> Istemler { get; set; } = [];

    /// <summary>İki kullanıcının aynı kaydı aynı anda değiştirmesine karşı (optimistic concurrency).</summary>
    public byte[] SatirVersiyonu { get; set; } = [];
}

public class Muayene
{
    public int Id { get; set; }
    public int BasvuruId { get; set; }
    public string? Sikayet { get; set; }
    public string? Hikaye { get; set; }
    public string? Bulgu { get; set; }
    public string? Plan { get; set; }
    public DateTime GuncellemeZamani { get; set; }
}

public enum TaniTipi { On = 1, Kesin = 2 }

public class Tani
{
    public int Id { get; set; }
    public int BasvuruId { get; set; }
    public string Icd10Kodu { get; set; } = "";
    public Icd10? Icd10 { get; set; }
    public TaniTipi Tip { get; set; }
    public DateTime EklenmeZamani { get; set; }
}

public class HizmetIstemi
{
    public int Id { get; set; }
    public int BasvuruId { get; set; }
    public string SutKodu { get; set; } = "";
    public SutIslem? SutIslem { get; set; }
    public int Adet { get; set; } = 1;
    public string? Endikasyon { get; set; }
    public DateTime IstemZamani { get; set; }
    public bool Iptal { get; set; }
    /// <summary>Görüntüleme işlemleri için radyoloji rapor metni.</summary>
    public string? SonucRaporu { get; set; }
    public List<LabSonuc> Sonuclar { get; set; } = [];

    public bool SonucVar => Sonuclar.Count > 0 || !string.IsNullOrWhiteSpace(SonucRaporu);
}

public class LabSonuc
{
    public int Id { get; set; }
    public int HizmetIstemiId { get; set; }
    public string LoincKodu { get; set; } = "";
    public LoincTest? LoincTest { get; set; }
    public decimal Deger { get; set; }
    public DateTime SonucZamani { get; set; }
    public bool ReferansDisi { get; set; }
    public bool Panik { get; set; }
}

// ---------- Entegrasyon ve denetim ----------

public enum PaketDurumu
{
    /// <summary>Henüz gönderilmedi.</summary>
    Bekliyor = 1,
    /// <summary>e-Nabız kabul etti, SYS takip numarası alındı.</summary>
    Gonderildi = 2,
    /// <summary>Geçici hata; zamanı gelince otomatik yeniden denenecek.</summary>
    TekrarDenenecek = 3,
    /// <summary>Kalıcı hata veya deneme hakkı bitti; elle müdahale gerekiyor.</summary>
    Basarisiz = 4,
}

/// <summary>
/// e-Nabız'a gidecek SYS paketi. "Outbox" deseni: iş kaydıyla aynı işlemde (transaction) yazılır,
/// arka plan servisi ayrıca gönderir. Böylece e-Nabız çökse bile hasta işlemi durmaz.
/// </summary>
public class ENabizPaket
{
    public long Id { get; set; }
    public int BasvuruId { get; set; }
    public string PaketKodu { get; set; } = "";
    public string Icerik { get; set; } = "";
    public PaketDurumu Durum { get; set; } = PaketDurumu.Bekliyor;
    public int DenemeSayisi { get; set; }
    public DateTime OlusturmaZamani { get; set; }
    public DateTime SonrakiDenemeZamani { get; set; }
    public DateTime? GonderimZamani { get; set; }
    public string? SonHata { get; set; }
    public string? SysTakipNo { get; set; }
}

/// <summary>
/// Değiştirilemez denetim kaydı (SAMİLOG'dan esinlenildi). Her kayıt bir öncekinin hash'ini içerir;
/// araya kayıt eklemek/silmek/değiştirmek zinciri bozar. Veritabanında UPDATE/DELETE trigger ile engellenir.
/// </summary>
public class DenetimKaydi
{
    public long Id { get; set; }
    public DateTime Zaman { get; set; }
    public string Kullanici { get; set; } = "";
    public string Islem { get; set; } = "";
    public string Varlik { get; set; } = "";
    public string VarlikId { get; set; } = "";
    public string? Detay { get; set; }
    public string OncekiHash { get; set; } = "";
    public string Hash { get; set; } = "";
}

// ---------- Güvenlik ----------

/// <summary>Sistem kullanıcısı. Şifre düz metin değil, PBKDF2 tabanlı hash olarak saklanır.</summary>
public class Kullanici
{
    public int Id { get; set; }
    public string KullaniciAdi { get; set; } = "";
    public string AdSoyad { get; set; } = "";
    public string SifreHash { get; set; } = "";
    public string Rol { get; set; } = "";
    /// <summary>Rolü hekim olan kullanıcının bağlı olduğu hekim kaydı (yalnızca kendi hastalarını düzenleyebilir).</summary>
    public int? HekimId { get; set; }
    public Hekim? Hekim { get; set; }
    public bool Aktif { get; set; } = true;
    public int HataliGirisSayisi { get; set; }
    public DateTime? KilitBitis { get; set; }
    public DateTime? SonGiris { get; set; }
}
