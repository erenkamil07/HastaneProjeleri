using System.ServiceModel;
using MiniHBYS.Contracts.ENabiz;
using MiniHBYS.Contracts.Medula;

namespace MiniHBYS.Contracts;

// İstemci (HBYS) tarafının asenkron sözleşmeleri. WCF, "xxxAsync" adlı Task dönen metodu
// sunucudaki "xxx" operasyonuyla eşleştirir; Name/Namespace aynı olduğu için SOAPAction'lar da aynıdır.

[ServiceContract(Namespace = MedulaSabitleri.Namespace, Name = "HastaKabulIslemleri")]
public interface IHastaKabulIslemleriIstemci
{
    [OperationContract]
    Task<ProvizyonCevapDVO> hastaKabulAsync(ProvizyonGirisDVO provizyonGiris);

    [OperationContract]
    Task<TakipSilCevapDVO> takipSilAsync(TakipSilGirisDVO takipSilGiris);
}

[ServiceContract(Namespace = ENabizSabitleri.Namespace, Name = "SYSServis")]
public interface ISysServisIstemci
{
    [OperationContract]
    Task<SysMesajCevap> SYSSendMessageAsync(SysMesajGiris giris);
}
