using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace MiniRandevu.Api.Veri;

public class RandevuDbContext(DbContextOptions<RandevuDbContext> o) : DbContext(o)
{
    public DbSet<Poliklinik> Poliklinikler => Set<Poliklinik>();
    public DbSet<Doktor> Doktorlar => Set<Doktor>();
    public DbSet<Hasta> Hastalar => Set<Hasta>();
    public DbSet<Randevu> Randevular => Set<Randevu>();
    public DbSet<Hatirlatma> Hatirlatmalar => Set<Hatirlatma>();
    public DbSet<ModelSurumu> ModelSurumleri => Set<ModelSurumu>();
    public DbSet<Kullanici> Kullanicilar => Set<Kullanici>();

    protected override void ConfigureConventions(ModelConfigurationBuilder b)
    {
        // Enum'lar metin olarak: SQL raporları ve el ile sorgular okunur kalsın.
        b.Properties<RandevuKanali>().HaveConversion<string>().HaveMaxLength(12);
        b.Properties<RandevuDurumu>().HaveConversion<string>().HaveMaxLength(12);
        b.Properties<HatirlatmaTuru>().HaveConversion<string>().HaveMaxLength(8);
        b.Properties<HatirlatmaSonucu>().HaveConversion<string>().HaveMaxLength(12);
    }

    protected override void OnModelCreating(ModelBuilder m)
    {
        m.HasDefaultSchema("randevu");

        m.Entity<Poliklinik>(e =>
        {
            e.Property(x => x.Kod).HasMaxLength(8);
            e.Property(x => x.Ad).HasMaxLength(80);
            e.HasIndex(x => x.Kod).IsUnique();
        });
        m.Entity<Doktor>(e =>
        {
            e.Property(x => x.AdSoyad).HasMaxLength(80);
            e.ToTable(t => t.HasCheckConstraint("CK_Doktor_Slot", "SlotDakika IN (10, 15, 20, 30)"));
        });
        m.Entity<Hasta>(e =>
        {
            e.Property(x => x.ProtokolNo).HasMaxLength(12);
            e.Property(x => x.AdSoyad).HasMaxLength(80);
            e.Property(x => x.Ilce).HasMaxLength(40);
            e.Property(x => x.Telefon).HasMaxLength(16);
            e.Property(x => x.Cinsiyet).HasColumnType("char(1)");
            e.HasIndex(x => x.ProtokolNo).IsUnique();
            e.HasIndex(x => x.AdSoyad);
        });
        m.Entity<Randevu>(e =>
        {
            e.Property(x => x.SatirSurumu).IsRowVersion();
            e.Property(x => x.DurumKullanici).HasMaxLength(40);
            e.Property(x => x.IptalNedeni).HasMaxLength(200);
            e.HasIndex(x => new { x.DoktorId, x.Zaman }, "IX_Randevu_DoktorZaman");
            e.HasIndex(x => new { x.HastaId, x.Zaman });
            e.HasIndex(x => new { x.Durum, x.Zaman });
            // Aynı hekimde aynı slota tek normal randevu; kapasite üstü (Ek) randevular bu kuralın dışında.
            e.HasIndex(x => new { x.DoktorId, x.Zaman }, "UX_Randevu_Slot").IsUnique()
                .HasFilter("[Kanal] <> 'Ek' AND [Durum] <> 'IptalHasta' AND [Durum] <> 'IptalKurum'");
            e.ToTable(t =>
            {
                t.HasCheckConstraint("CK_Randevu_Risk", "RiskSkoru IS NULL OR (RiskSkoru >= 0 AND RiskSkoru <= 1)");
                t.HasCheckConstraint("CK_Randevu_Olusturma", "OlusturmaZamani <= Zaman");
            });
        });
        m.Entity<Hatirlatma>(e =>
        {
            e.Property(x => x.Kullanici).HasMaxLength(40);
            e.Property(x => x.Not).HasMaxLength(200);
            e.HasIndex(x => x.RandevuId);
        });
        m.Entity<ModelSurumu>(e =>
        {
            e.Property(x => x.Ad).HasMaxLength(20);
            e.Property(x => x.Egiten).HasMaxLength(40);
            e.HasIndex(x => x.Aktif).IsUnique().HasFilter("[Aktif] = 1"); // aynı anda tek aktif model
        });
        m.Entity<Kullanici>(e =>
        {
            e.ToTable("Kullanici", "guvenlik");
            e.Property(x => x.KullaniciAdi).HasMaxLength(40);
            e.Property(x => x.AdSoyad).HasMaxLength(80);
            e.Property(x => x.Rol).HasMaxLength(20);
            e.HasIndex(x => x.KullaniciAdi).IsUnique();
        });
    }
}

public class TasarimZamaniFabrikasi : IDesignTimeDbContextFactory<RandevuDbContext>
{
    public RandevuDbContext CreateDbContext(string[] args) => new(new DbContextOptionsBuilder<RandevuDbContext>()
        .UseSqlServer(@"Server=.\SQLEXPRESS01;Database=MiniRandevu;Integrated Security=True;TrustServerCertificate=True").Options);
}
