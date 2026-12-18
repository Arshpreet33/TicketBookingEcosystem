using System.Data;
using Microsoft.Data.SqlClient;
using NUlid;

internal static class BetaPublicIdBackfill
{
    private const int BatchSize = 2000;
    private static readonly (string Table, string TimestampColumn)[] Targets =
    [
        ("Theatres", "DateCreatedUtc"),
        ("Seats", "DateCreatedUtc"),
        ("Screenings", "StartsAtUtc"),
        ("TicketOrders", "CreatedAtUtc")
    ];
    private static readonly (string Table, string TimestampColumn)[] CatalogTargets =
    [
        ("Movies", "DateCreatedUtc"),
        ("Screens", "DateCreatedUtc")
    ];

    public static async Task RunAsync(SqlConnection connection, bool catalogOnly)
    {
        await using (var lockCommand = connection.CreateCommand())
        {
            lockCommand.CommandText = """
                DECLARE @result int;
                EXEC @result = sp_getapplock
                    @Resource = N'TheatreBetaPublicIdBackfill',
                    @LockMode = N'Exclusive',
                    @LockOwner = N'Session',
                    @LockTimeout = 0;
                SELECT @result;
                """;
            if (Convert.ToInt32(await lockCommand.ExecuteScalarAsync()) < 0)
                throw new InvalidOperationException("Another Beta public-ID backfill is already running.");
        }

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = "CREATE TABLE #PublicIdBackfill (Id int NOT NULL PRIMARY KEY, PublicId varchar(26) NOT NULL)";
            await command.ExecuteNonQueryAsync();
        }

        foreach (var (tableName, timestampColumn) in catalogOnly ? CatalogTargets : Targets)
        {
            var total = 0;
            while (true)
            {
                var batch = await ReadBatchAsync(connection, tableName, timestampColumn);
                if (batch.Rows.Count == 0) break;

                await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync();
                await using (var clear = connection.CreateCommand())
                {
                    clear.Transaction = transaction;
                    clear.CommandText = "TRUNCATE TABLE #PublicIdBackfill";
                    await clear.ExecuteNonQueryAsync();
                }

                using (var bulk = new SqlBulkCopy(connection, SqlBulkCopyOptions.TableLock, transaction)
                {
                    DestinationTableName = "#PublicIdBackfill",
                    BatchSize = BatchSize
                })
                {
                    bulk.ColumnMappings.Add("Id", "Id");
                    bulk.ColumnMappings.Add("PublicId", "PublicId");
                    await bulk.WriteToServerAsync(batch);
                }

                await using (var update = connection.CreateCommand())
                {
                    update.Transaction = transaction;
                    update.CommandText = $"UPDATE target SET PublicId = batch.PublicId FROM dbo.[{tableName}] AS target INNER JOIN #PublicIdBackfill AS batch ON target.Id = batch.Id WHERE target.PublicId IS NULL";
                    await update.ExecuteNonQueryAsync();
                }

                await transaction.CommitAsync();
                total += batch.Rows.Count;
                if (total % 100000 == 0)
                    Console.WriteLine($"Beta: backfilled {total} {tableName} public IDs.");
            }
            Console.WriteLine($"Beta: backfilled {total} {tableName} public IDs.");
        }
    }

    private static async Task<DataTable> ReadBatchAsync(SqlConnection connection, string tableName, string timestampColumn)
    {
        var table = new DataTable();
        table.Columns.Add("Id", typeof(int));
        table.Columns.Add("PublicId", typeof(string));
        await using var command = connection.CreateCommand();
        command.CommandText = $"SELECT TOP ({BatchSize}) Id, [{timestampColumn}] FROM dbo.[{tableName}] WHERE PublicId IS NULL ORDER BY Id";
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            var createdAt = reader.GetFieldValue<DateTimeOffset>(1);
            if (createdAt < DateTimeOffset.UnixEpoch) createdAt = DateTimeOffset.UtcNow;
            table.Rows.Add(reader.GetInt32(0), Ulid.NewUlid(createdAt).ToString());
        }
        return table;
    }
}
