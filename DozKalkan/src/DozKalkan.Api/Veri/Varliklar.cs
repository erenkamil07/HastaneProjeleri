namespace DozKalkan.Api.Veri;

public class Kullanici
{
    public int Id { get; set; }
    public string KullaniciAdi { get; set; } = "";
    public string AdSoyad { get; set; } = "";
    public string Rol { get; set; } = "";
    public string SifreHash { get; set; } = "";
    /// <summary>Onay QR'ının HMAC anahtarı (32 bayt). Girişte yalnızca sahibine verilir.</summary>
    public byte[] OnayAnahtari { get; set; } = [];
}

public class Hasta
{
    public int Id { get; set; }
    public string ProtokolNo { get; set; } = "";
    public string AdSoyad { get; set; } = "";
    public DateOnly DogumTarihi { get; set; }
    public string Cinsiyet { get; set; } = "";
    public string Yatak { get; set; } = "";
    public decimal KiloKg { get; set; }
    /// <summary>Etken madde adları, virgülle ayrılmış.</summary>
    public string Alerjiler { get; set; } = "";
    public string Tani { get; set; } = "";

    public string BileklikKodu => $"DKH:{ProtokolNo}";
    public string[] AlerjiListesi => Alerjiler.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
}

public class Ilac
{
    public int Id { get; set; }
    public string Gtin { get; set; } = "";
    public string Ad { get; set; } = "";
    public string EtkenMadde { get; set; } = "";
    /// <summary>Tablet, Kapsul, Ampul, Flakon, Kalem, Serum.</summary>
    public string Form { get; set; } = "";
    public decimal Kuvvet { get; set; }
    public string KuvvetBirim { get; set; } = "";
    /// <summary>Virgülle ayrılmış: PO, IV, IM, SC.</summary>
    public string UygunYollar { get; set; } = "";
    public bool YuksekRiskli { get; set; }
    public string? YuksekRiskNedeni { get; set; }

    public string[] YolListesi => UygunYollar.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
}

public class GeriCagirma
{
    public int Id { get; set; }
    public string Gtin { get; set; } = "";
    public string LotNo { get; set; } = "";
    public string Neden { get; set; } = "";
    public DateTimeOffset Tarih { get; set; }
}

public enum OrderDurumu { Aktif, Iptal }

public class Order
{
    public int Id { get; set; }
    public int HastaId { get; set; }
    public Hasta Hasta { get; set; } = null!;
    public int IlacId { get; set; }
    public Ilac Ilac { get; set; } = null!;
    public decimal Doz { get; set; }
    public string DozBirim { get; set; } = "";
    public string Yol { get; set; } = "";
    public int SiklikSaat { get; set; }
    public string HekimAdi { get; set; } = "";
    public string? Not { get; set; }
    public OrderDurumu Durum { get; set; }
    /// <summary>Hekim her değişiklikte bir artırır. Uygulama kaydı hangi sürüme göre yapıldığını taşır.</summary>
    public int Surum { get; set; } = 1;
    public DateTimeOffset GuncellemeZamani { get; set; }
    public byte[] SatirSurumu { get; set; } = [];
}

/// <summary>Order'ın her sürümünün değişmez kopyası: incelemede "v1 10 IU → v2 6 IU" gösterilir.</summary>
public class OrderSurumu
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public int Surum { get; set; }
    public decimal Doz { get; set; }
    public string DozBirim { get; set; } = "";
    public string Yol { get; set; } = "";
    public OrderDurumu Durum { get; set; }
    public string HekimAdi { get; set; } = "";
    public string? Neden { get; set; }
    public DateTimeOffset Zaman { get; set; }
}

public enum DozDurumu { Bekliyor, Uygulandi, Iptal }

public class PlanliDoz
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public Order Order { get; set; } = null!;
    public DateTimeOffset PlanlananZaman { get; set; }
    public DozDurumu Durum { get; set; }
}

public enum UygulamaSonucu { Kabul, Karantina, Reddedildi }

public enum Kanal { Anlik, Kuyruk }

/// <summary>
/// Başucunda okutulan bir uygulama olayı. Birincil anahtar istemcinin ürettiği UUIDv7'dir: aynı olay iki kez
/// gönderilirse ikinci gönderim yeni kayıt açmaz, ilk sonucu döner (idempotency).
/// </summary>
public class Uygulama
{
    public Guid Id { get; set; }
    public int PlanliDozId { get; set; }
    public PlanliDoz PlanliDoz { get; set; } = null!;
    public int OrderId { get; set; }
    public int OrderSurum { get; set; }
    public int HastaId { get; set; }
    public string Gtin { get; set; } = "";
    public string? SeriNo { get; set; }
    public string? LotNo { get; set; }
    public DateOnly? Skt { get; set; }
    public decimal? Adet { get; set; }
    public int HemsireId { get; set; }
    public Kullanici Hemsire { get; set; } = null!;
    public int? IkinciHemsireId { get; set; }
    public Kullanici? IkinciHemsire { get; set; }
    public string CihazId { get; set; } = "";
    public long CihazSira { get; set; }
    /// <summary>Cihazın beyan ettiği okuma anı. Karar için tek başına kullanılmaz.</summary>
    public DateTimeOffset CihazZamani { get; set; }
    public DateTimeOffset SunucuZamani { get; set; }
    public Kanal Kanal { get; set; }
    public UygulamaSonucu Sonuc { get; set; }
    public string? Neden { get; set; }
    public string? NedenAciklama { get; set; }
    public string? Gerekce { get; set; }
    public string OncekiOzet { get; set; } = "";
    public string Ozet { get; set; } = "";
}

public enum IncelemeDurumu { Acik, Kapandi }

public class Inceleme
{
    public int Id { get; set; }
    public Guid UygulamaId { get; set; }
    public Uygulama Uygulama { get; set; } = null!;
    /// <summary>MUKERRER, ESKI_ORDER, ONAY_GECERSIZ, SUNUCU_ENGEL.</summary>
    public string Tur { get; set; } = "";
    public string Aciklama { get; set; } = "";
    public IncelemeDurumu Durum { get; set; }
    public DateTimeOffset AcilisZamani { get; set; }
    public string? Karar { get; set; }
    public string? KapatanAdi { get; set; }
    public DateTimeOffset? KapanisZamani { get; set; }
}
