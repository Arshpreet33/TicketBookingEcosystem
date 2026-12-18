# Theatre data seeder

Generates fictional data directly into an **empty, migrated** Alpha or Beta database. It creates 200 screens with 50 seats each, 2,000 movies, and 2,000 showtimes per local day. The two catalogues share 1,900 films and have 100 exclusives each. Shows run from 8 AM to 11 PM local time with at least 15 minutes between shows on a screen. Alpha uses the seeded theatre's configured time zone; Beta uses Alberta time. New seeded theatres use Alberta time.

The default range is the five calendar years before the supplied Alberta-local date through 30 days after it, inclusive. For example, `2026-12-15` yields 1,857 days and 3,714,000 showtimes **per database**. Historical showtime status is recorded as `Completed` at seeding time; this tool does not update status later.

The generator loads bounded daily batches and commits a checkpoint for each date. Rerunning the same range resumes completed dates without duplicates. It refuses to initialize against a non-empty database and never deletes existing data. The separate `TheatreSeedDates` table contains its checkpoints.

## Run

Apply the relevant API's EF migrations to an empty database first. Set `THEATRE_SEED_CONNECTION` in the current process to its connection string; don't commit it or share it. Then from the repository root:

```powershell
dotnet run --project .\tools\TheatreDataSeeder -- alpha 2026-12-15
dotnet run --project .\tools\TheatreDataSeeder -- beta 2026-12-15
```

Set the connection variable separately before **each** command to point to the matching provider and database. Use the actual Alberta-local date instead of the example. For a small trial, append an inclusive date range, for example `alpha 2026-12-15 2026-03-08 2026-03-10`. Clear the environment variable when finished:

```powershell
Remove-Item Env:\THEATRE_SEED_CONNECTION
```

For an existing Beta database, follow the staged migration instructions in the [Beta API README](../../services/theatre-beta-api/README.md). Theatre/seat/screening/order IDs and movie/screen IDs each have a separate backfill command that runs between its nullable-column and constraint migrations. These backfills assign ULIDs in bounded, restartable batches and preserve existing IDs. Alpha's UUIDv7 migrations backfill existing theatres, screens, movies, seats, showtimes, and bookings using PostgreSQL's `uuidv7()` function; they require PostgreSQL 18 or later.

Use database-owned storage with sufficient free space. On SQL Server Express, account for its per-database size limit. PostgreSQL may also use space on its WAL drive even when the database tablespace is elsewhere. Database files and generated records are not repository content.
