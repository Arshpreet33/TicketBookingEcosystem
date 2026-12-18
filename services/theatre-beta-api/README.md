# Theatre Beta API

A lightweight .NET 10 API with its own SQL Server database and symmetric HS256 JWT bearer authentication. Beta intentionally calls showtimes **screenings** and bookings **ticket orders**, with different routes and response shapes from Alpha.

Integer database keys stay internal. External theatre, movie, screen, screening, seat, and order IDs are ULIDs. Theatre-scoped operations accept a `theatreId` query parameter; `GET /api/theatres` lists theatre ULIDs.

The initial flow confirms orders immediately. Holds, cancellations, payments, idempotency, and advanced concurrency workflows are future work. A SQL Server unique index prevents the same screening seat from being sold twice.

Discovery and new orders only use active, non-deleted theatres, movies, screens, screenings, and seats. `Status` does not control visibility. Previously sold seats remain unavailable regardless of the order or ticket-seat flags, and a client can still retrieve its historical order even when related records become inactive or deleted. Public endpoints do not offer options to include hidden records.

## Local setup

Prerequisites: a .NET SDK supporting .NET 10, SQL Server Express, and a Windows account with permission to create or use the database. Run these commands in PowerShell from this directory.

1. Configure the database connection. Replace `.\SQLEXPRESS` if your instance is different:

   ```powershell
   dotnet user-secrets set "ConnectionStrings:Theatre" "Server=.\SQLEXPRESS;Database=theatre_beta;Integrated Security=True;TrustServerCertificate=True" --project .\TheatreBeta.Api
   ```

   `TrustServerCertificate=True` is for local development with an untrusted SQL Server certificate; use a trusted certificate for production.
2. Generate an independent random signing key and configure a machine client:

   ```powershell
   $bytes = New-Object byte[] 32
   $rng = [System.Security.Cryptography.RandomNumberGenerator]::Create()
   try { $rng.GetBytes($bytes) } finally { $rng.Dispose() }
   dotnet user-secrets set "JwtSettings:SigningKey" ([Convert]::ToBase64String($bytes)) --project .\TheatreBeta.Api
   dotnet user-secrets set "ApiClients:0:ClientId" "local-test-client" --project .\TheatreBeta.Api
   ```

   Set a strong, unique client secret without placing it in shell command history:

   ```powershell
   $secureSecret = Read-Host "Enter a client secret" -AsSecureString
   $ptr = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($secureSecret)
   try {
       $clientSecret = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($ptr)
       dotnet user-secrets set "ApiClients:0:ClientSecret" $clientSecret --project .\TheatreBeta.Api
   } finally {
       [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($ptr)
       Remove-Variable clientSecret -ErrorAction SilentlyContinue
   }
   ```

   User Secrets are stored outside Git but **are not encrypted**. Other local processes may be able to inspect process arguments. Never commit or share the signing key, client secret, or token. Do not reuse the example client ID with a weak secret.
3. Stop the Beta API, seeder, and other writers. Back up the database before migrating. Restore the EF tool and inspect the applied migrations:

   ```powershell
   dotnet tool restore
   dotnet ef migrations list --project .\TheatreBeta.Api
   ```

   Both ULID migrations are staged. **Only run steps for migrations that are pending**: targeting an older migration after a newer one is applied can roll the database back. For a database that does not exist yet, start with the original ULID stage below.

   Set `THEATRE_SEED_CONNECTION` in this PowerShell process to the **same database** configured by `ConnectionStrings:Theatre`. For example, with local Windows authentication:

   ```powershell
   $env:THEATRE_SEED_CONNECTION = 'Server=.\SQLEXPRESS;Database=theatre_beta;Integrated Security=True;TrustServerCertificate=True'
   ```

   Adjust the connection for your instance; don't commit credentials or share connection strings containing secrets.

   **Original theatre/seat/screening/order IDs:** If `20261217074105_EnforcePublicIds` is pending, apply the first migration, run its backfill, and enforce the constraints:

   ```powershell
   dotnet ef database update 20261217073759_AddPublicIdColumns --project .\TheatreBeta.Api
   dotnet run --project ..\..\tools\TheatreDataSeeder -- beta --backfill-public-ids
   dotnet ef database update 20261217074105_EnforcePublicIds --project .\TheatreBeta.Api
   ```

   Skip all three commands if that enforcement migration has already been applied.

   **Movie and screen IDs:** If `20261218041551_AddMovieScreenPublicIdColumns` is pending, apply it:

   ```powershell
   dotnet ef database update 20261218041551_AddMovieScreenPublicIdColumns --project .\TheatreBeta.Api
   ```

   If `20261218041645_EnforceMovieScreenPublicIds` is pending, run the separate, restartable backfill and then enforce its constraints:

   ```powershell
   dotnet run --project ..\..\tools\TheatreDataSeeder -- beta --backfill-catalog-public-ids
   dotnet ef database update 20261218041645_EnforceMovieScreenPublicIds --project .\TheatreBeta.Api
   ```

   Do not run `dotnet ef database update` without a target before completing both backfills. The movie/screen enforcement migration rejects missing IDs instead of filling them with empty strings. Backfills preserve existing IDs and commit bounded batches, so they can be rerun after interruption. On a new empty database, they report zero rows.

   **Visibility flags:** Once both ULID stages are complete, if `20261218051528_InitializeVisibilityFlags` is pending, apply it:

   ```powershell
   dotnet ef database update 20261218051528_InitializeVisibilityFlags --project .\TheatreBeta.Api
   ```

   This one-time migration sets `IsActive = true` and `IsDeleted = false` on all existing rows in the seven business tables, without changing `Status`. It overwrites any existing flag values and cannot reconstruct them on rollback; back up first. On a large database, allow for transaction-log growth and locks while it runs. Do not target this migration if a later migration has already been applied.

   After finishing, clear the connection string with `Remove-Item Env:\THEATRE_SEED_CONNECTION` and start the API. EF can create `theatre_beta` if your account has permission; otherwise create an empty database with SSMS first.
4. Seed one future local date, then run the API:

   ```powershell
   dotnet run --project .\TheatreBeta.Api -- --seed 2027-01-15
   dotnet run --project .\TheatreBeta.Api --launch-profile https
   ```

   Choose a future date instead of the example. This is the original **small** seed (four screens and 22 screenings). For the large dataset, skip that command and use the [bulk seeder](../../tools/TheatreDataSeeder/README.md) against an empty migrated database instead.

## Swagger and tokens

Open `https://localhost:7099/swagger`. If needed, trust the development certificate with `dotnet dev-certs https --trust`.

1. Expand the API group and execute `POST /auth/token` with the configured `clientId` and `clientSecret`.
2. Copy `accessToken` from the **Server response** and paste it into **Authorize** without the word `Bearer`.
3. Execute `GET /api/theatres` and copy a `theatreId` ULID. Use it as a query parameter on `GET /api/screenings`, availability, ticket-order creation, and order retrieval.
4. Use the returned screening and seat ULIDs in `POST /api/ticket-orders`; retrieve the result with the returned order ULID.

Screening listings include `movieId` and `screenId` ULIDs alongside the existing movie title and screen name. They return 100 records by default. Set `date=yyyy-MM-dd` for an Alberta-local date, and use 1-based `page` and `pageSize` (maximum 500) to browse results.

The token issuer and Swagger UI are available **only in development**. The issuer additionally requires HTTPS and a loopback request to `localhost`; cross-origin browser requests are rejected. It is for a trusted local machine, not a production identity provider. Browser tools and local clients may retain credentials and tokens; don't expose the development server to a network.

`JwtSettings` in `appsettings.json` supplies the non-secret issuer, audience, and token lifetime. The signing key comes from User Secrets or environment configuration. Tokens are validated for HS256 signature, issuer, audience, and expiry. Production needs an independently operated trusted issuer and securely managed shared signing key.

The `.http` file also demonstrates each endpoint using VS Code REST Client. It reads `BETA_CLIENT_ID` and `BETA_CLIENT_SECRET` from the VS Code process environment; its request history may retain secrets.

## Tests

```powershell
dotnet test .\TheatreBeta.Api.Tests\TheatreBeta.Api.Tests.csproj
```
