namespace MiniStok.Api.Alan;

/// <summary>Bir depodaki bir partinin miktarı.</summary>
public sealed record PartiStok(int PartiId, string LotNo, DateOnly Skt, int Miktar);

public sealed record DagitimKalemi(int PartiId, string LotNo, DateOnly Skt, int Miktar);

public sealed record FefoSonucu(IReadOnlyList<DagitimKalemi> Kalemler, int Istenen)
{
    public int Karsilanan => Kalemler.Sum(k => k.Miktar);
    public int Eksik => Istenen - Karsilanan;
}

/// <summary>
/// FEFO (First Expired, First Out): çıkış, son kullanma tarihi en yakın kullanılabilir partiden başlar.
/// Miadı geçmiş partiler hiçbir zaman dağıtılmaz; SKT günü dahil kullanılabilir kabul edilir.
/// </summary>
public static class Fefo
{
    public static bool MiadiGecmis(DateOnly skt, DateOnly bugun) => skt < bugun;

    public static IEnumerable<PartiStok> Sirala(IEnumerable<PartiStok> stok) =>
        stok.OrderBy(p => p.Skt).ThenBy(p => p.PartiId);

    public static FefoSonucu Dagit(IEnumerable<PartiStok> stok, int istenen, DateOnly bugun)
    {
        if (istenen <= 0) throw new ArgumentOutOfRangeException(nameof(istenen), "Miktar pozitif olmalı.");
        var kalemler = new List<DagitimKalemi>();
        var kalan = istenen;
        foreach (var p in Sirala(stok.Where(p => p.Miktar > 0 && !MiadiGecmis(p.Skt, bugun))))
        {
            if (kalan == 0) break;
            var al = Math.Min(kalan, p.Miktar);
            kalemler.Add(new DagitimKalemi(p.PartiId, p.LotNo, p.Skt, al));
            kalan -= al;
        }
        return new FefoSonucu(kalemler, istenen);
    }

    /// <summary>Seçilen partiden önce tüketilmesi gereken (daha erken SKT'li, kullanılabilir) parti varsa onu döner.</summary>
    public static PartiStok? DahaErkenParti(IEnumerable<PartiStok> stok, int secilenPartiId, DateOnly bugun)
    {
        var liste = stok.Where(p => p.Miktar > 0 && !MiadiGecmis(p.Skt, bugun)).ToList();
        var secilen = liste.FirstOrDefault(p => p.PartiId == secilenPartiId);
        if (secilen is null) return null;
        return Sirala(liste).FirstOrDefault(p => p.Skt < secilen.Skt);
    }
}
