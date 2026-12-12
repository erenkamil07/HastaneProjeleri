using System.Runtime.Serialization;
using System.ServiceModel;

namespace MiniHBYS.Contracts.ENabiz;

// e-Nabız / USS "SYS paket gönderimi" akışından ESİNLENİLMİŞ, basitleştirilmiş SOAP sözleşmesi.
// Gerçek paket şemaları (VEM) Bakanlık tarafından firmalara verilir; burada paket içeriği
// sadeleştirilmiş bir XML'dir ve resmi format iddiası taşımaz.

public static class ENabizSabitleri
{
    public const string Namespace = "http://minihbys.local/enabiz/sys";
    public const string BasariKodu = "0";
}

[ServiceContract(Namespace = ENabizSabitleri.Namespace, Name = "SYSServis")]
public interface ISysServis
{
    [OperationContract]
    SysMesajCevap SYSSendMessage(SysMesajGiris giris);
}

[DataContract(Namespace = ENabizSabitleri.Namespace)]
public class SysMesajGiris
{
    /// <summary>103: Muayene, 105: Laboratuvar sonuç, 106: Hasta çıkış.</summary>
    [DataMember] public string paketKodu { get; set; } = "";
    [DataMember] public string saglikTesisKodu { get; set; } = "";
    /// <summary>Paketin XML içeriği.</summary>
    [DataMember] public string icerik { get; set; } = "";
}

[DataContract(Namespace = ENabizSabitleri.Namespace)]
public class SysMesajCevap
{
    [DataMember] public string sonucKodu { get; set; } = "";
    [DataMember] public string sonucMesaji { get; set; } = "";
    /// <summary>Başarılı gönderimde e-Nabız'ın verdiği SYS takip numarası.</summary>
    [DataMember] public string? sysTakipNo { get; set; }
}
