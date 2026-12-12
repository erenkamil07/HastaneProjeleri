using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MiniStok.Api.Veri.Migrations
{
    /// <inheritdoc />
    public partial class Ilk : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "stok");

            migrationBuilder.EnsureSchema(
                name: "guvenlik");

            migrationBuilder.CreateTable(
                name: "Depolar",
                schema: "stok",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Kod = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false),
                    Ad = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    Tur = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Depolar", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Malzemeler",
                schema: "stok",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Ad = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Gtin = table.Column<string>(type: "char(14)", unicode: false, fixedLength: true, maxLength: 14, nullable: false),
                    Tur = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Birim = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    BirimFiyat = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                    ItsTakipli = table.Column<bool>(type: "bit", nullable: false),
                    SogukZincir = table.Column<bool>(type: "bit", nullable: false),
                    KritikStok = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Malzemeler", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Kullanici",
                schema: "guvenlik",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    KullaniciAdi = table.Column<string>(type: "varchar(50)", unicode: false, maxLength: 50, nullable: false),
                    AdSoyad = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Rol = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false),
                    DepoId = table.Column<int>(type: "int", nullable: true),
                    SifreHash = table.Column<string>(type: "varchar(200)", unicode: false, maxLength: 200, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Kullanici", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Kullanici_Depolar_DepoId",
                        column: x => x.DepoId,
                        principalSchema: "stok",
                        principalTable: "Depolar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Partiler",
                schema: "stok",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MalzemeId = table.Column<int>(type: "int", nullable: false),
                    LotNo = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false),
                    Skt = table.Column<DateOnly>(type: "date", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Partiler", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Partiler_Malzemeler_MalzemeId",
                        column: x => x.MalzemeId,
                        principalSchema: "stok",
                        principalTable: "Malzemeler",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Talepler",
                schema: "stok",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ServisDepoId = table.Column<int>(type: "int", nullable: false),
                    MalzemeId = table.Column<int>(type: "int", nullable: false),
                    Miktar = table.Column<int>(type: "int", nullable: false),
                    KarsilananMiktar = table.Column<int>(type: "int", nullable: false),
                    Durum = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Zaman = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Isteyen = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    KarsilamaZamani = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Karsilayan = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    Not = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    SatirSurumu = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Talepler", x => x.Id);
                    table.CheckConstraint("CK_Talep_Miktar", "[Miktar] > 0 AND [KarsilananMiktar] BETWEEN 0 AND [Miktar]");
                    table.ForeignKey(
                        name: "FK_Talepler_Depolar_ServisDepoId",
                        column: x => x.ServisDepoId,
                        principalSchema: "stok",
                        principalTable: "Depolar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Talepler_Malzemeler_MalzemeId",
                        column: x => x.MalzemeId,
                        principalSchema: "stok",
                        principalTable: "Malzemeler",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "KarekodBirimleri",
                schema: "stok",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Gtin = table.Column<string>(type: "char(14)", unicode: false, fixedLength: true, maxLength: 14, nullable: false),
                    SeriNo = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false),
                    PartiId = table.Column<int>(type: "int", nullable: false),
                    Durum = table.Column<string>(type: "nvarchar(12)", maxLength: 12, nullable: false),
                    KabulZamani = table.Column<DateTime>(type: "datetime2", nullable: false),
                    KullanimZamani = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_KarekodBirimleri", x => x.Id);
                    table.ForeignKey(
                        name: "FK_KarekodBirimleri_Partiler_PartiId",
                        column: x => x.PartiId,
                        principalSchema: "stok",
                        principalTable: "Partiler",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Stoklar",
                schema: "stok",
                columns: table => new
                {
                    DepoId = table.Column<int>(type: "int", nullable: false),
                    PartiId = table.Column<int>(type: "int", nullable: false),
                    Miktar = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Stoklar", x => new { x.DepoId, x.PartiId });
                    table.CheckConstraint("CK_Stok_MiktarNegatifOlamaz", "[Miktar] >= 0");
                    table.ForeignKey(
                        name: "FK_Stoklar_Depolar_DepoId",
                        column: x => x.DepoId,
                        principalSchema: "stok",
                        principalTable: "Depolar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Stoklar_Partiler_PartiId",
                        column: x => x.PartiId,
                        principalSchema: "stok",
                        principalTable: "Partiler",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Hareketler",
                schema: "stok",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Zaman = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Tur = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    PartiId = table.Column<int>(type: "int", nullable: false),
                    KaynakDepoId = table.Column<int>(type: "int", nullable: true),
                    HedefDepoId = table.Column<int>(type: "int", nullable: true),
                    Miktar = table.Column<int>(type: "int", nullable: false),
                    Kullanici = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    BelgeNo = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    HastaProtokol = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    Aciklama = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    FefoIhlali = table.Column<bool>(type: "bit", nullable: false),
                    TalepId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Hareketler", x => x.Id);
                    table.CheckConstraint("CK_Hareket_MiktarPozitif", "[Miktar] > 0");
                    table.ForeignKey(
                        name: "FK_Hareketler_Depolar_HedefDepoId",
                        column: x => x.HedefDepoId,
                        principalSchema: "stok",
                        principalTable: "Depolar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Hareketler_Depolar_KaynakDepoId",
                        column: x => x.KaynakDepoId,
                        principalSchema: "stok",
                        principalTable: "Depolar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Hareketler_Partiler_PartiId",
                        column: x => x.PartiId,
                        principalSchema: "stok",
                        principalTable: "Partiler",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Hareketler_Talepler_TalepId",
                        column: x => x.TalepId,
                        principalSchema: "stok",
                        principalTable: "Talepler",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Depolar_Kod",
                schema: "stok",
                table: "Depolar",
                column: "Kod",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Hareketler_HedefDepoId",
                schema: "stok",
                table: "Hareketler",
                column: "HedefDepoId");

            migrationBuilder.CreateIndex(
                name: "IX_Hareketler_KaynakDepoId",
                schema: "stok",
                table: "Hareketler",
                column: "KaynakDepoId");

            migrationBuilder.CreateIndex(
                name: "IX_Hareketler_PartiId",
                schema: "stok",
                table: "Hareketler",
                column: "PartiId");

            migrationBuilder.CreateIndex(
                name: "IX_Hareketler_TalepId",
                schema: "stok",
                table: "Hareketler",
                column: "TalepId");

            migrationBuilder.CreateIndex(
                name: "IX_Hareketler_Tur_KaynakDepoId_Zaman",
                schema: "stok",
                table: "Hareketler",
                columns: new[] { "Tur", "KaynakDepoId", "Zaman" })
                .Annotation("SqlServer:Include", new[] { "PartiId", "Miktar" });

            migrationBuilder.CreateIndex(
                name: "IX_Hareketler_Zaman",
                schema: "stok",
                table: "Hareketler",
                column: "Zaman");

            migrationBuilder.CreateIndex(
                name: "IX_KarekodBirimleri_Gtin_SeriNo",
                schema: "stok",
                table: "KarekodBirimleri",
                columns: new[] { "Gtin", "SeriNo" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_KarekodBirimleri_PartiId",
                schema: "stok",
                table: "KarekodBirimleri",
                column: "PartiId");

            migrationBuilder.CreateIndex(
                name: "IX_Kullanici_DepoId",
                schema: "guvenlik",
                table: "Kullanici",
                column: "DepoId");

            migrationBuilder.CreateIndex(
                name: "IX_Kullanici_KullaniciAdi",
                schema: "guvenlik",
                table: "Kullanici",
                column: "KullaniciAdi",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Malzemeler_Gtin",
                schema: "stok",
                table: "Malzemeler",
                column: "Gtin",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Partiler_MalzemeId_LotNo",
                schema: "stok",
                table: "Partiler",
                columns: new[] { "MalzemeId", "LotNo" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Partiler_Skt",
                schema: "stok",
                table: "Partiler",
                column: "Skt");

            migrationBuilder.CreateIndex(
                name: "IX_Stoklar_PartiId",
                schema: "stok",
                table: "Stoklar",
                column: "PartiId");

            migrationBuilder.CreateIndex(
                name: "IX_Talepler_Durum_Zaman",
                schema: "stok",
                table: "Talepler",
                columns: new[] { "Durum", "Zaman" });

            migrationBuilder.CreateIndex(
                name: "IX_Talepler_MalzemeId",
                schema: "stok",
                table: "Talepler",
                column: "MalzemeId");

            migrationBuilder.CreateIndex(
                name: "IX_Talepler_ServisDepoId",
                schema: "stok",
                table: "Talepler",
                column: "ServisDepoId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Hareketler",
                schema: "stok");

            migrationBuilder.DropTable(
                name: "KarekodBirimleri",
                schema: "stok");

            migrationBuilder.DropTable(
                name: "Kullanici",
                schema: "guvenlik");

            migrationBuilder.DropTable(
                name: "Stoklar",
                schema: "stok");

            migrationBuilder.DropTable(
                name: "Talepler",
                schema: "stok");

            migrationBuilder.DropTable(
                name: "Partiler",
                schema: "stok");

            migrationBuilder.DropTable(
                name: "Depolar",
                schema: "stok");

            migrationBuilder.DropTable(
                name: "Malzemeler",
                schema: "stok");
        }
    }
}
