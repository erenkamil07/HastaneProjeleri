using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MiniRandevu.Api.Veri.Migrations
{
    /// <inheritdoc />
    public partial class Ilk : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "randevu");

            migrationBuilder.EnsureSchema(
                name: "guvenlik");

            migrationBuilder.CreateTable(
                name: "Hastalar",
                schema: "randevu",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ProtokolNo = table.Column<string>(type: "nvarchar(12)", maxLength: 12, nullable: false),
                    AdSoyad = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    DogumTarihi = table.Column<DateOnly>(type: "date", nullable: false),
                    Cinsiyet = table.Column<string>(type: "char(1)", nullable: false),
                    Ilce = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    MesafeKm = table.Column<double>(type: "float", nullable: false),
                    Telefon = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    SimEgilim = table.Column<double>(type: "float", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Hastalar", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Kullanici",
                schema: "guvenlik",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    KullaniciAdi = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    AdSoyad = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    Rol = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    SifreHash = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    PoliklinikId = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Kullanici", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ModelSurumleri",
                schema: "randevu",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Ad = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    EgitimZamani = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Egiten = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    VeriBaslangic = table.Column<DateOnly>(type: "date", nullable: false),
                    TestBaslangic = table.Column<DateOnly>(type: "date", nullable: false),
                    VeriBitis = table.Column<DateOnly>(type: "date", nullable: false),
                    EgitimOrnek = table.Column<int>(type: "int", nullable: false),
                    TestOrnek = table.Column<int>(type: "int", nullable: false),
                    TabanOran = table.Column<double>(type: "float", nullable: false),
                    Auc = table.Column<double>(type: "float", nullable: false),
                    Brier = table.Column<double>(type: "float", nullable: false),
                    TabanBrier = table.Column<double>(type: "float", nullable: false),
                    LogLoss = table.Column<double>(type: "float", nullable: false),
                    Aktif = table.Column<bool>(type: "bit", nullable: false),
                    ParametreJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    DegerlendirmeJson = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ModelSurumleri", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Poliklinikler",
                schema: "randevu",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Kod = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: false),
                    Ad = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Poliklinikler", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Doktorlar",
                schema: "randevu",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    AdSoyad = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    PoliklinikId = table.Column<int>(type: "int", nullable: false),
                    SlotDakika = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Doktorlar", x => x.Id);
                    table.CheckConstraint("CK_Doktor_Slot", "SlotDakika IN (10, 15, 20, 30)");
                    table.ForeignKey(
                        name: "FK_Doktorlar_Poliklinikler_PoliklinikId",
                        column: x => x.PoliklinikId,
                        principalSchema: "randevu",
                        principalTable: "Poliklinikler",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Randevular",
                schema: "randevu",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    HastaId = table.Column<int>(type: "int", nullable: false),
                    DoktorId = table.Column<int>(type: "int", nullable: false),
                    Zaman = table.Column<DateTime>(type: "datetime2", nullable: false),
                    OlusturmaZamani = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Kanal = table.Column<string>(type: "nvarchar(12)", maxLength: 12, nullable: false),
                    IlkMuayene = table.Column<bool>(type: "bit", nullable: false),
                    Durum = table.Column<string>(type: "nvarchar(12)", maxLength: 12, nullable: false),
                    DurumZamani = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DurumKullanici = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                    IptalNedeni = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    RiskSkoru = table.Column<double>(type: "float", nullable: true),
                    ModelSurumuId = table.Column<int>(type: "int", nullable: true),
                    SkorZamani = table.Column<DateTime>(type: "datetime2", nullable: true),
                    SatirSurumu = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Randevular", x => x.Id);
                    table.CheckConstraint("CK_Randevu_Olusturma", "OlusturmaZamani <= Zaman");
                    table.CheckConstraint("CK_Randevu_Risk", "RiskSkoru IS NULL OR (RiskSkoru >= 0 AND RiskSkoru <= 1)");
                    table.ForeignKey(
                        name: "FK_Randevular_Doktorlar_DoktorId",
                        column: x => x.DoktorId,
                        principalSchema: "randevu",
                        principalTable: "Doktorlar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Randevular_Hastalar_HastaId",
                        column: x => x.HastaId,
                        principalSchema: "randevu",
                        principalTable: "Hastalar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Randevular_ModelSurumleri_ModelSurumuId",
                        column: x => x.ModelSurumuId,
                        principalSchema: "randevu",
                        principalTable: "ModelSurumleri",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "Hatirlatmalar",
                schema: "randevu",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    RandevuId = table.Column<int>(type: "int", nullable: false),
                    Tur = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: false),
                    Sonuc = table.Column<string>(type: "nvarchar(12)", maxLength: 12, nullable: false),
                    Zaman = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Kullanici = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Not = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Hatirlatmalar", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Hatirlatmalar_Randevular_RandevuId",
                        column: x => x.RandevuId,
                        principalSchema: "randevu",
                        principalTable: "Randevular",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Doktorlar_PoliklinikId",
                schema: "randevu",
                table: "Doktorlar",
                column: "PoliklinikId");

            migrationBuilder.CreateIndex(
                name: "IX_Hastalar_AdSoyad",
                schema: "randevu",
                table: "Hastalar",
                column: "AdSoyad");

            migrationBuilder.CreateIndex(
                name: "IX_Hastalar_ProtokolNo",
                schema: "randevu",
                table: "Hastalar",
                column: "ProtokolNo",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Hatirlatmalar_RandevuId",
                schema: "randevu",
                table: "Hatirlatmalar",
                column: "RandevuId");

            migrationBuilder.CreateIndex(
                name: "IX_Kullanici_KullaniciAdi",
                schema: "guvenlik",
                table: "Kullanici",
                column: "KullaniciAdi",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ModelSurumleri_Aktif",
                schema: "randevu",
                table: "ModelSurumleri",
                column: "Aktif",
                unique: true,
                filter: "[Aktif] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_Poliklinikler_Kod",
                schema: "randevu",
                table: "Poliklinikler",
                column: "Kod",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Randevu_DoktorZaman",
                schema: "randevu",
                table: "Randevular",
                columns: new[] { "DoktorId", "Zaman" });

            migrationBuilder.CreateIndex(
                name: "IX_Randevular_Durum_Zaman",
                schema: "randevu",
                table: "Randevular",
                columns: new[] { "Durum", "Zaman" });

            migrationBuilder.CreateIndex(
                name: "IX_Randevular_HastaId_Zaman",
                schema: "randevu",
                table: "Randevular",
                columns: new[] { "HastaId", "Zaman" });

            migrationBuilder.CreateIndex(
                name: "IX_Randevular_ModelSurumuId",
                schema: "randevu",
                table: "Randevular",
                column: "ModelSurumuId");

            migrationBuilder.CreateIndex(
                name: "UX_Randevu_Slot",
                schema: "randevu",
                table: "Randevular",
                columns: new[] { "DoktorId", "Zaman" },
                unique: true,
                filter: "[Kanal] <> 'Ek' AND [Durum] <> 'IptalHasta' AND [Durum] <> 'IptalKurum'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Hatirlatmalar",
                schema: "randevu");

            migrationBuilder.DropTable(
                name: "Kullanici",
                schema: "guvenlik");

            migrationBuilder.DropTable(
                name: "Randevular",
                schema: "randevu");

            migrationBuilder.DropTable(
                name: "Doktorlar",
                schema: "randevu");

            migrationBuilder.DropTable(
                name: "Hastalar",
                schema: "randevu");

            migrationBuilder.DropTable(
                name: "ModelSurumleri",
                schema: "randevu");

            migrationBuilder.DropTable(
                name: "Poliklinikler",
                schema: "randevu");
        }
    }
}
