using System.Globalization;
using System.Xml.Linq;
using Microsoft.Extensions.Options;
using MiniHBYS.Api.Veri;

namespace MiniHBYS.Api.Entegrasyon;

/// <summary>
/// e-Nabız SYS paketlerinin SADELEŞTİRİLMİŞ XML karşılıklarını üretir (103 Muayene, 105 Lab sonuç, 106 Çıkış).
/// Gerçek paket şemaları (VEM) Bakanlıkça firmalara verilir; bu format resmi değildir.
/// </summary>
public class ENabizPaketUretici(IOptions<TesisAyarlari> tesis)
{
    public const string Muayene = "103";
    public const string LabSonuc = "105";
    public const string Cikis = "106";

    private static string Tarih(DateTime t) => t.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture);

    private XElement Govde(string kod, Basvuru b, params object[] icerik) =>
        new("SYSPaket",
            new XAttribute("kod", kod),
            new XAttribute("simulasyon", "true"),
            new XElement("SaglikTesisKodu", tesis.Value.Kodu),
            new XElement("Hasta",
                new XElement("HastaTCKimlikNo", b.Hasta!.Tckn),
                new XElement("Cinsiyet", b.Hasta.Cinsiyet == Core.Faturalama.Cinsiyet.Kadin ? "K" : "E"),
                new XElement("DogumTarihi", b.Hasta.DogumTarihi.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture))),
            new XElement("Basvuru",
                new XElement("ProtokolNo", b.ProtokolNo),
                new XElement("BransKodu", b.BransKodu),
                new XElement("HekimTescilNo", b.Hekim?.TescilNo),
                new XElement("MedulaTakipNo", b.ProvizyonTakipNo),
                new XElement("BasvuruZamani", Tarih(b.BasvuruZamani))),
            icerik);

    /// <summary>103 — Muayene bilgisi ve tanılar.</summary>
    public string MuayenePaketi(Basvuru b) => Govde(Muayene, b,
        new XElement("Muayene",
            new XElement("Sikayet", b.Muayene?.Sikayet),
            new XElement("Bulgu", b.Muayene?.Bulgu)),
        new XElement("Tanilar", b.Tanilar.Select(t =>
            new XElement("Tani",
                new XElement("Icd10Kodu", t.Icd10Kodu),
                new XElement("TaniTipi", t.Tip == TaniTipi.Kesin ? "KESIN" : "ON"))))).ToString();

    /// <summary>105 — Tek bir tetkik isteminin laboratuvar sonuçları (LOINC kodlu).</summary>
    public string LabSonucPaketi(Basvuru b, HizmetIstemi istem) => Govde(LabSonuc, b,
        new XElement("Tetkik",
            new XElement("SutKodu", istem.SutKodu),
            new XElement("IstemZamani", Tarih(istem.IstemZamani)),
            new XElement("Sonuclar", istem.Sonuclar.Select(s =>
                new XElement("Sonuc",
                    new XElement("LoincKodu", s.LoincKodu),
                    new XElement("Deger", s.Deger.ToString(CultureInfo.InvariantCulture)),
                    new XElement("Birim", s.LoincTest?.Birim),
                    new XElement("ReferansDisi", s.ReferansDisi),
                    new XElement("Panik", s.Panik),
                    new XElement("SonucZamani", Tarih(s.SonucZamani))))))).ToString();

    /// <summary>106 — Hasta çıkışı (başvurunun kapanışı) ve yapılan hizmetler.</summary>
    public string CikisPaketi(Basvuru b, DateTime cikisZamani) => Govde(Cikis, b,
        new XElement("Cikis",
            new XElement("CikisZamani", Tarih(cikisZamani)),
            new XElement("Hizmetler", b.Istemler.Select(i =>
                new XElement("Hizmet",
                    new XElement("SutKodu", i.SutKodu),
                    new XElement("Adet", i.Adet)))))).ToString();

    public static ENabizPaket YeniPaket(int basvuruId, string kod, string icerik, DateTime simdi) => new()
    {
        BasvuruId = basvuruId,
        PaketKodu = kod,
        Icerik = icerik,
        OlusturmaZamani = simdi,
        SonrakiDenemeZamani = simdi,
    };
}
