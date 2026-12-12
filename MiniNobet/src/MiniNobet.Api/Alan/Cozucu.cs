using System.Diagnostics;
using MiniNobet.Api.Veri;

namespace MiniNobet.Api.Alan;

public sealed record MaliyetKirilimi(double Toplam, double Acik, double Kidem, double Puan, double OzelGun, double Istemiyor, double Istiyor, double SikNobet);

public sealed record KisiOzeti(
    int KisiId, string Ad, Unvan Unvan, int Kidem, int Nobet, int Icap, double Puan, double Hedef, int OzelGun, double OzelGunHedef,
    int IstemedigiGunAtanan, int IstedigiGunVerilmeyen, int SikNobet, double Bakiye, int IzinliGun);

public sealed record CozumSonucu(
    int[] Atamalar, MaliyetKirilimi Baslangic, MaliyetKirilimi Son, List<KisiOzeti> Kisiler, List<Ihlal> Ihlaller,
    int Iterasyon, int KabulEdilen, long SureMs, int Tohum);

/// <summary>
/// Nöbet çizelgesi çözücüsü: açgözlü başlangıç + benzetimli tavlama (simulated annealing).
/// Sert kurallar (izin, nöbet sonrası izin, aynı gün tek görev, unvan, aylık sınır) hamlelerde hiç bozulmaz;
/// açık slot ve kıdemli eksikliği çok yüksek cezayla, adalet/tercih/sık nöbet ağırlıklı cezayla en aza indirilir.
/// </summary>
public static class Cozucu
{
    public static CozumSonucu Coz(Problem p, int tohum = 1, int iterasyon = 200_000)
    {
        var sw = Stopwatch.StartNew();
        var d = new Durum(p);
        var rnd = new Random(tohum);
        d.Baslat(rnd);
        var baslangic = d.Kirilim();

        var hareketli = Enumerable.Range(0, p.Slotlar.Count).Where(s => !p.Kilitli.ContainsKey(s)).ToArray();
        var unvanSlotlari = Enum.GetValues<Unvan>().ToDictionary(u => u, u => hareketli.Where(s => p.Slotlar[s].Unvan == u).ToArray());
        var maliyet = d.Toplam();
        var enIyi = (int[])d.SlotKisi.Clone();
        var enIyiMaliyet = maliyet;
        var kabul = 0;
        const double T0 = 30, T1 = 0.02;

        for (var i = 0; i < iterasyon && hareketli.Length > 0; i++)
        {
            var T = T0 * Math.Pow(T1 / T0, (double)i / iterasyon);
            var s1 = hareketli[rnd.Next(hareketli.Length)];
            double delta;
            if (rnd.NextDouble() < 0.55 || d.SlotKisi[s1] < 0)
            {
                // Yeniden atama: slotu aynı unvandan başka birine ver
                var aday = d.UnvanKisileri[p.Slotlar[s1].Unvan];
                if (aday.Length == 0) continue;
                var a = d.SlotKisi[s1];
                var q = aday[rnd.Next(aday.Length)];
                if (q == a) continue;
                var once = d.Yerel(a, q, p.Slotlar[s1].Gun);
                if (a >= 0) d.Cikar(s1);
                if (!d.Uygun(q, s1)) { if (a >= 0) d.Ekle(a, s1); continue; }
                d.Ekle(q, s1);
                delta = d.Yerel(a, q, p.Slotlar[s1].Gun) - once;
                if (delta <= 0 || rnd.NextDouble() < Math.Exp(-delta / T)) { maliyet += delta; kabul++; }
                else { d.Cikar(s1); if (a >= 0) d.Ekle(a, s1); continue; }
            }
            else
            {
                // Takas: iki farklı günün görevlilerini değiştir
                var havuz = unvanSlotlari[p.Slotlar[s1].Unvan];
                var s2 = havuz[rnd.Next(havuz.Length)];
                int a = d.SlotKisi[s1], b = d.SlotKisi[s2];
                int g1 = p.Slotlar[s1].Gun, g2 = p.Slotlar[s2].Gun;
                if (b < 0 || a == b || g1 == g2) continue;
                var once = d.Yerel(a, b, g1, g2);
                d.Cikar(s1); d.Cikar(s2);
                var tamam = d.Uygun(a, s2);
                if (tamam) { d.Ekle(a, s2); tamam = d.Uygun(b, s1); if (!tamam) d.Cikar(s2); }
                if (!tamam) { d.Ekle(a, s1); d.Ekle(b, s2); continue; }
                d.Ekle(b, s1);
                delta = d.Yerel(a, b, g1, g2) - once;
                if (delta <= 0 || rnd.NextDouble() < Math.Exp(-delta / T)) { maliyet += delta; kabul++; }
                else { d.Cikar(s1); d.Cikar(s2); d.Ekle(a, s1); d.Ekle(b, s2); continue; }
            }
            if (maliyet < enIyiMaliyet - 1e-9) { enIyiMaliyet = maliyet; Array.Copy(d.SlotKisi, enIyi, enIyi.Length); }
        }

        d.Yukle(enIyi);
        return new CozumSonucu(enIyi, baslangic, d.Kirilim(), d.Ozetler(), Kurallar.Denetle(p, enIyi), iterasyon, kabul, sw.ElapsedMilliseconds, tohum);
    }

    /// <summary>Hazır bir atama listesinin kişi özetleri ve maliyeti (elle düzenleme, değişim sonrası).</summary>
    public static (MaliyetKirilimi Maliyet, List<KisiOzeti> Kisiler) Degerlendir(Problem p, int[] atamalar)
    {
        var d = new Durum(p);
        d.Yukle(atamalar);
        return (d.Kirilim(), d.Ozetler());
    }

    private sealed class Durum
    {
        private readonly Problem p;
        private readonly int n, g;
        public readonly int[] SlotKisi;
        private readonly int[,] gunKisi;   // [kişi, gün] → slot ya da -1
        private readonly bool[,] izinli;
        private readonly sbyte[,] tercih;  // 1 = istemiyor, 2 = istiyor
        private readonly int[] sayi, oz;
        private readonly double[] puan;
        private readonly int[][] gunAsistanNobet, gunSlotlari;
        public readonly Dictionary<Unvan, int[]> UnvanKisileri;

        public Durum(Problem p)
        {
            this.p = p; n = p.Kisiler.Count; g = p.GunSayisi;
            SlotKisi = Enumerable.Repeat(-1, p.Slotlar.Count).ToArray();
            gunKisi = new int[n, g];
            for (var k = 0; k < n; k++) for (var t = 0; t < g; t++) gunKisi[k, t] = -1;
            izinli = new bool[n, g];
            foreach (var (k, t) in p.Izinli) if (t >= 0 && t < g) izinli[k, t] = true;
            tercih = new sbyte[n, g];
            foreach (var ((k, t), v) in p.Tercihler) if (t >= 0 && t < g) tercih[k, t] = (sbyte)(v == TercihTuru.Istemiyor ? 1 : 2);
            sayi = new int[n]; oz = new int[n]; puan = new double[n];
            gunSlotlari = Enumerable.Range(0, g).Select(t => Enumerable.Range(0, p.Slotlar.Count).Where(s => p.Slotlar[s].Gun == t).ToArray()).ToArray();
            gunAsistanNobet = Enumerable.Range(0, g).Select(t => Enumerable.Range(0, p.Slotlar.Count)
                .Where(s => p.Slotlar[s].Gun == t && p.Slotlar[s].Tur == NobetTuru.Nobet && p.Slotlar[s].Unvan == Unvan.Asistan).ToArray()).ToArray();
            UnvanKisileri = Enum.GetValues<Unvan>().ToDictionary(u => u, u => Enumerable.Range(0, n).Where(k => p.Kisiler[k].Unvan == u && !p.Kisiler[k].Muaf).ToArray());
        }

        private bool NobetMi(int s) => s >= 0 && p.Slotlar[s].Tur == NobetTuru.Nobet;

        /// <summary>k kişisi s slotuna (k'nin o gün başka görevi yokken) sert kuralları bozmadan yazılabilir mi?</summary>
        public bool Uygun(int k, int s)
        {
            var sl = p.Slotlar[s]; var t = sl.Gun; var kisi = p.Kisiler[k];
            if (kisi.Unvan != sl.Unvan || kisi.Muaf || izinli[k, t] || gunKisi[k, t] >= 0) return false;
            if (t > 0 ? NobetMi(gunKisi[k, t - 1]) : kisi.OncekiAySonGunNobet) return false;
            if (sl.Tur == NobetTuru.Nobet && t + 1 < g && gunKisi[k, t + 1] >= 0) return false;
            return sayi[k] < kisi.AylikEnFazla;
        }

        public void Ekle(int k, int s)
        {
            var sl = p.Slotlar[s];
            SlotKisi[s] = k; gunKisi[k, sl.Gun] = s; sayi[k]++; puan[k] += sl.Puan; if (sl.OzelGun) oz[k]++;
        }

        public void Cikar(int s)
        {
            var k = SlotKisi[s]; if (k < 0) return;
            var sl = p.Slotlar[s];
            SlotKisi[s] = -1; gunKisi[k, sl.Gun] = -1; sayi[k]--; puan[k] -= sl.Puan; if (sl.OzelGun) oz[k]--;
        }

        public void Yukle(int[] atamalar)
        {
            for (var s = 0; s < SlotKisi.Length; s++) Cikar(s);
            for (var s = 0; s < atamalar.Length; s++) if (atamalar[s] >= 0) Ekle(atamalar[s], s);
        }

        /// <summary>Açgözlü başlangıç: kilitliler yerleşir, sonra her gün için en az yüklü uygun kişi seçilir.</summary>
        public void Baslat(Random rnd)
        {
            foreach (var (s, k) in p.Kilitli) if (gunKisi[k, p.Slotlar[s].Gun] < 0) Ekle(k, s);
            var hedef = p.HedefPuan;
            for (var t = 0; t < g; t++)
            {
                var slotlar = gunSlotlari[t].Where(s => SlotKisi[s] < 0)
                    .OrderBy(s => NobetMi(s) && p.Slotlar[s].Unvan == Unvan.Asistan ? 0 : 1).ThenBy(s => s).ToList();
                foreach (var s in slotlar)
                {
                    var sl = p.Slotlar[s];
                    var adaylar = UnvanKisileri[sl.Unvan].Where(k => Uygun(k, s)).ToList();
                    if (p.KidemliGerekli && sl.Tur == NobetTuru.Nobet && sl.Unvan == Unvan.Asistan && !KidemliVar(t))
                    {
                        var kidemli = adaylar.Where(k => p.Kisiler[k].Kidem >= Problem.KidemEsigi).ToList();
                        if (kidemli.Count > 0) adaylar = kidemli;
                    }
                    if (adaylar.Count == 0) continue;
                    var secilen = adaylar.MinBy(k => puan[k] + sl.Puan - hedef[k] + (tercih[k, t] == 1 ? 2 : tercih[k, t] == 2 ? -1 : 0) + rnd.NextDouble() * 0.05);
                    Ekle(secilen, s);
                }
            }
        }

        private bool KidemliVar(int t) => gunAsistanNobet[t].Any(s => SlotKisi[s] >= 0 && p.Kisiler[SlotKisi[s]].Kidem >= Problem.KidemEsigi);

        private double GunMaliyeti(int t)
        {
            var c = 0.0;
            foreach (var s in gunSlotlari[t]) if (SlotKisi[s] < 0) c += p.Agirlik.Acik;
            if (p.KidemliGerekli && gunAsistanNobet[t].Length > 0 && !KidemliVar(t)) c += p.Agirlik.KidemEksik;
            return c;
        }

        private (double Puan, double Oz, int Istemiyor, int Istiyor, int Sik) Bilesenler(int k)
        {
            var kisi = p.Kisiler[k];
            int ist = 0, istY = 0, sik = 0;
            var onceki = kisi.OncekiAySonNobetUzakligi is { } u ? -1 - u : int.MinValue / 2;
            for (var t = 0; t < g; t++)
            {
                var s = gunKisi[k, t];
                if (tercih[k, t] == 1 && s >= 0) ist++;
                else if (tercih[k, t] == 2 && s < 0) istY++;
                if (NobetMi(s)) { if (t - onceki == 2) sik++; onceki = t; }
            }
            if (kisi.Muaf) return (0, 0, ist, istY, sik);
            return (Kare(puan[k] - p.HedefPuan[k]), Kare(oz[k] - p.OzelGunHedef[k]), ist, istY, sik);
        }

        private static double Kare(double x) => x * x;

        private double KisiMaliyeti(int k)
        {
            if (k < 0) return 0;
            var (pu, o, ist, istY, sik) = Bilesenler(k);
            var w = p.Agirlik;
            return w.Puan * pu + w.OzelGun * o + w.Istemiyor * ist + w.Istiyor * istY + w.SikNobet * sik;
        }

        /// <summary>Bir hamlenin etkilediği kişi ve günlerin maliyeti (delta hesabı için).</summary>
        public double Yerel(int a, int b, int g1, int g2 = -1) =>
            KisiMaliyeti(a) + (b != a ? KisiMaliyeti(b) : 0) + GunMaliyeti(g1) + (g2 >= 0 && g2 != g1 ? GunMaliyeti(g2) : 0);

        public double Toplam() => Kirilim().Toplam;

        public MaliyetKirilimi Kirilim()
        {
            var w = p.Agirlik;
            var acik = SlotKisi.Count(k => k < 0) * w.Acik;
            var kidem = p.KidemliGerekli ? Enumerable.Range(0, g).Count(t => gunAsistanNobet[t].Length > 0 && !KidemliVar(t)) * w.KidemEksik : 0;
            double pu = 0, o = 0, ist = 0, istY = 0, sik = 0;
            for (var k = 0; k < n; k++)
            {
                var b = Bilesenler(k);
                pu += w.Puan * b.Puan; o += w.OzelGun * b.Oz; ist += w.Istemiyor * b.Istemiyor; istY += w.Istiyor * b.Istiyor; sik += w.SikNobet * b.Sik;
            }
            return new(acik + kidem + pu + o + ist + istY + sik, acik, kidem, pu, o, ist, istY, sik);
        }

        public List<KisiOzeti> Ozetler() => Enumerable.Range(0, n).Select(k =>
        {
            var kisi = p.Kisiler[k];
            var b = Bilesenler(k);
            int nobet = 0, icap = 0;
            for (var t = 0; t < g; t++) { var s = gunKisi[k, t]; if (s >= 0) { if (NobetMi(s)) nobet++; else icap++; } }
            return new KisiOzeti(kisi.Id, kisi.Ad, kisi.Unvan, kisi.Kidem, nobet, icap, Math.Round(puan[k], 2), Math.Round(p.HedefPuan[k], 2),
                oz[k], Math.Round(p.OzelGunHedef[k], 2), b.Istemiyor, b.Istiyor, b.Sik, Math.Round(kisi.Bakiye, 2),
                Enumerable.Range(0, g).Count(t => izinli[k, t]));
        }).ToList();
    }
}
