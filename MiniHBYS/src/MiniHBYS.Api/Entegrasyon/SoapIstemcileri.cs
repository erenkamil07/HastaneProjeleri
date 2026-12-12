using System.ServiceModel;
using Microsoft.Extensions.Options;
using MiniHBYS.Contracts;
using MiniHBYS.Contracts.ENabiz;
using MiniHBYS.Contracts.Medula;

namespace MiniHBYS.Api.Entegrasyon;

public class TesisAyarlari
{
    public string Kodu { get; set; } = "";
    public string Ad { get; set; } = "";
    /// <summary>Sağlık tesisinin basamağı (1, 2 veya 3). SUT'ta bazı işlemler basamağa bağlıdır.</summary>
    public int Basamak { get; set; } = 2;
}

public class SoapServisAyarlari
{
    public string Adres { get; set; } = "";
    public string? Kullanici { get; set; }
    public string? Sifre { get; set; }
    public int ZamanAsimiSn { get; set; } = 5;
}

public class MedulaAyarlari : SoapServisAyarlari;

public class ENabizAyarlari : SoapServisAyarlari
{
    /// <summary>Kuyruk boşken kaç saniyede bir yoklanacağı.</summary>
    public int YoklamaAraligiSn { get; set; } = 3;
    /// <summary>Geçici hatalarda en fazla deneme sayısı; aşılınca paket "Başarısız" olur.</summary>
    public int MaxDeneme { get; set; } = 6;
}

/// <summary>Dış servis çağrısının sonucu. <see cref="GeciciHata"/>: tekrar denemek anlamlı mı?</summary>
public record ServisSonucu(bool Basarili, string Kod, string Mesaj, string? TakipNo, bool GeciciHata);

public interface IMedulaIstemcisi
{
    Task<ServisSonucu> ProvizyonAlAsync(ProvizyonGirisDVO giris, CancellationToken ct = default);
}

public interface IENabizIstemcisi
{
    Task<ServisSonucu> PaketGonderAsync(string paketKodu, string icerik, CancellationToken ct = default);
}

/// <summary>Ortak WCF kanal yönetimi: kanal açılır, çağrı yapılır, hata durumunda Abort edilir.</summary>
public abstract class SoapIstemciTabani<TKanal> : IDisposable where TKanal : class
{
    private readonly ChannelFactory<TKanal> _fabrika;
    private readonly string _servisAdi;

    protected SoapIstemciTabani(SoapServisAyarlari ayar, string servisAdi)
    {
        _servisAdi = servisAdi;
        var kimlikli = !string.IsNullOrEmpty(ayar.Kullanici);
        var binding = new BasicHttpBinding(kimlikli ? BasicHttpSecurityMode.TransportCredentialOnly : BasicHttpSecurityMode.None)
        {
            SendTimeout = TimeSpan.FromSeconds(ayar.ZamanAsimiSn),
            OpenTimeout = TimeSpan.FromSeconds(ayar.ZamanAsimiSn),
            ReceiveTimeout = TimeSpan.FromSeconds(ayar.ZamanAsimiSn),
            MaxReceivedMessageSize = 4 * 1024 * 1024,
        };
        if (kimlikli) binding.Security.Transport.ClientCredentialType = HttpClientCredentialType.Basic;

        _fabrika = new ChannelFactory<TKanal>(binding, new EndpointAddress(ayar.Adres));
        if (kimlikli)
        {
            _fabrika.Credentials.UserName.UserName = ayar.Kullanici;
            _fabrika.Credentials.UserName.Password = ayar.Sifre;
        }
    }

    protected async Task<ServisSonucu> CagirAsync(Func<TKanal, Task<ServisSonucu>> cagri)
    {
        var kanal = _fabrika.CreateChannel();
        var iletisim = (IClientChannel)kanal;
        try
        {
            var sonuc = await cagri(kanal);
            iletisim.Close();
            return sonuc;
        }
        catch (TimeoutException)
        {
            iletisim.Abort();
            return new ServisSonucu(false, "ZAMAN_ASIMI", $"{_servisAdi} yanıt vermedi (zaman aşımı).", null, true);
        }
        catch (System.ServiceModel.Security.MessageSecurityException)
        {
            // HTTP 401: kullanıcı adı/şifre hatalı. Tekrar denemek düzeltmez → kalıcı hata.
            iletisim.Abort();
            return new ServisSonucu(false, "YETKI", $"{_servisAdi} kimlik doğrulamayı reddetti (HTTP 401). Kullanıcı bilgilerini kontrol edin.", null, false);
        }
        catch (CommunicationException ex)
        {
            iletisim.Abort();
            var neden = ex switch
            {
                ServerTooBusyException => "servis geçici olarak hizmet veremiyor (HTTP 503)",
                EndpointNotFoundException => "servis adresine ulaşılamadı",
                ProtocolException => "servisten beklenmeyen yanıt geldi",
                _ => "iletişim hatası",
            };
            return new ServisSonucu(false, "ILETISIM", $"{_servisAdi}: {neden}.", null, true);
        }
    }

    public void Dispose()
    {
        try { _fabrika.Close(); } catch { _fabrika.Abort(); }
        GC.SuppressFinalize(this);
    }
}

public sealed class MedulaIstemcisi(IOptions<MedulaAyarlari> secenekler)
    : SoapIstemciTabani<IHastaKabulIslemleriIstemci>(secenekler.Value, "MEDULA"), IMedulaIstemcisi
{
    public Task<ServisSonucu> ProvizyonAlAsync(ProvizyonGirisDVO giris, CancellationToken ct = default) =>
        CagirAsync(async k =>
        {
            var c = await k.hastaKabulAsync(giris);
            var basarili = c.sonucKodu == MedulaSabitleri.BasariKodu;
            // MEDULA'da 9xxx kodları sistem kaynaklı (geçici); diğerleri iş kuralı (kalıcı) hatası.
            return new ServisSonucu(basarili, c.sonucKodu, c.sonucMesaji, c.takipNo, !basarili && c.sonucKodu.StartsWith('9'));
        });
}

public sealed class ENabizIstemcisi(IOptions<ENabizAyarlari> secenekler, IOptions<TesisAyarlari> tesis)
    : SoapIstemciTabani<ISysServisIstemci>(secenekler.Value, "e-Nabız"), IENabizIstemcisi
{
    public Task<ServisSonucu> PaketGonderAsync(string paketKodu, string icerik, CancellationToken ct = default) =>
        CagirAsync(async k =>
        {
            var c = await k.SYSSendMessageAsync(new SysMesajGiris
            {
                paketKodu = paketKodu,
                saglikTesisKodu = tesis.Value.Kodu,
                icerik = icerik,
            });
            var basarili = c.sonucKodu == ENabizSabitleri.BasariKodu;
            // E9xx: servis tarafı geçici hata; diğer E kodları paket içeriği hatası (yeniden denemek işe yaramaz).
            return new ServisSonucu(basarili, c.sonucKodu, c.sonucMesaji, c.sysTakipNo, !basarili && c.sonucKodu.StartsWith("E9"));
        });
}
