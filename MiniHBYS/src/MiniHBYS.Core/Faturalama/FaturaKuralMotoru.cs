namespace MiniHBYS.Core.Faturalama;

/// <summary>
/// Başvuruyu faturalamadan önce tüm kurallardan geçirir.
/// Risk skoru: her engelleyici bulgu 30, her uyarı 10 puan (en fazla 100).
/// Riskli tutar: kesintiye uğrayabilecek kalemlerin toplamı (aynı kalem iki kez sayılmaz,
/// birden çok kurala takılan satırın en yüksek riski alınır).
/// </summary>
public sealed class FaturaKuralMotoru(IEnumerable<IFaturaKurali> kurallar)
{
    public const int EngelleyiciPuani = 30;
    public const int UyariPuani = 10;

    private readonly IReadOnlyList<IFaturaKurali> _kurallar = kurallar.ToList();

    public IReadOnlyList<IFaturaKurali> Kurallar => _kurallar;

    public static FaturaKuralMotoru Varsayilan() => new(
    [
        new MuayeneNotuKurali(),
        new TaniVarKurali(),
        new EndikasyonKurali(),
        new TaniIslemUyumuKurali(),
        new MukerrerIslemKurali(),
        new ProvizyonKurali(),
        new CinsiyetKurali(),
        new BasamakKurali(),
        new SonucVarKurali(),
    ]);

    public DenetimSonucu Denetle(FaturaBaglami baglam)
    {
        var bulgular = _kurallar.SelectMany(k => k.Degerlendir(baglam)).ToList();

        var skor = Math.Min(100, bulgular.Sum(b => b.Seviye == KuralSeviyesi.Engelleyici ? EngelleyiciPuani : UyariPuani));

        var riskli = bulgular
            .SelectMany(b => b.KalemRiskleri)
            .GroupBy(kv => kv.Key)
            .Sum(g => g.Max(kv => kv.Value));

        return new DenetimSonucu(bulgular, skor, baglam.ToplamTutar, riskli);
    }
}
