using MiniHBYS.Api.Veri;
using MiniHBYS.Core.Faturalama;

namespace MiniHBYS.Api.Uclar;

public record HastaOzetDto(int Id, string Tckn, string Ad, string Soyad, DateOnly DogumTarihi, Cinsiyet Cinsiyet, SosyalGuvence Guvence, string? Telefon);

public record HastaKayitIstegi(string Tckn, string Ad, string Soyad, DateOnly DogumTarihi, Cinsiyet Cinsiyet, SosyalGuvence Guvence, string? Telefon);

public record BasvuruAcIstegi(int HastaId, string BransKodu, int HekimId);

public record MuayeneIstegi(string? Sikayet, string? Hikaye, string? Bulgu, string? Plan);

public record TaniEkleIstegi(string Icd10Kodu, TaniTipi Tip);

public record IstemEkleIstegi(string SutKodu, int Adet, string? Endikasyon);

public record SonucGirisi(string LoincKodu, decimal Deger);

public record RaporGirisi(string Rapor);

public record BasvuruListeDto(
    int Id, string ProtokolNo, DateTime BasvuruZamani, BasvuruDurumu Durum,
    int HastaId, string HastaAdSoyad, string Tckn, SosyalGuvence Guvence,
    string BransKodu, string BransAdi, string HekimAdi,
    ProvizyonDurumu ProvizyonDurumu, string? ProvizyonTakipNo);

public record LabSonucDto(int Id, string LoincKodu, string TestAdi, decimal Deger, string Birim, decimal? RefAlt, decimal? RefUst, bool ReferansDisi, bool Panik, DateTime SonucZamani);

public record IstemDto(int Id, string SutKodu, string Ad, IslemKategorisi Kategori, int Adet, decimal Fiyat, string? Endikasyon,
    bool EndikasyonZorunlu, DateTime IstemZamani, string? SonucRaporu, List<string> BeklenenLoincKodlari, List<LabSonucDto> Sonuclar);

public record TaniDto(int Id, string Icd10Kodu, string Ad, TaniTipi Tip);

public record BasvuruDetayDto(
    int Id, string ProtokolNo, DateTime BasvuruZamani, BasvuruDurumu Durum,
    HastaOzetDto Hasta, string BransKodu, string BransAdi, int HekimId, string HekimAdi,
    ProvizyonDurumu ProvizyonDurumu, string? ProvizyonTakipNo, string? ProvizyonMesaji,
    MuayeneIstegi? Muayene, List<TaniDto> Tanilar, List<IstemDto> Istemler, DateTime? FaturaZamani);

public record BulguDto(string KuralKodu, string KuralAdi, KuralSeviyesi Seviye, string Mesaj, string Oneri, int? IstemId, decimal RiskliTutar);

public record DenetimSonucuDto(bool FaturalanabilirMi, int RiskSkoru, decimal ToplamTutar, decimal RiskliTutar, List<BulguDto> Bulgular);

public static class Eslemeler
{
    public static HastaOzetDto Dto(this Hasta h) =>
        new(h.Id, h.Tckn, h.Ad, h.Soyad, h.DogumTarihi, h.Cinsiyet, h.Guvence, h.Telefon);

    public static DenetimSonucuDto Dto(this DenetimSonucu s) =>
        new(s.FaturalanabilirMi, s.RiskSkoru, s.ToplamTutar, s.RiskliTutar,
            s.Bulgular.Select(b => new BulguDto(b.KuralKodu, b.KuralAdi, b.Seviye, b.Mesaj, b.Oneri, b.IstemId, b.RiskliTutar)).ToList());

    public static BasvuruDetayDto Dto(this Basvuru b) => new(
        b.Id, b.ProtokolNo, b.BasvuruZamani, b.Durum, b.Hasta!.Dto(), b.BransKodu, b.Brans?.Ad ?? b.BransKodu,
        b.HekimId, b.Hekim is null ? "" : $"Dr. {b.Hekim.Ad} {b.Hekim.Soyad}",
        b.ProvizyonDurumu, b.ProvizyonTakipNo, b.ProvizyonMesaji,
        b.Muayene is null ? null : new MuayeneIstegi(b.Muayene.Sikayet, b.Muayene.Hikaye, b.Muayene.Bulgu, b.Muayene.Plan),
        b.Tanilar.OrderBy(t => t.Id).Select(t => new TaniDto(t.Id, t.Icd10Kodu, t.Icd10?.Ad ?? "", t.Tip)).ToList(),
        b.Istemler.OrderBy(i => i.Id).Select(i => new IstemDto(
            i.Id, i.SutKodu, i.SutIslem?.Ad ?? "", i.SutIslem?.Kategori ?? IslemKategorisi.Girisimsel, i.Adet, i.SutIslem?.Fiyat ?? 0,
            i.Endikasyon, i.SutIslem?.EndikasyonZorunlu ?? false, i.IstemZamani, i.SonucRaporu, i.SutIslem?.LoincKodlari ?? [],
            i.Sonuclar.OrderBy(s => s.Id).Select(s => new LabSonucDto(s.Id, s.LoincKodu, s.LoincTest?.Ad ?? "", s.Deger, s.LoincTest?.Birim ?? "",
                s.LoincTest?.RefAlt, s.LoincTest?.RefUst, s.ReferansDisi, s.Panik, s.SonucZamani)).ToList())).ToList(),
        b.FaturaZamani);
}
