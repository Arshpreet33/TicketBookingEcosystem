using System.Data;
using System.Data.Common;
using Microsoft.Data.SqlClient;
using Npgsql;
using NpgsqlTypes;
using NUlid;

if (args.Length == 2 && args[0] == "beta" &&
    (args[1] == "--backfill-public-ids" || args[1] == "--backfill-catalog-public-ids"))
{
    var backfillConnectionString = Environment.GetEnvironmentVariable("THEATRE_SEED_CONNECTION");
    if (string.IsNullOrWhiteSpace(backfillConnectionString))
        throw new InvalidOperationException("Set THEATRE_SEED_CONNECTION to the Beta database connection string.");
    await using var backfillConnection = new SqlConnection(backfillConnectionString);
    await backfillConnection.OpenAsync();
    await BetaPublicIdBackfill.RunAsync(backfillConnection, args[1] == "--backfill-catalog-public-ids");
    return;
}

if ((args.Length != 2 && args.Length != 4) || (args[0] != "alpha" && args[0] != "beta") ||
    !DateOnly.TryParseExact(args[1], "yyyy-MM-dd", out var asOf))
    throw new ArgumentException("Usage: TheatreDataSeeder <alpha|beta> <as-of yyyy-MM-dd> [<start yyyy-MM-dd> <end yyyy-MM-dd>], or TheatreDataSeeder beta <--backfill-public-ids|--backfill-catalog-public-ids>. Set THEATRE_SEED_CONNECTION.");
var firstDay = asOf.AddYears(-5);
var lastDay = asOf.AddDays(30);
if (args.Length == 4 && (!DateOnly.TryParseExact(args[2], "yyyy-MM-dd", out firstDay) ||
                         !DateOnly.TryParseExact(args[3], "yyyy-MM-dd", out lastDay) || firstDay > lastDay))
    throw new ArgumentException("Specify valid start and end dates in yyyy-MM-dd order.");

var connectionString = Environment.GetEnvironmentVariable("THEATRE_SEED_CONNECTION");
if (string.IsNullOrWhiteSpace(connectionString))
    throw new InvalidOperationException("Set THEATRE_SEED_CONNECTION to the target database connection string.");

var alpha = args[0] == "alpha";
await using DbConnection connection = alpha ? new NpgsqlConnection(connectionString) : new SqlConnection(connectionString);
await connection.OpenAsync();
var seeder = new Seeder(connection, alpha);
await seeder.RunAsync(firstDay, lastDay);

internal sealed class Seeder(DbConnection connection, bool alpha)
{
    private const int Screens = 200;
    private const int Movies = 2000;
    private const int SharedMovies = 1900;
    private const string Marker = "TheatreSeedDates";
    private readonly string showTable = alpha ? "Showtimes" : "Screenings";
    private string Q(string value) => alpha ? $"\"{value}\"" : $"[{value}]";

    public async Task RunAsync(DateOnly firstDay, DateOnly lastDay)
    {
        var exists = Convert.ToInt32(await ScalarAsync(alpha
            ? "SELECT COUNT(*) FROM information_schema.tables WHERE table_schema = current_schema() AND table_name = 'TheatreSeedDates'"
            : "SELECT COUNT(*) FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_SCHEMA = 'dbo' AND TABLE_NAME = 'TheatreSeedDates'")) > 0;
        if (!exists) await InitializeAsync();
        var timeZoneId = alpha
            ? await ScalarAsync($"SELECT {Q("TimeZoneId")} FROM {Q("Theatres")} WHERE {Q("Id")} = 1") as string
            : "America/Edmonton";
        if (string.IsNullOrWhiteSpace(timeZoneId))
            throw new InvalidOperationException("The seeded theatre must have a configured time zone.");
        var zone = TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);

        var completed = new HashSet<DateOnly>();
        await using (var command = connection.CreateCommand())
        {
            command.CommandText = $"SELECT {Q("SeedDate")} FROM {Q(Marker)}";
            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync()) completed.Add(DateOnly.FromDateTime(reader.GetDateTime(0)));
        }

        var done = 0;
        for (var date = firstDay; date <= lastDay; date = date.AddDays(1))
        {
            if (completed.Contains(date)) continue;
            await SeedDayAsync(date, zone);
            if (++done % 30 == 0) Console.WriteLine($"{(alpha ? "Alpha" : "Beta")}: seeded {date:yyyy-MM-dd}; {done} days added.");
        }
        Console.WriteLine($"{(alpha ? "Alpha" : "Beta")}: seed complete for {firstDay:yyyy-MM-dd} through {lastDay:yyyy-MM-dd}; {done} days added.");
    }

    private async Task InitializeAsync()
    {
        foreach (var table in new[] { "Theatres", "Screens", "Seats", "Movies", showTable, alpha ? "Bookings" : "TicketOrders" })
            if (Convert.ToInt64(await ScalarAsync($"SELECT COUNT(*) FROM {Q(table)}")) != 0)
                throw new InvalidOperationException($"Expected an empty migrated database; {table} contains data. No data was deleted.");

        await using var transaction = await connection.BeginTransactionAsync();
        var dateType = alpha ? "date" : "date";
        await ExecuteAsync($"CREATE TABLE {Q(Marker)} ({Q("SeedDate")} {dateType} NOT NULL PRIMARY KEY)", transaction);
        var now = new DateTimeOffset(2000, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var theatre = Table(("Id", typeof(int)), ("PublicId", alpha ? typeof(Guid) : typeof(string)),
            ("Name", typeof(string)), ("TimeZoneId", typeof(string)),
            ("Address", typeof(string)), ("City", typeof(string)));
        theatre.Rows.Add(1, NewPublicId(), alpha ? "Theatre Alpha" : "Theatre Beta", "America/Edmonton",
            alpha ? "100 Fictional Avenue" : "200 Fictional Avenue", "Edmonton");
        AddMetadata(theatre, now, "Active");
        await InsertAsync("Theatres", theatre, transaction);

        var screens = Table(("Id", typeof(int)), ("TheatreId", typeof(int)), ("Name", typeof(string)), ("Format", typeof(string)));
        screens.Columns.Add("PublicId", alpha ? typeof(Guid) : typeof(string));
        for (var i = 1; i <= Screens; i++)
        {
            var screen = screens.Rows.Add(i, 1, $"Screen {i}", i % 10 == 0 ? "Large Format" : "Standard");
            screen["PublicId"] = NewPublicId();
        }
        AddMetadata(screens, now, "Active");
        await InsertAsync("Screens", screens, transaction);

        var seats = Table(("Id", typeof(int)), ("PublicId", alpha ? typeof(Guid) : typeof(string)),
            ("ScreenId", typeof(int)), ("Label", typeof(string)), ("Row", typeof(string)),
            ("Number", typeof(int)), ("Category", typeof(string)), ("IsAccessible", typeof(bool)));
        var seatId = 0;
        for (var screen = 1; screen <= Screens; screen++)
            for (var row = 0; row < 5; row++)
                for (var number = 1; number <= 10; number++)
                {
                    var label = ((char)('A' + row)).ToString();
                    seats.Rows.Add(++seatId, NewPublicId(), screen, $"{label}{number}", label, number,
                        row == 4 ? "Premium" : "Standard", row == 0 && number <= 2);
                }
        AddMetadata(seats, now, "Active");
        await InsertAsync("Seats", seats, transaction);

        var movies = Table(("Id", typeof(int)), ("Title", typeof(string)), ("RuntimeMinutes", typeof(int)),
            ("Info", typeof(string)), ("Genre", typeof(string)), ("Language", typeof(string)),
            ("ReleaseDate", typeof(DateTime)), ("Rating", typeof(string)));
        movies.Columns.Add("PublicId", alpha ? typeof(Guid) : typeof(string));
        for (var index = 0; index < Movies; index++)
        {
            var globalId = index < SharedMovies || alpha ? index : index + 100;
            var title = index switch
            {
                0 => "The Last Lantern", 1 => "River Run", 2 => "Beyond the Pines",
                3 => "Night Signal", 4 => "Paper Skies", _ => $"Fictional Movie {globalId + 1:D4}"
            };
            var movie = movies.Rows.Add(index + 1, title, Runtime(index),
                $"A fictional story created for theatre data experiments (movie {globalId + 1}).",
                new[] { "Drama", "Comedy", "Adventure", "Documentary", "Animation" }[globalId % 5],
                globalId % 7 == 0 ? "French" : "English", new DateTime(2010 + globalId % 10, globalId % 12 + 1, globalId % 28 + 1),
                new[] { "G", "PG", "14A" }[globalId % 3]);
            movie["PublicId"] = NewPublicId();
        }
        AddMetadata(movies, now, "Active");
        await InsertAsync("Movies", movies, transaction);
        if (alpha)
            foreach (var table in new[] { "Theatres", "Screens", "Seats", "Movies" })
                await ExecuteAsync($"SELECT setval(pg_get_serial_sequence('\"{table}\"', 'Id'), (SELECT MAX(\"Id\") FROM \"{table}\"))", transaction);
        await transaction.CommitAsync();
    }

    private async Task SeedDayAsync(DateOnly date, TimeZoneInfo zone)
    {
        var table = Table(("PublicId", alpha ? typeof(Guid) : typeof(string)),
            ("ScreenId", typeof(int)), ("MovieId", typeof(int)), ("StartsAtUtc", typeof(DateTimeOffset)),
            ("EndsAtUtc", typeof(DateTimeOffset)), ("Price", typeof(decimal)), ("Currency", typeof(string)));
        for (var screen = 1; screen <= Screens; screen++)
        {
            var local = date.ToDateTime(new TimeOnly(8, 0), DateTimeKind.Unspecified);
            for (var slot = 0; slot < 10; slot++)
            {
                var hash = (date.DayNumber * 137L + screen * 101L + slot * 47L + (alpha ? 0 : 59)) & long.MaxValue;
                var index = slot % 3 == 0 ? (int)(hash % 500) : 500 + (int)(hash % 1500);
                var duration = Runtime(index);
                var start = new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(local, zone));
                var end = start.AddMinutes(duration);
                if (TimeOnly.FromDateTime(local.AddMinutes(duration + 15)) > new TimeOnly(23, 0) ||
                    local.AddMinutes(duration + 15).Date != local.Date)
                    throw new InvalidOperationException("Generated screening exceeds operating hours.");
                table.Rows.Add(NewPublicId(), screen, index + 1, start, end, 12m + (slot % 3) * 2m, "CAD");
                local = local.AddMinutes(duration + 15);
            }
        }
        AddMetadata(table, new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(date.AddDays(-30).ToDateTime(new TimeOnly(8, 0)), zone)), "Scheduled");
        var now = DateTimeOffset.UtcNow;
        foreach (DataRow row in table.Rows)
            if ((DateTimeOffset)row["EndsAtUtc"] < now) row["Status"] = "Completed";
        await using var transaction = await connection.BeginTransactionAsync();
        await InsertAsync(showTable, table, transaction);
        await using (var command = connection.CreateCommand())
        {
            command.Transaction = transaction;
            command.CommandText = $"INSERT INTO {Q(Marker)} ({Q("SeedDate")}) VALUES (@date)";
            var parameter = command.CreateParameter();
            parameter.ParameterName = "@date";
            parameter.Value = date.ToDateTime(TimeOnly.MinValue);
            parameter.DbType = DbType.Date;
            command.Parameters.Add(parameter);
            await command.ExecuteNonQueryAsync();
        }
        await transaction.CommitAsync();
    }

    private static int Runtime(int index) => index switch
    {
        0 => 90, 1 => 100, 2 => 110, 3 => 120, 4 => 105,
        < 500 => new[] { 90, 100, 110, 120 }[index % 4],
        _ => new[] { 20, 25, 30, 35 }[index % 4]
    };

    private object NewPublicId() => alpha ? Guid.CreateVersion7() : Ulid.NewUlid().ToString();

    private static DataTable Table(params (string Name, Type Type)[] columns)
    {
        var table = new DataTable();
        foreach (var (name, type) in columns) table.Columns.Add(name, type);
        return table;
    }

    private static void AddMetadata(DataTable table, DateTimeOffset created, string status)
    {
        table.Columns.Add("Status", typeof(string));
        table.Columns.Add("IsActive", typeof(bool));
        table.Columns.Add("IsDeleted", typeof(bool));
        table.Columns.Add("DateCreatedUtc", typeof(DateTimeOffset));
        table.Columns.Add("DateUpdatedUtc", typeof(DateTimeOffset));
        foreach (DataRow row in table.Rows)
        {
            row["Status"] = status;
            row["IsActive"] = true;
            row["IsDeleted"] = false;
            row["DateCreatedUtc"] = created;
            row["DateUpdatedUtc"] = DBNull.Value;
        }
    }

    private async Task InsertAsync(string name, DataTable table, DbTransaction transaction)
    {
        if (connection is SqlConnection sql)
        {
            using var bulk = new SqlBulkCopy(sql, SqlBulkCopyOptions.KeepIdentity | SqlBulkCopyOptions.CheckConstraints, (SqlTransaction)transaction)
            {
                DestinationTableName = $"[dbo].{Q(name)}",
                BatchSize = 2000,
                BulkCopyTimeout = 300
            };
            foreach (DataColumn column in table.Columns) bulk.ColumnMappings.Add(column.ColumnName, column.ColumnName);
            await bulk.WriteToServerAsync(table);
            return;
        }
        var pg = (NpgsqlConnection)connection;
        var columns = string.Join(", ", table.Columns.Cast<DataColumn>().Select(c => Q(c.ColumnName)));
        await using var importer = await pg.BeginBinaryImportAsync($"COPY {Q(name)} ({columns}) FROM STDIN (FORMAT BINARY)");
        foreach (DataRow row in table.Rows)
        {
            await importer.StartRowAsync();
            foreach (DataColumn column in table.Columns)
            {
                var value = row[column];
                if (value == DBNull.Value) { await importer.WriteNullAsync(); continue; }
                if (column.DataType == typeof(int)) await importer.WriteAsync((int)value, NpgsqlDbType.Integer);
                else if (column.DataType == typeof(Guid)) await importer.WriteAsync((Guid)value, NpgsqlDbType.Uuid);
                else if (column.DataType == typeof(bool)) await importer.WriteAsync((bool)value, NpgsqlDbType.Boolean);
                else if (column.DataType == typeof(decimal)) await importer.WriteAsync((decimal)value, NpgsqlDbType.Numeric);
                else if (column.DataType == typeof(DateTimeOffset)) await importer.WriteAsync((DateTimeOffset)value, NpgsqlDbType.TimestampTz);
                else if (column.DataType == typeof(DateTime)) await importer.WriteAsync(DateOnly.FromDateTime((DateTime)value), NpgsqlDbType.Date);
                else await importer.WriteAsync((string)value, NpgsqlDbType.Text);
            }
        }

        await importer.CompleteAsync();
    }

    private async Task<object?> ScalarAsync(string sql)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        return await command.ExecuteScalarAsync();
    }

    private async Task ExecuteAsync(string sql, DbTransaction transaction)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        await command.ExecuteNonQueryAsync();
    }
}
