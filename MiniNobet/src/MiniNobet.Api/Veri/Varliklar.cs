namespace MiniNobet.Api.Veri;

public enum Unvan { Asistan, Uzman }

/// <summary>Nobet: 24 saat hastanede (08:00–08:00), ertesi gün nöbet sonrası izin. Icap: evden çağrı üzerine, ertesi gün çalışır.</summary>
public enum NobetTuru { Nobet, Icap }

public enum CizelgeDurumu { Taslak, Yayinda, Kapali }
public enum IzinTuru { Yillik, Rapor, Kongre, Mazeret }
public enum TalepDurumu { Bekliyor, Onaylandi, Reddedildi }
public enum TercihTuru { Istemiyor, Istiyor }
public enum DegisimDurumu { KarsiTarafBekliyor, SorumluBekliyor, Onaylandi, Reddedildi, IptalEdildi }

public class Birim
{
    public int Id { get; set; }
    public required string Kod { get; set; }
    public required string Ad { get; set; }
    /// <summary>Asistan nöbet ekibinde en az bir kıdemli (kıdem ≥ 2 yıl) asistan bulunmalı mı?</summary>
    public bool KidemliGerekli { get; set; }
    public List<Gereksinim> Gereksinimler { get; set; } = [];
}

/// <summary>Bir birimin günlük nöbet ihtiyacı: hangi türde, hangi unvandan kaç kişi.</summary>
public class Gereksinim
{
    public int Id { get; set; }
    public int BirimId { get; set; }
    public NobetTuru Tur { get; set; }
    public Unvan Unvan { get; set; }
    public int HaftaIciAdet { get; set; }
    public int HaftaSonuAdet { get; set; }
}

public class Personel
{
    public int Id { get; set; }
    public int BirimId { get; set; }
    public Birim? Birim { get; set; }
    public required string AdSoyad { get; set; }
    public Unvan Unvan { get; set; }
    /// <summary>Asistanlıkta geçen yıl; uzman için uzmanlık yılı.</summary>
    public int Kidem { get; set; }
    /// <summary>1 = tam yük; 0.5 = yarı yük (ör. emzirme izni sonrası kademeli dönüş).</summary>
    public decimal YukKatsayisi { get; set; } = 1;
    /// <summary>Gebelik vb. nedenle nöbetten muaf.</summary>
    public bool Muaf { get; set; }
    public int AylikEnFazla { get; set; } = 8;
    public bool Aktif { get; set; } = true;
}

public class Tatil
{
    public DateOnly Tarih { get; set; }
    public required string Ad { get; set; }
    /// <summary>Arife gibi yarım gün tatiller daha düşük puan alır.</summary>
    public bool YarimGun { get; set; }
}

public class Izin
{
    public int Id { get; set; }
    public int PersonelId { get; set; }
    public Personel? Personel { get; set; }
    public DateOnly Baslangic { get; set; }
    public DateOnly Bitis { get; set; }
    public IzinTuru Tur { get; set; }
    public TalepDurumu Durum { get; set; }
    public string? Aciklama { get; set; }
    public string? KararVeren { get; set; }
    public string? RedNedeni { get; set; }
    public DateTime TalepZamani { get; set; }
}

public class Tercih
{
    public int Id { get; set; }
    public int PersonelId { get; set; }
    public DateOnly Tarih { get; set; }
    public TercihTuru Tur { get; set; }
}

public class Cizelge
{
    public int Id { get; set; }
    public int BirimId { get; set; }
    public Birim? Birim { get; set; }
    public int Yil { get; set; }
    public int Ay { get; set; }
    public CizelgeDurumu Durum { get; set; }
    public DateTime OlusturmaZamani { get; set; }
    public string? Olusturan { get; set; }
    public DateTime? YayinZamani { get; set; }
    public string? Yayinlayan { get; set; }
    /// <summary>Çözücünün son çalıştırma özeti (maliyet kırılımı, iterasyon, süre).</summary>
    public string? CozumJson { get; set; }
    public List<Atama> Atamalar { get; set; } = [];
    public byte[] SatirSurumu { get; set; } = [];
}

public class Atama
{
    public int Id { get; set; }
    public int CizelgeId { get; set; }
    public DateOnly Tarih { get; set; }
    /// <summary>Gün içindeki görev sırası (gereksinimlerden türetilir).</summary>
    public int SlotNo { get; set; }
    public NobetTuru Tur { get; set; }
    public Unvan Unvan { get; set; }
    /// <summary>Boş = açık slot (çözücü dolduramadı).</summary>
    public int? PersonelId { get; set; }
    public Personel? Personel { get; set; }
    /// <summary>Sorumlunun elle sabitlediği atama; yeniden oluşturmada korunur.</summary>
    public bool Kilitli { get; set; }
    public decimal Puan { get; set; }
}

public class Degisim
{
    public int Id { get; set; }
    public int CizelgeId { get; set; }
    public int TalepEdenId { get; set; }
    public Personel? TalepEden { get; set; }
    public int KarsiTarafId { get; set; }
    public Personel? KarsiTaraf { get; set; }
    /// <summary>Talep edenin bıraktığı nöbet.</summary>
    public int VerilenAtamaId { get; set; }
    /// <summary>Karşılığında aldığı nöbet; boşsa devirdir (karşı taraf ek nöbet alır).</summary>
    public int? AlinanAtamaId { get; set; }
    public DegisimDurumu Durum { get; set; }
    public string? Aciklama { get; set; }
    public string? RedNedeni { get; set; }
    public string? KararVeren { get; set; }
    public DateTime TalepZamani { get; set; }
    public DateTime? YanitZamani { get; set; }
    public DateTime? KararZamani { get; set; }
}

/// <summary>Kapanan ay için kişi bazında hedef ve gerçekleşen puan. Fark sonraki ayların hedefini düzeltir (devreden bakiye).</summary>
public class Bakiye
{
    public int Id { get; set; }
    public int PersonelId { get; set; }
    public int CizelgeId { get; set; }
    public int Yil { get; set; }
    public int Ay { get; set; }
    public decimal HedefPuan { get; set; }
    public decimal GerceklesenPuan { get; set; }
    public int NobetSayisi { get; set; }
    public int HaftaSonuSayisi { get; set; }
}

public class Kullanici
{
    public int Id { get; set; }
    public required string KullaniciAdi { get; set; }
    public required string AdSoyad { get; set; }
    public required string SifreHash { get; set; }
    public required string Rol { get; set; }
    public int? BirimId { get; set; }
    /// <summary>Personel rolündeki kullanıcının personel kaydı.</summary>
    public int? PersonelId { get; set; }
}
