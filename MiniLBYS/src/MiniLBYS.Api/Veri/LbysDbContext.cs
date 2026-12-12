using Microsoft.EntityFrameworkCore;

namespace MiniLBYS.Api.Veri;

public class LbysDbContext(DbContextOptions<LbysDbContext> o) : DbContext(o)
{
    public DbSet<Hasta> Hastalar => Set<Hasta>();
    public DbSet<Test> Testler => Set<Test>();
    public DbSet<Cihaz> Cihazlar => Set<Cihaz>();
    public DbSet<CihazTestEslesme> Eslesmeler => Set<CihazTestEslesme>();
    public DbSet<Numune> Numuneler => Set<Numune>();
    public DbSet<Tetkik> Tetkikler => Set<Tetkik>();
    public DbSet<Sonuc> Sonuclar => Set<Sonuc>();
    public DbSet<PanikBildirim> PanikBildirimleri => Set<PanikBildirim>();
    public DbSet<CihazMesaji> CihazMesajlari => Set<CihazMesaji>();
    public DbSet<Kullanici> Kullanicilar => Set<Kullanici>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.HasDefaultSchema("lbys");
        // Barkod: yyMMdd + 5 haneli günlük olmayan sıra. SEQUENCE eşzamanlı kabulde çakışmayı önler.
        b.HasSequence<long>("BarkodSirasi").StartsAt(1);

        b.Entity<Hasta>(e =>
        {
            e.Property(x => x.Tckn).HasMaxLength(11).IsFixedLength().IsUnicode(false);
            e.HasIndex(x => x.Tckn).IsUnique();
            e.Property(x => x.Ad).HasMaxLength(50);
            e.Property(x => x.Soyad).HasMaxLength(50);
            e.Property(x => x.Cinsiyet).HasConversion<string>().HasMaxLength(10);
        });

        b.Entity<Test>(e =>
        {
            e.HasKey(x => x.LoincKodu);
            e.Property(x => x.LoincKodu).HasMaxLength(10).IsUnicode(false);
            e.Property(x => x.Ad).HasMaxLength(100);
            e.Property(x => x.KisaAd).HasMaxLength(20);
            e.Property(x => x.Bolum).HasMaxLength(30);
            e.Property(x => x.Birim).HasMaxLength(20);
            e.Property(x => x.NumuneTipi).HasConversion<string>().HasMaxLength(10);
            foreach (var p in new[] { nameof(Test.RefAlt), nameof(Test.RefUst), nameof(Test.PanikAlt), nameof(Test.PanikUst), nameof(Test.DeltaEsikYuzde) })
                e.Property(p).HasPrecision(12, 4);
        });

        b.Entity<Cihaz>(e =>
        {
            e.HasKey(x => x.Kod);
            e.Property(x => x.Kod).HasMaxLength(20).IsUnicode(false);
            e.Property(x => x.Ad).HasMaxLength(100);
            e.Property(x => x.Protokol).HasMaxLength(10).IsUnicode(false);
            e.Property(x => x.NumuneTipi).HasConversion<string>().HasMaxLength(10);
        });

        b.Entity<CihazTestEslesme>(e =>
        {
            e.HasKey(x => new { x.CihazKodu, x.CihazTestKodu });
            e.Property(x => x.CihazKodu).HasMaxLength(20).IsUnicode(false);
            e.Property(x => x.CihazTestKodu).HasMaxLength(20).IsUnicode(false);
            e.Property(x => x.Carpan).HasPrecision(12, 6);
            e.HasOne<Cihaz>().WithMany(c => c.Eslesmeler).HasForeignKey(x => x.CihazKodu);
            e.HasOne(x => x.Test).WithMany().HasForeignKey(x => x.LoincKodu);
            // Bir LBYS testi bir cihazda tek kodla eşleşir.
            e.HasIndex(x => new { x.CihazKodu, x.LoincKodu }).IsUnique();
        });

        b.Entity<Numune>(e =>
        {
            e.Property(x => x.Barkod).HasMaxLength(20).IsUnicode(false);
            e.HasIndex(x => x.Barkod).IsUnique();
            e.Property(x => x.NumuneTipi).HasConversion<string>().HasMaxLength(10);
            e.Property(x => x.Oncelik).HasConversion<string>().HasMaxLength(10);
            e.Property(x => x.Durum).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.IsteyenBirim).HasMaxLength(60);
            e.Property(x => x.KabulEden).HasMaxLength(50);
            e.Property(x => x.RedNedeni).HasMaxLength(200);
            e.Property(x => x.SatirVersiyonu).IsRowVersion();
            e.HasIndex(x => new { x.Durum, x.KabulZamani });
            e.HasOne(x => x.Hasta).WithMany().HasForeignKey(x => x.HastaId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<Tetkik>(e =>
        {
            e.Property(x => x.LoincKodu).HasMaxLength(10).IsUnicode(false);
            e.Property(x => x.Durum).HasConversion<string>().HasMaxLength(20);
            e.HasOne(x => x.Numune).WithMany(n => n.Tetkikler).HasForeignKey(x => x.NumuneId);
            e.HasOne(x => x.Test).WithMany().HasForeignKey(x => x.LoincKodu).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.NumuneId, x.LoincKodu }).IsUnique();
        });

        b.Entity<Sonuc>(e =>
        {
            e.Property(x => x.CihazKodu).HasMaxLength(20).IsUnicode(false);
            e.Property(x => x.HamDeger).HasMaxLength(30);
            e.Property(x => x.Deger).HasPrecision(14, 4);
            e.Property(x => x.OncekiDeger).HasPrecision(14, 4);
            e.Property(x => x.DeltaYuzde).HasPrecision(9, 2);
            e.Property(x => x.CihazBayragi).HasMaxLength(5).IsUnicode(false);
            e.Property(x => x.CihazNotu).HasMaxLength(200);
            e.Property(x => x.Bayrak).HasMaxLength(5).IsUnicode(false);
            e.Property(x => x.OnayEngelleri).HasMaxLength(500);
            e.Property(x => x.TeknikOnaylayan).HasMaxLength(50);
            e.Property(x => x.UzmanOnaylayan).HasMaxLength(50);
            e.HasOne(x => x.Tetkik).WithMany(t => t.Sonuclar).HasForeignKey(x => x.TetkikId);
            // Bir tetkikin en fazla bir aktif sonucu olabilir (filtreli benzersiz indeks).
            e.HasIndex(x => x.TetkikId).IsUnique().HasFilter("[Aktif] = 1").HasDatabaseName("UX_Sonuc_TetkikAktif");
            e.HasIndex(x => new { x.Panik, x.Aktif });
        });

        b.Entity<PanikBildirim>(e =>
        {
            e.Property(x => x.BildirilenKisi).HasMaxLength(100);
            e.Property(x => x.BildirimYolu).HasMaxLength(20);
            e.Property(x => x.Not).HasMaxLength(300);
            e.Property(x => x.Bildiren).HasMaxLength(50);
            e.HasOne(x => x.Sonuc).WithOne(s => s.PanikBildirim).HasForeignKey<PanikBildirim>(x => x.SonucId);
        });

        b.Entity<CihazMesaji>(e =>
        {
            e.Property(x => x.CihazKodu).HasMaxLength(20).IsUnicode(false);
            e.Property(x => x.Yon).HasMaxLength(10);
            e.Property(x => x.Tur).HasMaxLength(20);
            e.Property(x => x.Barkod).HasMaxLength(20).IsUnicode(false);
            e.Property(x => x.Hata).HasMaxLength(300);
            e.HasIndex(x => new { x.CihazKodu, x.Id });
        });

        b.Entity<Kullanici>(e =>
        {
            e.ToTable("Kullanici", "guvenlik");
            e.Property(x => x.KullaniciAdi).HasMaxLength(50).IsUnicode(false);
            e.HasIndex(x => x.KullaniciAdi).IsUnique();
            e.Property(x => x.AdSoyad).HasMaxLength(100);
            e.Property(x => x.SifreHash).HasMaxLength(200).IsUnicode(false);
            e.Property(x => x.Rol).HasMaxLength(20).IsUnicode(false);
        });
    }
}

/// <summary>"dotnet ef" için: migration üretirken uygulamayı (cihaz dinleyicileriyle) ayağa kaldırmaya gerek kalmasın.</summary>
public sealed class TasarimZamaniFabrikasi : Microsoft.EntityFrameworkCore.Design.IDesignTimeDbContextFactory<LbysDbContext>
{
    public LbysDbContext CreateDbContext(string[] args) => new(new DbContextOptionsBuilder<LbysDbContext>()
        .UseSqlServer("Server=.;Database=MiniLBYS;Integrated Security=True;TrustServerCertificate=True", s => s.UseCompatibilityLevel(160))
        .Options);
}
