namespace MiniRandevu.Api.Veri;

/// <summary>Randevunun nasıl alındığı. "Kontrol": hekimin verdiği takip randevusu; "Ek": kapasite üstü (overbooking).</summary>
public enum RandevuKanali { Mhrs, Telefon, Gise, Kontrol, Ek }
public enum RandevuDurumu { Planli, Geldi, Gelmedi, IptalHasta, IptalKurum }
public enum HatirlatmaTuru { Sms, Arama }
public enum HatirlatmaSonucu { Gonderildi, Onayladi, IptalEtti, Ulasilamadi }

public class Poliklinik
{
    public int Id { get; set; }
    public string Kod { get; set; } = "";
    public string Ad { get; set; } = "";
    public List<Doktor> Doktorlar { get; set; } = [];
}

public class Doktor
{
    public int Id { get; set; }
    public string AdSoyad { get; set; } = "";
    public int PoliklinikId { get; set; }
    public Poliklinik? Poliklinik { get; set; }
    /// <summary>08:00–12:00 ve 13:00–17:00 arası, SlotDakika aralıklarla.</summary>
    public int SlotDakika { get; set; } = 20;
}

public class Hasta
{
    public int Id { get; set; }
    public string ProtokolNo { get; set; } = "";
    public string AdSoyad { get; set; } = "";
    public DateOnly DogumTarihi { get; set; }
    public char Cinsiyet { get; set; }
    public string Ilce { get; set; } = "";
    public double MesafeKm { get; set; }
    public string Telefon { get; set; } = "";
    /// <summary>YALNIZ SİMÜLASYON: hastanın gözlenmeyen kişisel gelmeme eğilimi (logit). Model bunu görmez; geçmişten tahmin eder.</summary>
    public double SimEgilim { get; set; }
}

public class Randevu
{
    public int Id { get; set; }
    public int HastaId { get; set; }
    public Hasta? Hasta { get; set; }
    public int DoktorId { get; set; }
    public Doktor? Doktor { get; set; }
    public DateTime Zaman { get; set; }
    public DateTime OlusturmaZamani { get; set; }
    public RandevuKanali Kanal { get; set; }
    public bool IlkMuayene { get; set; }
    public RandevuDurumu Durum { get; set; }
    public DateTime? DurumZamani { get; set; }
    public string? DurumKullanici { get; set; }
    public string? IptalNedeni { get; set; }
    /// <summary>Sonuç belli olmadan önce verilmiş tahmin (izleme için değişmez kayıt).</summary>
    public double? RiskSkoru { get; set; }
    public int? ModelSurumuId { get; set; }
    public ModelSurumu? ModelSurumu { get; set; }
    public DateTime? SkorZamani { get; set; }
    public List<Hatirlatma> Hatirlatmalar { get; set; } = [];
    public byte[] SatirSurumu { get; set; } = [];
}

public class Hatirlatma
{
    public int Id { get; set; }
    public int RandevuId { get; set; }
    public Randevu? Randevu { get; set; }
    public HatirlatmaTuru Tur { get; set; }
    public HatirlatmaSonucu Sonuc { get; set; }
    public DateTime Zaman { get; set; }
    public string Kullanici { get; set; } = "";
    public string? Not { get; set; }
}

/// <summary>Eğitilmiş model sürümü. Parametreler ve değerlendirme JSON olarak saklanır; tahminler hangi sürümle yapıldığını tutar.</summary>
public class ModelSurumu
{
    public int Id { get; set; }
    public string Ad { get; set; } = "";
    public DateTime EgitimZamani { get; set; }
    public string Egiten { get; set; } = "";
    public DateOnly VeriBaslangic { get; set; }
    public DateOnly TestBaslangic { get; set; }
    public DateOnly VeriBitis { get; set; }
    public int EgitimOrnek { get; set; }
    public int TestOrnek { get; set; }
    public double TabanOran { get; set; }
    public double Auc { get; set; }
    public double Brier { get; set; }
    public double TabanBrier { get; set; }
    public double LogLoss { get; set; }
    public bool Aktif { get; set; }
    public string ParametreJson { get; set; } = "";
    public string DegerlendirmeJson { get; set; } = "";
}

public class Kullanici
{
    public int Id { get; set; }
    public string KullaniciAdi { get; set; } = "";
    public string AdSoyad { get; set; } = "";
    public string Rol { get; set; } = "";
    public string SifreHash { get; set; } = "";
    /// <summary>Sekreter yalnız bu polikliniğin randevularını görür.</summary>
    public int? PoliklinikId { get; set; }
}
