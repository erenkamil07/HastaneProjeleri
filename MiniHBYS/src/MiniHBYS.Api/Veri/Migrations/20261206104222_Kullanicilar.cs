using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MiniHBYS.Api.Veri.Migrations
{
    /// <inheritdoc />
    public partial class Kullanicilar : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "guvenlik");

            migrationBuilder.CreateTable(
                name: "Kullanici",
                schema: "guvenlik",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    KullaniciAdi = table.Column<string>(type: "varchar(50)", unicode: false, maxLength: 50, nullable: false),
                    AdSoyad = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    SifreHash = table.Column<string>(type: "varchar(200)", unicode: false, maxLength: 200, nullable: false),
                    Rol = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false),
                    HekimId = table.Column<int>(type: "int", nullable: true),
                    Aktif = table.Column<bool>(type: "bit", nullable: false),
                    HataliGirisSayisi = table.Column<int>(type: "int", nullable: false),
                    KilitBitis = table.Column<DateTime>(type: "datetime2", nullable: true),
                    SonGiris = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Kullanici", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Kullanici_Hekim_HekimId",
                        column: x => x.HekimId,
                        principalSchema: "ref",
                        principalTable: "Hekim",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Kullanici_HekimId",
                schema: "guvenlik",
                table: "Kullanici",
                column: "HekimId");

            migrationBuilder.CreateIndex(
                name: "IX_Kullanici_KullaniciAdi",
                schema: "guvenlik",
                table: "Kullanici",
                column: "KullaniciAdi",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Kullanici",
                schema: "guvenlik");
        }
    }
}
