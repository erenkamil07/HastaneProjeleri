using MiniStok.Api.Alan;

namespace MiniStok.Tests;

public class FefoTestleri
{
    private static readonly DateOnly Bugun = new(2026, 12, 6);
    private static PartiStok P(int id, int sktGun, int miktar) => new(id, $"L{id}", Bugun.AddDays(sktGun), miktar);

    [Fact]
    public void En_yakin_SKT_once_cikar_ve_birden_cok_partiye_bolunur()
    {
        var d = Fefo.Dagit([P(1, 300, 50), P(2, 40, 10), P(3, 90, 20)], 25, Bugun);
        Assert.Equal([(2, 10), (3, 15)], d.Kalemler.Select(k => (k.PartiId, k.Miktar)));
        Assert.Equal(0, d.Eksik);
    }

    [Fact]
    public void Miadi_gecmis_parti_asla_dagitilmaz_SKT_gunu_kullanilabilir()
    {
        var d = Fefo.Dagit([P(1, -1, 100), P(2, 0, 5), P(3, 10, 5)], 8, Bugun);
        Assert.Equal([(2, 5), (3, 3)], d.Kalemler.Select(k => (k.PartiId, k.Miktar)));
    }

    [Fact]
    public void Yetersiz_stokta_eksik_raporlanir()
    {
        var d = Fefo.Dagit([P(1, 10, 3)], 5, Bugun);
        Assert.Equal(3, d.Karsilanan);
        Assert.Equal(2, d.Eksik);
    }

    [Fact]
    public void Elle_secilen_parti_icin_daha_erken_parti_bulunur()
    {
        PartiStok[] stok = [P(1, 30, 5), P(2, 200, 5), P(3, -3, 5)];
        Assert.Equal(1, Fefo.DahaErkenParti(stok, 2, Bugun)!.PartiId);
        Assert.Null(Fefo.DahaErkenParti(stok, 1, Bugun)); // miadı geçmiş 3 sayılmaz
    }
}

public class SktRiskTestleri
{
    private static readonly DateOnly Bugun = new(2026, 12, 6);
    private static PartiStok P(int id, int sktGun, int miktar) => new(id, $"L{id}", Bugun.AddDays(sktGun), miktar);

    [Fact]
    public void Hizli_tuketilen_yakin_SKT_risksiz_yavas_tuketilen_uzak_SKT_riskli()
    {
        // Sabit eşik ("SKT 60 gün içinde") ilkini alarm sayar, ikincisini kaçırırdı.
        var hizli = SktRiskHesabi.Hesapla([P(1, 50, 300)], 10, Bugun).Single();
        Assert.Equal(0, hizli.RiskliMiktar);
        Assert.Equal(30.0, hizli.TukenmeGunu);

        var yavas = SktRiskHesabi.Hesapla([P(1, 200, 500)], 1, Bugun).Single();
        Assert.Equal(300, yavas.RiskliMiktar);
        Assert.Equal(RiskSeviyesi.Orta, yavas.Seviye);
    }

    [Fact]
    public void Onceki_parti_sonrakinin_tuketimini_oteler()
    {
        // Hız 2/gün. Parti 1: 40 adet, 30 gün → 20 günde biter. Parti 2: SKT 45. gün, 20. günden sonra 25 gün × 2 = 50.
        var r = SktRiskHesabi.Hesapla([P(2, 45, 80), P(1, 30, 40)], 2, Bugun);
        Assert.Equal((1, 0), (r[0].PartiId, r[0].RiskliMiktar));
        Assert.Equal((2, 50, 30), (r[1].PartiId, r[1].TahminiTuketim, r[1].RiskliMiktar));
        Assert.Equal(RiskSeviyesi.Yuksek, r[1].Seviye);
    }

    [Fact]
    public void Onceki_parti_miadi_dolunca_tuketim_sonrakine_gecer()
    {
        // Parti 1 10. günde miadını doldurur (20 kalır, imha); 10. günden itibaren parti 2 tüketilir.
        var r = SktRiskHesabi.Hesapla([P(1, 10, 40), P(2, 20, 50)], 2, Bugun);
        Assert.Equal(20, r[0].RiskliMiktar);
        Assert.Equal(RiskSeviyesi.Kritik, r[0].Seviye);
        Assert.Equal(20, r[1].TahminiTuketim);
        Assert.Equal(30, r[1].RiskliMiktar);
    }

    [Fact]
    public void Tuketim_yoksa_hepsi_riskli_miadi_gecmis_ayri_sinif()
    {
        var r = SktRiskHesabi.Hesapla([P(1, 100, 7), P(2, -2, 3)], 0, Bugun);
        Assert.Contains(r, x => x.PartiId == 1 && x.RiskliMiktar == 7);
        Assert.Contains(r, x => x.PartiId == 2 && x.Seviye == RiskSeviyesi.MiadiGecmis);
    }

    [Fact]
    public void Transfer_daha_hizli_tuketen_servise_onerilir()
    {
        var dahiliye = new DepoMalzemeDurumu(2, "Dahiliye", 1, [P(10, 40, 150)]);
        var acil = new DepoMalzemeDurumu(1, "Acil", 8, [P(11, 400, 60)]);
        var cerrahi = new DepoMalzemeDurumu(3, "Cerrahi", 2, []);
        var o = SktRiskHesabi.TransferOner([dahiliye, acil, cerrahi], Bugun);

        var ilk = o.First();
        Assert.Equal((2, 1, 10), (ilk.KaynakDepoId, ilk.HedefDepoId, ilk.PartiId));
        Assert.Equal(110, o.Sum(x => x.Miktar)); // Dahiliye 40 günde 40 tüketir; 110 riskli → Acil hepsini alabilir (8 × 40 = 320)
    }

    [Fact]
    public void Hedefte_yeni_risk_dogursa_net_kazanc_dusulur()
    {
        // Hedefin kendi partisi 35 günde dolacak ve tam yetişiyor (hız 2, 70 adet). Erken SKT'li parti gelirse
        // hedefin kendi partisi gecikir ve kısmen bozulur: net kurtarılan, aktarılandan azdır.
        var kaynak = new DepoMalzemeDurumu(1, "A", 0, [P(1, 20, 30)]);
        var hedef = new DepoMalzemeDurumu(2, "B", 2, [P(2, 35, 70)]);
        var o = SktRiskHesabi.TransferOner([kaynak, hedef], Bugun);
        // Aktarılan 30 adet (20 günde 40 kapasite) hedefin kendi partisinden 30'unu bozar: net 0 → öneri yok.
        Assert.Empty(o);
    }

    [Fact]
    public void Esit_kazancta_ana_depo_son_tercih()
    {
        var kaynak = new DepoMalzemeDurumu(1, "Servis A", 0, [P(1, 60, 10)]);
        var ana = new DepoMalzemeDurumu(9, "Ana", 20, [], AnaDepo: true);
        var servis = new DepoMalzemeDurumu(2, "Servis B", 3, []);
        Assert.Equal(2, SktRiskHesabi.TransferOner([kaynak, ana, servis], Bugun).Single().HedefDepoId);
    }

    [Fact]
    public void Yedi_gunden_az_kalan_parti_icin_transfer_onerilmez()
    {
        var kaynak = new DepoMalzemeDurumu(1, "A", 0, [P(1, 5, 10)]);
        var hedef = new DepoMalzemeDurumu(2, "B", 10, []);
        Assert.Empty(SktRiskHesabi.TransferOner([kaynak, hedef], Bugun));
    }
}
