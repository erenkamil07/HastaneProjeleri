using Microsoft.EntityFrameworkCore;

namespace MiniStok.Api.Veri;

public class StokDbContext(DbContextOptions<StokDbContext> o) : DbContext(o)
{
    public DbSet<Malzeme> Malzemeler => Set<Malzeme>();
    public DbSet<Depo> Depolar => Set<Depo>();
    public DbSet<Parti> Partiler => Set<Parti>();
    public DbSet<Stok> Stoklar => Set<Stok>();
    public DbSet<Hareket> Hareketler => Set<Hareket>();
    public DbSet<KarekodBirim> KarekodBirimleri => Set<KarekodBirim>();
    public DbSet<Talep> Talepler => Set<Talep>();
    public DbSet<Kullanici> Kullanicilar => Set<Kullanici>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.HasDefaultSchema("stok");

        b.Entity<Malzeme>(e =>
        {
            e.Property(x => x.Ad).HasMaxLength(150);
            e.Property(x => x.Gtin).HasMaxLength(14).IsFixedLength().IsUnicode(false);
            e.HasIndex(x => x.Gtin).IsUnique();
            e.Property(x => x.Tur).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.Birim).HasMaxLength(20);
            e.Property(x => x.BirimFiyat).HasPrecision(12, 2);
        });

        b.Entity<Depo>(e =>
        {
            e.Property(x => x.Kod).HasMaxLength(20).IsUnicode(false);
            e.HasIndex(x => x.Kod).IsUnique();
            e.Property(x => x.Ad).HasMaxLength(80);
            e.Property(x => x.Tur).HasConversion<string>().HasMaxLength(10);
        });

        b.Entity<Parti>(e =>
        {
            e.Property(x => x.LotNo).HasMaxLength(20).IsUnicode(false);
            e.HasOne(x => x.Malzeme).WithMany().HasForeignKey(x => x.MalzemeId).OnDelete(DeleteBehavior.Restrict);
            // Aynı malzemenin aynı lotu tek kayıttır (karekoddaki 10 alanı).
            e.HasIndex(x => new { x.MalzemeId, x.LotNo }).IsUnique();
            e.HasIndex(x => x.Skt);
        });

        b.Entity<Stok>(e =>
        {
            e.HasKey(x => new { x.DepoId, x.PartiId });
            e.HasOne(x => x.Depo).WithMany().HasForeignKey(x => x.DepoId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Parti).WithMany().HasForeignKey(x => x.PartiId).OnDelete(DeleteBehavior.Restrict);
            // Son savunma hattı: uygulama hatası olsa bile eksi stok veritabanına yazılamaz.
            e.ToTable(t => t.HasCheckConstraint("CK_Stok_MiktarNegatifOlamaz", "[Miktar] >= 0"));
        });

        b.Entity<Hareket>(e =>
        {
            e.Property(x => x.Tur).HasConversion<string>().HasMaxLength(10);
            e.Property(x => x.Kullanici).HasMaxLength(50);
            e.Property(x => x.BelgeNo).HasMaxLength(30);
            e.Property(x => x.HastaProtokol).HasMaxLength(20);
            e.Property(x => x.Aciklama).HasMaxLength(300);
            e.HasOne(x => x.Parti).WithMany().HasForeignKey(x => x.PartiId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.KaynakDepo).WithMany().HasForeignKey(x => x.KaynakDepoId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.HedefDepo).WithMany().HasForeignKey(x => x.HedefDepoId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Talep).WithMany().HasForeignKey(x => x.TalepId).OnDelete(DeleteBehavior.Restrict);
            e.ToTable(t => t.HasCheckConstraint("CK_Hareket_MiktarPozitif", "[Miktar] > 0"));
            // Tüketim hızı sorgusu: (tür, kaynak depo, zaman) üzerinden.
            e.HasIndex(x => new { x.Tur, x.KaynakDepoId, x.Zaman }).IncludeProperties(x => new { x.PartiId, x.Miktar });
            e.HasIndex(x => x.Zaman);
        });

        b.Entity<KarekodBirim>(e =>
        {
            e.Property(x => x.Gtin).HasMaxLength(14).IsFixedLength().IsUnicode(false);
            e.Property(x => x.SeriNo).HasMaxLength(20).IsUnicode(false);
            e.Property(x => x.Durum).HasConversion<string>().HasMaxLength(12);
            // İTS'de bir kutu (GTIN + seri) tekildir: aynı karekod ikinci kez kabul edilemez.
            e.HasIndex(x => new { x.Gtin, x.SeriNo }).IsUnique();
            e.HasOne(x => x.Parti).WithMany().HasForeignKey(x => x.PartiId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<Talep>(e =>
        {
            e.Property(x => x.Durum).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.Isteyen).HasMaxLength(50);
            e.Property(x => x.Karsilayan).HasMaxLength(50);
            e.Property(x => x.Not).HasMaxLength(300);
            e.Property(x => x.SatirSurumu).IsRowVersion();
            e.HasOne(x => x.ServisDepo).WithMany().HasForeignKey(x => x.ServisDepoId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Malzeme).WithMany().HasForeignKey(x => x.MalzemeId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.Durum, x.Zaman });
            e.ToTable(t => t.HasCheckConstraint("CK_Talep_Miktar", "[Miktar] > 0 AND [KarsilananMiktar] BETWEEN 0 AND [Miktar]"));
        });

        b.Entity<Kullanici>(e =>
        {
            e.ToTable("Kullanici", "guvenlik");
            e.Property(x => x.KullaniciAdi).HasMaxLength(50).IsUnicode(false);
            e.HasIndex(x => x.KullaniciAdi).IsUnique();
            e.Property(x => x.AdSoyad).HasMaxLength(100);
            e.Property(x => x.SifreHash).HasMaxLength(200).IsUnicode(false);
            e.Property(x => x.Rol).HasMaxLength(20).IsUnicode(false);
            e.HasOne<Depo>().WithMany().HasForeignKey(x => x.DepoId).OnDelete(DeleteBehavior.Restrict);
        });
    }
}

public sealed class TasarimZamaniFabrikasi : Microsoft.EntityFrameworkCore.Design.IDesignTimeDbContextFactory<StokDbContext>
{
    public StokDbContext CreateDbContext(string[] args) => new(new DbContextOptionsBuilder<StokDbContext>()
        .UseSqlServer("Server=.;Database=MiniStok;Integrated Security=True;TrustServerCertificate=True", s => s.UseCompatibilityLevel(160))
        .Options);
}
