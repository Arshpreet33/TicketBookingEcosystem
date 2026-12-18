# Theatre Alpha API

A lightweight .NET 10 API backed by its own PostgreSQL database. The API validates Auth0 access tokens; it does not issue them. A development-only helper can request a token from Auth0 using credentials stored locally. Integer database keys stay internal; external resource IDs are UUIDv7 values.

## What works

- List showtimes and seats, and create and retrieve basic confirmed bookings.
- A PostgreSQL unique index prevents the same seat from being booked twice for one showtime.
- The optional original small seeder creates 3 screens and 20 showtimes for one day. For the larger historical dataset, use the [bulk seeder](../../tools/TheatreDataSeeder/README.md) with an empty migrated database.

Bookings are immediately confirmed. Temporary holds, cancellation, payments, idempotency, and advanced concurrency workflows are future work. The sample is for learning, not production use.

## Local setup

Prerequisites: a .NET SDK that supports .NET 10, a PostgreSQL server and an empty database, and an Auth0 tenant. Run the following from this directory in PowerShell.

1. In Auth0, create an **API** with an identifier (the audience), create a **Machine to Machine Application**, and authorize that application for the API. Record the tenant domain, audience, client ID, and client secret locally. Configure the API to issue signed JWT access tokens.
2. Set the API configuration using .NET user secrets. Replace the placeholders locally; never commit them or share them in chat. Shell history may retain commands containing secrets.

   ```powershell
   dotnet user-secrets set "ConnectionStrings:Theatre" "Host=localhost;Database=theatre_alpha;Username=YOUR_USER;Password=YOUR_PASSWORD" --project .\TheatreAlpha.Api
   dotnet user-secrets set "Auth0:Authority" "https://YOUR_AUTH0_DOMAIN/" --project .\TheatreAlpha.Api
   dotnet user-secrets set "Auth0:Audience" "YOUR_API_IDENTIFIER" --project .\TheatreAlpha.Api
   ```

   The database must already exist and the configured PostgreSQL user needs permission to apply migrations. Token validation does not require the Auth0 client ID or secret.
3. Restore the local EF tool, apply the migration, and seed a future local date:

   ```powershell
   dotnet tool restore
   dotnet ef database update --project .\TheatreAlpha.Api
   dotnet run --project .\TheatreAlpha.Api -- --seed 2027-01-15
   ```

   The date above is an example for the **small** seed; choose a future date. For the large dataset, skip that seed command and follow the [bulk seeder instructions](../../tools/TheatreDataSeeder/README.md) instead. The bulk seeder requires an empty migrated database.
4. Start the API:

   ```powershell
   dotnet run --project .\TheatreAlpha.Api --launch-profile https
   ```

   If necessary, trust the local development certificate with `dotnet dev-certs https --trust`.

## Try the API

### Swagger UI

For the development-only token helper, add two more user secrets from this directory. Use the client ID and secret of the Auth0 Machine to Machine application authorized for your API. Commands containing secrets may remain in shell history.

```powershell
dotnet user-secrets set "Auth0:ClientId" "YOUR_CLIENT_ID" --project .\TheatreAlpha.Api
dotnet user-secrets set "Auth0:ClientSecret" "YOUR_CLIENT_SECRET" --project .\TheatreAlpha.Api
```

User Secrets are stored outside the repository but are **not encrypted**. Never commit or share the credentials or access token.

1. Apply the migration and seed a future date as described above; start the API with the `https` launch profile.
2. Open `https://localhost:7160/swagger` in your browser. The helper requires this HTTPS localhost origin; it is unavailable in production.
3. Expand `POST /dev/auth0/token`, select **Try it out**, then **Execute**. Copy `access_token` from the response.
4. Select **Authorize**, paste the token without `Bearer`, and select **Authorize** again. The UI sends it with subsequent `/api` requests.
5. Try `GET /api/theatres` to discover a theatre UUIDv7, then use it in `GET /api/theatres/{theatreId}/showtimes`. Use the returned showtime and seat UUIDs with the scoped seat and booking endpoints.

The helper is for a trusted local development machine only: other local processes can call local endpoints, and the token is visible in the browser response. It rejects non-loopback, non-HTTPS, and cross-origin requests, but is not a production security boundary. Do not expose the development server to a network or use production credentials.

### REST Client

Alternatively, use the VS Code REST Client extension with `TheatreAlpha.Api\TheatreAlpha.Api.http`. Set `AUTH0_DOMAIN` (hostname only), `AUTH0_CLIENT_ID`, `AUTH0_CLIENT_SECRET`, and `AUTH0_AUDIENCE` in the **VS Code process environment**, then send the token request followed by the API requests. Restart VS Code from an environment containing those variables if needed. The audience must match `Auth0:Audience`.

The REST Client extension can retain requests in its local history, including credentials and tokens; clear its history after testing and do not share request or response logs. Alternatively, obtain a token with another trusted local client and send it as a bearer token. Do not send secrets to this repository or Copilot.

`GET /api/theatres` lists theatres and their public IDs. Theatre business routes are scoped under `/api/theatres/{theatreId}`: list showtimes, list seats for a showtime, create a booking, and retrieve a booking. The showtime list includes public movie and screen IDs alongside their names. Theatre, movie, screen, showtime, seat, and booking IDs in API payloads are UUIDv7 public IDs; internal integer keys are not returned. Seat IDs must belong to the requested showtime's screen, and the showtime/booking must belong to the requested theatre.

Theatre discovery and showtime, seat, and booking creation only include active, non-deleted theatres, movies, screens, showtimes, and seats as applicable. Existing booking receipts remain accessible to their owning client when related resources become inactive or deleted. Existing booking-seat rows continue to reserve their seats regardless of their flags; `Status` does not control visibility or availability.

The showtimes endpoint returns 100 records by default. Set `date=yyyy-MM-dd` for a date in the theatre's configured time zone; results are returned in UTC. Use 1-based `page` and `pageSize` (maximum 500) to browse results.

Existing databases can be updated with `dotnet ef database update --project .\TheatreAlpha.Api` from this directory. The public ID migrations require PostgreSQL 18 or later and assign UUIDv7 values to existing rows without reseeding. The visibility initialization migration sets `IsActive` to true and `IsDeleted` to false for all seven business tables, without changing `Status`; it cannot restore previous flag values. Back up the database first and allow time, locks, and disk/WAL space for the migration.

## Tests

```powershell
dotnet test .\TheatreAlpha.Api.Tests
```
