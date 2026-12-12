using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MiniNobet.Api.Veri.Migrations
{
    /// <inheritdoc />
    public partial class Ilk : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "nobet");

            migrationBuilder.EnsureSchema(
                name: "guvenlik");

            migrationBuilder.CreateTable(
                name: "Birimler",
                schema: "nobet",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Kod = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: false),
                    Ad = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    KidemliGerekli = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Birimler", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Tatiller",
                schema: "nobet",
                columns: table => new
                {
                    Tarih = table.Column<DateOnly>(type: "date", nullable: false),
                    Ad = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    YarimGun = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Tatiller", x => x.Tarih);
                });

            migrationBuilder.CreateTable(
                name: "Tercihler",
                schema: "nobet",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PersonelId = table.Column<int>(type: "int", nullable: false),
                    Tarih = table.Column<DateOnly>(type: "date", nullable: false),
                    Tur = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Tercihler", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Cizelgeler",
                schema: "nobet",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    BirimId = table.Column<int>(type: "int", nullable: false),
                    Yil = table.Column<int>(type: "int", nullable: false),
                    Ay = table.Column<int>(type: "int", nullable: false),
                    Durum = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    OlusturmaZamani = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Olusturan = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    YayinZamani = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Yayinlayan = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    CozumJson = table.Column<string>(type: "nvarchar(max)", maxLength: -1, nullable: true),
                    SatirSurumu = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Cizelgeler", x => x.Id);
                    table.CheckConstraint("CK_Cizelge_Ay", "[Ay] BETWEEN 1 AND 12");
                    table.ForeignKey(
                        name: "FK_Cizelgeler_Birimler_BirimId",
                        column: x => x.BirimId,
                        principalSchema: "nobet",
                        principalTable: "Birimler",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Gereksinimler",
                schema: "nobet",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    BirimId = table.Column<int>(type: "int", nullable: false),
                    Tur = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    Unvan = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    HaftaIciAdet = table.Column<int>(type: "int", nullable: false),
                    HaftaSonuAdet = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Gereksinimler", x => x.Id);
                    table.CheckConstraint("CK_Gereksinim_Adet", "[HaftaIciAdet] BETWEEN 0 AND 10 AND [HaftaSonuAdet] BETWEEN 0 AND 10");
                    table.ForeignKey(
                        name: "FK_Gereksinimler_Birimler_BirimId",
                        column: x => x.BirimId,
                        principalSchema: "nobet",
                        principalTable: "Birimler",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Personeller",
                schema: "nobet",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    BirimId = table.Column<int>(type: "int", nullable: false),
                    AdSoyad = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Unvan = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    Kidem = table.Column<int>(type: "int", nullable: false),
                    YukKatsayisi = table.Column<decimal>(type: "decimal(6,2)", precision: 6, scale: 2, nullable: false),
                    Muaf = table.Column<bool>(type: "bit", nullable: false),
                    AylikEnFazla = table.Column<int>(type: "int", nullable: false),
                    Aktif = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Personeller", x => x.Id);
                    table.CheckConstraint("CK_Personel_Katsayi", "[YukKatsayisi] > 0 AND [YukKatsayisi] <= 1");
                    table.CheckConstraint("CK_Personel_Sinir", "[AylikEnFazla] BETWEEN 0 AND 15");
                    table.ForeignKey(
                        name: "FK_Personeller_Birimler_BirimId",
                        column: x => x.BirimId,
                        principalSchema: "nobet",
                        principalTable: "Birimler",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Atamalar",
                schema: "nobet",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CizelgeId = table.Column<int>(type: "int", nullable: false),
                    Tarih = table.Column<DateOnly>(type: "date", nullable: false),
                    SlotNo = table.Column<int>(type: "int", nullable: false),
                    Tur = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    Unvan = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    PersonelId = table.Column<int>(type: "int", nullable: true),
                    Kilitli = table.Column<bool>(type: "bit", nullable: false),
                    Puan = table.Column<decimal>(type: "decimal(6,2)", precision: 6, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Atamalar", x => x.Id);
                    table.CheckConstraint("CK_Atama_Puan", "[Puan] > 0");
                    table.ForeignKey(
                        name: "FK_Atamalar_Cizelgeler_CizelgeId",
                        column: x => x.CizelgeId,
                        principalSchema: "nobet",
                        principalTable: "Cizelgeler",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Atamalar_Personeller_PersonelId",
                        column: x => x.PersonelId,
                        principalSchema: "nobet",
                        principalTable: "Personeller",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Bakiyeler",
                schema: "nobet",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PersonelId = table.Column<int>(type: "int", nullable: false),
                    CizelgeId = table.Column<int>(type: "int", nullable: false),
                    Yil = table.Column<int>(type: "int", nullable: false),
                    Ay = table.Column<int>(type: "int", nullable: false),
                    HedefPuan = table.Column<decimal>(type: "decimal(6,2)", precision: 6, scale: 2, nullable: false),
                    GerceklesenPuan = table.Column<decimal>(type: "decimal(6,2)", precision: 6, scale: 2, nullable: false),
                    NobetSayisi = table.Column<int>(type: "int", nullable: false),
                    HaftaSonuSayisi = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Bakiyeler", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Bakiyeler_Cizelgeler_CizelgeId",
                        column: x => x.CizelgeId,
                        principalSchema: "nobet",
                        principalTable: "Cizelgeler",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Bakiyeler_Personeller_PersonelId",
                        column: x => x.PersonelId,
                        principalSchema: "nobet",
                        principalTable: "Personeller",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Izinler",
                schema: "nobet",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PersonelId = table.Column<int>(type: "int", nullable: false),
                    Baslangic = table.Column<DateOnly>(type: "date", nullable: false),
                    Bitis = table.Column<DateOnly>(type: "date", nullable: false),
                    Tur = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    Durum = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    Aciklama = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    KararVeren = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    RedNedeni = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    TalepZamani = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Izinler", x => x.Id);
                    table.CheckConstraint("CK_Izin_Tarih", "[Bitis] >= [Baslangic]");
                    table.ForeignKey(
                        name: "FK_Izinler_Personeller_PersonelId",
                        column: x => x.PersonelId,
                        principalSchema: "nobet",
                        principalTable: "Personeller",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Kullanici",
                schema: "guvenlik",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    KullaniciAdi = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    AdSoyad = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    SifreHash = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Rol = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    BirimId = table.Column<int>(type: "int", nullable: true),
                    PersonelId = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Kullanici", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Kullanici_Birimler_BirimId",
                        column: x => x.BirimId,
                        principalSchema: "nobet",
                        principalTable: "Birimler",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Kullanici_Personeller_PersonelId",
                        column: x => x.PersonelId,
                        principalSchema: "nobet",
                        principalTable: "Personeller",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Degisimler",
                schema: "nobet",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CizelgeId = table.Column<int>(type: "int", nullable: false),
                    TalepEdenId = table.Column<int>(type: "int", nullable: false),
                    KarsiTarafId = table.Column<int>(type: "int", nullable: false),
                    VerilenAtamaId = table.Column<int>(type: "int", nullable: false),
                    AlinanAtamaId = table.Column<int>(type: "int", nullable: true),
                    Durum = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    Aciklama = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    RedNedeni = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    KararVeren = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    TalepZamani = table.Column<DateTime>(type: "datetime2", nullable: false),
                    YanitZamani = table.Column<DateTime>(type: "datetime2", nullable: true),
                    KararZamani = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Degisimler", x => x.Id);
                    table.CheckConstraint("CK_Degisim_Taraf", "[TalepEdenId] <> [KarsiTarafId]");
                    table.ForeignKey(
                        name: "FK_Degisimler_Atamalar_AlinanAtamaId",
                        column: x => x.AlinanAtamaId,
                        principalSchema: "nobet",
                        principalTable: "Atamalar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Degisimler_Atamalar_VerilenAtamaId",
                        column: x => x.VerilenAtamaId,
                        principalSchema: "nobet",
                        principalTable: "Atamalar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Degisimler_Cizelgeler_CizelgeId",
                        column: x => x.CizelgeId,
                        principalSchema: "nobet",
                        principalTable: "Cizelgeler",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Degisimler_Personeller_KarsiTarafId",
                        column: x => x.KarsiTarafId,
                        principalSchema: "nobet",
                        principalTable: "Personeller",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Degisimler_Personeller_TalepEdenId",
                        column: x => x.TalepEdenId,
                        principalSchema: "nobet",
                        principalTable: "Personeller",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Atama_KisiTarih",
                schema: "nobet",
                table: "Atamalar",
                columns: new[] { "PersonelId", "Tarih" });

            migrationBuilder.CreateIndex(
                name: "UX_Atama_KisiGun",
                schema: "nobet",
                table: "Atamalar",
                columns: new[] { "CizelgeId", "Tarih", "PersonelId" },
                unique: true,
                filter: "[PersonelId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "UX_Atama_Slot",
                schema: "nobet",
                table: "Atamalar",
                columns: new[] { "CizelgeId", "Tarih", "SlotNo" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Bakiyeler_CizelgeId",
                schema: "nobet",
                table: "Bakiyeler",
                column: "CizelgeId");

            migrationBuilder.CreateIndex(
                name: "IX_Bakiyeler_PersonelId_CizelgeId",
                schema: "nobet",
                table: "Bakiyeler",
                columns: new[] { "PersonelId", "CizelgeId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Birimler_Kod",
                schema: "nobet",
                table: "Birimler",
                column: "Kod",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Cizelgeler_BirimId_Yil_Ay",
                schema: "nobet",
                table: "Cizelgeler",
                columns: new[] { "BirimId", "Yil", "Ay" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Degisimler_AlinanAtamaId",
                schema: "nobet",
                table: "Degisimler",
                column: "AlinanAtamaId");

            migrationBuilder.CreateIndex(
                name: "IX_Degisimler_CizelgeId",
                schema: "nobet",
                table: "Degisimler",
                column: "CizelgeId");

            migrationBuilder.CreateIndex(
                name: "IX_Degisimler_KarsiTarafId",
                schema: "nobet",
                table: "Degisimler",
                column: "KarsiTarafId");

            migrationBuilder.CreateIndex(
                name: "IX_Degisimler_TalepEdenId",
                schema: "nobet",
                table: "Degisimler",
                column: "TalepEdenId");

            migrationBuilder.CreateIndex(
                name: "UX_Degisim_AcikTalep",
                schema: "nobet",
                table: "Degisimler",
                column: "VerilenAtamaId",
                unique: true,
                filter: "[Durum] IN ('KarsiTarafBekliyor','SorumluBekliyor')");

            migrationBuilder.CreateIndex(
                name: "IX_Gereksinimler_BirimId_Tur_Unvan",
                schema: "nobet",
                table: "Gereksinimler",
                columns: new[] { "BirimId", "Tur", "Unvan" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Izinler_PersonelId_Baslangic",
                schema: "nobet",
                table: "Izinler",
                columns: new[] { "PersonelId", "Baslangic" });

            migrationBuilder.CreateIndex(
                name: "IX_Kullanici_BirimId",
                schema: "guvenlik",
                table: "Kullanici",
                column: "BirimId");

            migrationBuilder.CreateIndex(
                name: "IX_Kullanici_KullaniciAdi",
                schema: "guvenlik",
                table: "Kullanici",
                column: "KullaniciAdi",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Kullanici_PersonelId",
                schema: "guvenlik",
                table: "Kullanici",
                column: "PersonelId");

            migrationBuilder.CreateIndex(
                name: "IX_Personeller_BirimId_Unvan",
                schema: "nobet",
                table: "Personeller",
                columns: new[] { "BirimId", "Unvan" });

            migrationBuilder.CreateIndex(
                name: "IX_Tercihler_PersonelId_Tarih",
                schema: "nobet",
                table: "Tercihler",
                columns: new[] { "PersonelId", "Tarih" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Bakiyeler",
                schema: "nobet");

            migrationBuilder.DropTable(
                name: "Degisimler",
                schema: "nobet");

            migrationBuilder.DropTable(
                name: "Gereksinimler",
                schema: "nobet");

            migrationBuilder.DropTable(
                name: "Izinler",
                schema: "nobet");

            migrationBuilder.DropTable(
                name: "Kullanici",
                schema: "guvenlik");

            migrationBuilder.DropTable(
                name: "Tatiller",
                schema: "nobet");

            migrationBuilder.DropTable(
                name: "Tercihler",
                schema: "nobet");

            migrationBuilder.DropTable(
                name: "Atamalar",
                schema: "nobet");

            migrationBuilder.DropTable(
                name: "Cizelgeler",
                schema: "nobet");

            migrationBuilder.DropTable(
                name: "Personeller",
                schema: "nobet");

            migrationBuilder.DropTable(
                name: "Birimler",
                schema: "nobet");
        }
    }
}
