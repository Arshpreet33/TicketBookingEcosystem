# Theatre Beta API

A lightweight .NET 10 API with its own SQL Server database and symmetric HS256 JWT bearer authentication. Beta intentionally calls showtimes **screenings** and bookings **ticket orders**, with different routes and response shapes from Alpha.

Integer database keys stay internal. External theatre, screening, seat, and order IDs are ULIDs. Theatre-scoped operations accept a `theatreId` query parameter; `GET /api/theatres` lists theatre ULIDs.

The initial flow confirms orders immediately. Holds, cancellations, payments, idempotency, and advanced concurrency workflows are future work. A SQL Server unique index prevents the same screening seat from being sold twice.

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
3. Stop the Beta API before changing its schema. Restore the EF tool. The ULID migration is staged so existing records can be backfilled without resetting the database. First add the nullable columns, then run the backfill, and finally apply the constraints:

   ```powershell
   dotnet tool restore
   dotnet ef database update 20261217073759_AddPublicIdColumns --project .\TheatreBeta.Api
   ```

   Set `THEATRE_SEED_CONNECTION` in the current PowerShell process to this database's connection string, then run the backfill from the repository root:

   ```powershell
   dotnet run --project .\tools\TheatreDataSeeder -- beta --backfill-public-ids
   ```

   This assigns a ULID to existing theatres, seats, screenings, and ticket orders in small committed batches. It does not delete or recreate records. Then finish the migration from this service directory:

   ```powershell
   dotnet ef database update --project .\TheatreBeta.Api
   ```

   The command applies the non-null constraints and unique indexes. On a new empty database, the backfill simply reports zero existing IDs. EF can create `theatre_beta` if your account has permission; otherwise create an empty database with SSMS and grant your account access first.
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

Screening listings return 100 records by default. Set `date=yyyy-MM-dd` for an Alberta-local date, and use 1-based `page` and `pageSize` (maximum 500) to browse results.

The token issuer and Swagger UI are available **only in development**. The issuer additionally requires HTTPS and a loopback request to `localhost`; cross-origin browser requests are rejected. It is for a trusted local machine, not a production identity provider. Browser tools and local clients may retain credentials and tokens; don't expose the development server to a network.

`JwtSettings` in `appsettings.json` supplies the non-secret issuer, audience, and token lifetime. The signing key comes from User Secrets or environment configuration. Tokens are validated for HS256 signature, issuer, audience, and expiry. Production needs an independently operated trusted issuer and securely managed shared signing key.

The `.http` file also demonstrates each endpoint using VS Code REST Client. It reads `BETA_CLIENT_ID` and `BETA_CLIENT_SECRET` from the VS Code process environment; its request history may retain secrets.

## Tests

```powershell
dotnet test .\TheatreBeta.Api.Tests\TheatreBeta.Api.Tests.csproj
```
