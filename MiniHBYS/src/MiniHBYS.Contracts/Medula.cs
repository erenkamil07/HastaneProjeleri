using System.Runtime.Serialization;
using System.ServiceModel;

namespace MiniHBYS.Contracts.Medula;

// SGK MEDULA "Hasta Kabul İşlemleri" servisinden ESİNLENİLMİŞ, basitleştirilmiş SOAP sözleşmesi.
// Alan adları gerçek servisteki adlandırmaya benzetildi; ancak bu resmi bir WSDL değildir.
// Gerçek servise erişim kurum kullanıcı bilgisi gerektirir — bu projede yalnızca mock servis kullanılır.

public static class MedulaSabitleri
{
    public const string Namespace = "http://minihbys.local/medula/hastaKabul";
    public const string BasariKodu = "0000";
    public const string TestTckn = "99999999990";
}

[ServiceContract(Namespace = MedulaSabitleri.Namespace, Name = "HastaKabulIslemleri")]
public interface IHastaKabulIslemleri
{
    [OperationContract]
    ProvizyonCevapDVO hastaKabul(ProvizyonGirisDVO provizyonGiris);

    [OperationContract]
    TakipSilCevapDVO takipSil(TakipSilGirisDVO takipSilGiris);
}

[DataContract(Namespace = MedulaSabitleri.Namespace)]
public class ProvizyonGirisDVO
{
    [DataMember] public string hastaTCKimlikNo { get; set; } = "";
    [DataMember] public string saglikTesisKodu { get; set; } = "";
    [DataMember] public string bransKodu { get; set; } = "";
    /// <summary>N: Normal, A: Acil, I: İş kazası (basitleştirilmiş).</summary>
    [DataMember] public string provizyonTipi { get; set; } = "N";
    /// <summary>A: Ayaktan, Y: Yatan.</summary>
    [DataMember] public string tedaviTuru { get; set; } = "A";
    [DataMember] public string provizyonTarihi { get; set; } = "";
    [DataMember] public string doktorTescilNo { get; set; } = "";
}

[DataContract(Namespace = MedulaSabitleri.Namespace)]
public class ProvizyonCevapDVO
{
    [DataMember] public string sonucKodu { get; set; } = "";
    [DataMember] public string sonucMesaji { get; set; } = "";
    [DataMember] public string? takipNo { get; set; }
    [DataMember] public string? hastaBasvuruNo { get; set; }
    [DataMember] public HastaBilgileriDVO? hastaBilgileri { get; set; }
}

[DataContract(Namespace = MedulaSabitleri.Namespace)]
public class HastaBilgileriDVO
{
    [DataMember] public string tcKimlikNo { get; set; } = "";
    /// <summary>1: Çalışan, 2: Emekli, 3: Bağ-Kur (basitleştirilmiş).</summary>
    [DataMember] public string sigortaliTuru { get; set; } = "1";
    [DataMember] public string katilimPayindanMuaf { get; set; } = "H";
}

[DataContract(Namespace = MedulaSabitleri.Namespace)]
public class TakipSilGirisDVO
{
    [DataMember] public string takipNo { get; set; } = "";
    [DataMember] public string saglikTesisKodu { get; set; } = "";
}

[DataContract(Namespace = MedulaSabitleri.Namespace)]
public class TakipSilCevapDVO
{
    [DataMember] public string sonucKodu { get; set; } = "";
    [DataMember] public string sonucMesaji { get; set; } = "";
}
