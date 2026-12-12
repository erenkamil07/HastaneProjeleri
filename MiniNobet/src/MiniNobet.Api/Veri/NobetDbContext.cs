using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace MiniNobet.Api.Veri;

public class NobetDbContext(DbContextOptions<NobetDbContext> o) : DbContext(o)
{
    public DbSet<Birim> Birimler => Set<Birim>();
    public DbSet<Gereksinim> Gereksinimler => Set<Gereksinim>();
    public DbSet<Personel> Personeller => Set<Personel>();
    public DbSet<Tatil> Tatiller => Set<Tatil>();
    public DbSet<Izin> Izinler => Set<Izin>();
    public DbSet<Tercih> Tercihler => Set<Tercih>();
    public DbSet<Cizelge> Cizelgeler => Set<Cizelge>();
    public DbSet<Atama> Atamalar => Set<Atama>();
    public DbSet<Degisim> Degisimler => Set<Degisim>();
    public DbSet<Bakiye> Bakiyeler => Set<Bakiye>();
    public DbSet<Kullanici> Kullanicilar => Set<Kullanici>();

    protected override void ConfigureConventions(ModelConfigurationBuilder b)
    {
        b.Properties<Enum>().HaveConversion<string>().HaveMaxLength(24);
        b.Properties<decimal>().HavePrecision(6, 2);
        b.Properties<string>().HaveMaxLength(200);
    }

    protected override void OnModelCreating(ModelBuilder m)
    {
        m.HasDefaultSchema("nobet");

        m.Entity<Birim>(e =>
        {
            e.HasIndex(x => x.Kod).IsUnique();
            e.Property(x => x.Kod).HasMaxLength(8);
            e.HasMany(x => x.Gereksinimler).WithOne().HasForeignKey(x => x.BirimId);
        });
        m.Entity<Gereksinim>(e =>
        {
            e.HasIndex(x => new { x.BirimId, x.Tur, x.Unvan }).IsUnique();
            e.ToTable(t => t.HasCheckConstraint("CK_Gereksinim_Adet", "[HaftaIciAdet] BETWEEN 0 AND 10 AND [HaftaSonuAdet] BETWEEN 0 AND 10"));
        });
        m.Entity<Personel>(e =>
        {
            e.HasIndex(x => new { x.BirimId, x.Unvan });
            e.ToTable(t =>
            {
                t.HasCheckConstraint("CK_Personel_Katsayi", "[YukKatsayisi] > 0 AND [YukKatsayisi] <= 1");
                t.HasCheckConstraint("CK_Personel_Sinir", "[AylikEnFazla] BETWEEN 0 AND 15");
            });
        });
        m.Entity<Tatil>(e => { e.HasKey(x => x.Tarih); e.Property(x => x.Ad).HasMaxLength(80); });
        m.Entity<Izin>(e =>
        {
            e.HasIndex(x => new { x.PersonelId, x.Baslangic });
            e.ToTable(t => t.HasCheckConstraint("CK_Izin_Tarih", "[Bitis] >= [Baslangic]"));
        });
        m.Entity<Tercih>(e => e.HasIndex(x => new { x.PersonelId, x.Tarih }).IsUnique());

        m.Entity<Cizelge>(e =>
        {
            e.HasIndex(x => new { x.BirimId, x.Yil, x.Ay }).IsUnique();
            e.Property(x => x.SatirSurumu).IsRowVersion();
            e.Property(x => x.CozumJson).HasMaxLength(-1);
            e.ToTable(t => t.HasCheckConstraint("CK_Cizelge_Ay", "[Ay] BETWEEN 1 AND 12"));
        });
        m.Entity<Atama>(e =>
        {
            e.HasIndex(x => new { x.CizelgeId, x.Tarih, x.SlotNo }).IsUnique().HasDatabaseName("UX_Atama_Slot");
            // Veritabanı da "aynı gün iki görev" kuralını uygular
            e.HasIndex(x => new { x.CizelgeId, x.Tarih, x.PersonelId }).IsUnique().HasFilter("[PersonelId] IS NOT NULL").HasDatabaseName("UX_Atama_KisiGun");
            e.HasIndex(x => new { x.PersonelId, x.Tarih }).HasDatabaseName("IX_Atama_KisiTarih");
            e.HasOne<Cizelge>().WithMany(x => x.Atamalar).HasForeignKey(x => x.CizelgeId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Personel).WithMany().HasForeignKey(x => x.PersonelId).OnDelete(DeleteBehavior.Restrict);
            e.ToTable(t => t.HasCheckConstraint("CK_Atama_Puan", "[Puan] > 0"));
        });
        m.Entity<Degisim>(e =>
        {
            e.HasOne(x => x.TalepEden).WithMany().HasForeignKey(x => x.TalepEdenId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.KarsiTaraf).WithMany().HasForeignKey(x => x.KarsiTarafId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Atama>().WithMany().HasForeignKey(x => x.VerilenAtamaId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Atama>().WithMany().HasForeignKey(x => x.AlinanAtamaId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Cizelge>().WithMany().HasForeignKey(x => x.CizelgeId).OnDelete(DeleteBehavior.Restrict);
            // Aynı nöbet için aynı anda tek açık talep
            e.HasIndex(x => x.VerilenAtamaId).IsUnique().HasFilter("[Durum] IN ('KarsiTarafBekliyor','SorumluBekliyor')").HasDatabaseName("UX_Degisim_AcikTalep");
            e.Property(x => x.Aciklama).HasMaxLength(500);
            e.ToTable(t => t.HasCheckConstraint("CK_Degisim_Taraf", "[TalepEdenId] <> [KarsiTarafId]"));
        });
        m.Entity<Bakiye>(e =>
        {
            e.HasIndex(x => new { x.PersonelId, x.CizelgeId }).IsUnique();
            e.HasOne<Personel>().WithMany().HasForeignKey(x => x.PersonelId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Cizelge>().WithMany().HasForeignKey(x => x.CizelgeId).OnDelete(DeleteBehavior.Cascade);
        });
        m.Entity<Kullanici>(e =>
        {
            e.ToTable("Kullanici", "guvenlik");
            e.HasIndex(x => x.KullaniciAdi).IsUnique();
            e.Property(x => x.KullaniciAdi).HasMaxLength(60);
            e.HasOne<Birim>().WithMany().HasForeignKey(x => x.BirimId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Personel>().WithMany().HasForeignKey(x => x.PersonelId).OnDelete(DeleteBehavior.Restrict);
        });
    }
}

public class TasarimFabrikasi : IDesignTimeDbContextFactory<NobetDbContext>
{
    public NobetDbContext CreateDbContext(string[] args) => new(new DbContextOptionsBuilder<NobetDbContext>()
        .UseSqlServer(@"Server=.\SQLEXPRESS01;Database=MiniNobet;Integrated Security=True;TrustServerCertificate=True", s => s.UseCompatibilityLevel(160)).Options);
}
