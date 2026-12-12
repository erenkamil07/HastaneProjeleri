namespace MiniStok.Api.Veri;

public enum MalzemeTuru { Ilac, TibbiMalzeme }
public enum DepoTuru { Ana, Servis }
public enum HareketTuru { Giris, Transfer, Sarf, Imha, Iade }
public enum TalepDurumu { Bekliyor, Karsilandi, KismiKarsilandi, Reddedildi }
public enum BirimDurumu { Stokta, Kullanildi, Imha }

/// <summary>İlaç veya tıbbi malzeme kartı. GTIN, karekoddaki (01) alanıyla eşleşir.</summary>
public class Malzeme
{
    public int Id { get; set; }
    public string Ad { get; set; } = "";
    public string Gtin { get; set; } = "";          // 14 hane, kontrol basamaklı
    public MalzemeTuru Tur { get; set; }
    public string Birim { get; set; } = "Kutu";
    public decimal BirimFiyat { get; set; }          // TL, değer raporları için
    public bool ItsTakipli { get; set; }             // Karekod ile birim (seri no) takibi
    public bool SogukZincir { get; set; }
    public int KritikStok { get; set; }              // Ana depoda bunun altına düşerse uyarı
}

public class Depo
{
    public int Id { get; set; }
    public string Kod { get; set; } = "";
    public string Ad { get; set; } = "";
    public DepoTuru Tur { get; set; }
}

/// <summary>Üretim partisi (lot). Aynı malzemenin her partisinin kendi son kullanma tarihi vardır.</summary>
public class Parti
{
    public int Id { get; set; }
    public int MalzemeId { get; set; }
    public Malzeme? Malzeme { get; set; }
    public string LotNo { get; set; } = "";
    public DateOnly Skt { get; set; }
}

/// <summary>Depo × parti bazında anlık miktar. Hareket defterinin özeti; azaltma koşullu UPDATE ile yapılır.</summary>
public class Stok
{
    public int DepoId { get; set; }
    public Depo? Depo { get; set; }
    public int PartiId { get; set; }
    public Parti? Parti { get; set; }
    public int Miktar { get; set; }
}

/// <summary>Değişmez hareket defteri: her giriş, transfer, sarf ve imha bir satır.</summary>
public class Hareket
{
    public long Id { get; set; }
    public DateTime Zaman { get; set; }
    public HareketTuru Tur { get; set; }
    public int PartiId { get; set; }
    public Parti? Parti { get; set; }
    public int? KaynakDepoId { get; set; }
    public Depo? KaynakDepo { get; set; }
    public int? HedefDepoId { get; set; }
    public Depo? HedefDepo { get; set; }
    public int Miktar { get; set; }
    public string Kullanici { get; set; } = "";
    public string? BelgeNo { get; set; }
    public string? HastaProtokol { get; set; }
    public string? Aciklama { get; set; }
    /// <summary>Daha erken SKT'li parti dururken bu partiden çıkış yapıldı (gerekçeyle).</summary>
    public bool FefoIhlali { get; set; }
    public long? TalepId { get; set; }
    public Talep? Talep { get; set; }
}

/// <summary>İTS takipli ilacın tek kutusu: GTIN + seri no tekildir. Mükerrer okutma engellenir.</summary>
public class KarekodBirim
{
    public long Id { get; set; }
    public string Gtin { get; set; } = "";
    public string SeriNo { get; set; } = "";
    public int PartiId { get; set; }
    public Parti? Parti { get; set; }
    public BirimDurumu Durum { get; set; }
    public DateTime KabulZamani { get; set; }
    public DateTime? KullanimZamani { get; set; }
}

/// <summary>Servisin ana depodan malzeme istemi.</summary>
public class Talep
{
    public long Id { get; set; }
    public int ServisDepoId { get; set; }
    public Depo? ServisDepo { get; set; }
    public int MalzemeId { get; set; }
    public Malzeme? Malzeme { get; set; }
    public int Miktar { get; set; }
    public int KarsilananMiktar { get; set; }
    public TalepDurumu Durum { get; set; }
    public DateTime Zaman { get; set; }
    public string Isteyen { get; set; } = "";
    public DateTime? KarsilamaZamani { get; set; }
    public string? Karsilayan { get; set; }
    public string? Not { get; set; }
    public byte[] SatirSurumu { get; set; } = [];
}

public class Kullanici
{
    public int Id { get; set; }
    public string KullaniciAdi { get; set; } = "";
    public string AdSoyad { get; set; } = "";
    public string Rol { get; set; } = "";
    /// <summary>Hemşire kullanıcılarının bağlı olduğu servis deposu.</summary>
    public int? DepoId { get; set; }
    public string SifreHash { get; set; } = "";
}
