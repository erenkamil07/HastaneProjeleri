using Dapper;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace MiniHBYS.Api.Veri;

public static class Sira
{
    /// <summary>
    /// Protokol numarası: yyyyMMdd + SQL Server SEQUENCE'tan 6 haneli sıra.
    /// NEXT VALUE FOR alt sorguda kullanılamadığı için (hata 11719) EF yerine doğrudan çalıştırılır.
    /// </summary>
    public static async Task<string> ProtokolNoAsync(HbysDbContext db, DateTime tarih, CancellationToken ct = default)
    {
        var baglanti = db.Database.GetDbConnection();
        var sira = await baglanti.ExecuteScalarAsync<long>(new CommandDefinition(
            "SELECT NEXT VALUE FOR hbys.ProtokolSirasi",
            transaction: db.Database.CurrentTransaction?.GetDbTransaction(),
            cancellationToken: ct));
        return $"{tarih:yyyyMMdd}{sira:D6}";
    }
}
