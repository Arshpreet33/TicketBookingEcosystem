# Ticket Booking Ecosystem

A system-design learning project exploring how independent theatres and future booking websites can work together. The aim is to build the system incrementally and practice handling real-world problems such as seat contention, retries, authentication, and failures.

Theatre Alpha uses PostgreSQL and Auth0; Theatre Beta uses SQL Server and symmetric JWT validation. See their setup guides: [Alpha](services/theatre-alpha-api/README.md) and [Beta](services/theatre-beta-api/README.md). The aggregator and clients are placeholders.

## Planned structure

```text
ticket-booking-ecosystem/
|-- docs/
|   `-- adr/                    # Future architecture decision records
|-- infrastructure/             # Future local infrastructure
|-- tools/
|   `-- TheatreDataSeeder/      # Deterministic local bulk data generator
|-- services/
|   |-- theatre-alpha-api/      # .NET API + PostgreSQL + OAuth/OIDC
|   |-- theatre-beta-api/       # .NET API + SQL Server + JWT
|   `-- booking-aggregator/     # Future central API
`-- clients/
    |-- web-portal-one/         # Future React app
    `-- web-portal-two/         # Future React app
```

Each theatre will own its own database and booking decisions. The aggregator will eventually integrate with the theatres rather than directly share their databases. The theatre APIs should start lightweight, using feature folders or a simple service layer; extra layers and libraries should be added only when useful.

Database integer keys remain internal. Alpha exposes UUIDv7 public IDs; Beta exposes ULIDs. Theatre, movie, screen, showtime/screening, seat, and booking/order identifiers used in API contracts are public IDs, and each theatre-scoped lookup verifies ownership.

OAuth 2.0 is an authorization framework, while JWT is a token format. Alpha's OAuth provider may also issue JWTs; Beta is intended to explore symmetric JWT validation. A development-only token issuer is not a production identity provider.

## Development roadmap

1. Define the first theatre's domain and API contract, then build Alpha with PostgreSQL.
2. Add screens, seats, movies, and showtimes, including repeatable sample data.
3. Start with basic confirmed bookings, then introduce temporary holds and reservation confirmation. Test that concurrent requests cannot reserve the same seat for the same showtime.
4. Add machine-to-machine authentication and a simulated payment flow with idempotent retries. Do not collect real card data.
5. Build Beta independently with SQL Server and JWT validation, then test the same essential booking behaviors.
6. Add the aggregator to search theatres and route bookings. Explore timeouts, retries, and partial failures.
7. Add React clients and further scenarios as the system evolves. Introduce infrastructure such as Redis or messaging only when a scenario needs it.

These are learning milestones, not a promise that every future component needs the same architecture.

## Large local dataset

The [bulk seeder](tools/TheatreDataSeeder/README.md) creates 200 screens, 2,000 movies and 2,000 showtimes per day **in each database**. It covers the previous five calendar years through 30 days ahead, inclusive, in Alberta time. The theatres share 1,900 fictional movies and each has 100 exclusives. Data is generated locally and is not committed to Git.

The listing endpoints now return 100 results by default; use `date` (`yyyy-MM-dd` in Alpha's configured theatre time zone, or Alberta time for Beta), `page` (1-based), and `pageSize` (1–500) to browse the dataset. Alpha scopes routes under `/api/theatres/{theatreId}`; Beta accepts `theatreId` as a query parameter. Both APIs provide `GET /api/theatres` for discovering public theatre IDs. This changes unfiltered listing behavior from returning all rows.

## Original small schedule example

The following is the original small **design example**, not the large dataset. Both theatres show the same five fictional movies on one theatre-local day with a 15-minute minimum screen turnover.

| Code | Movie | Runtime |
|---|---|---:|
| A | The Last Lantern | 90 minutes |
| B | River Run | 100 minutes |
| C | Beyond the Pines | 110 minutes |
| D | Night Signal | 120 minutes |
| E | Paper Skies | 105 minutes |

Each entry is a local start time followed by its movie code. All example showings finish on the same local day.

### Theatre Alpha: 3 screens, 20 showtimes

| Screen | Showtimes |
|---|---|
| 1 | 08:00 A, 10:15 B, 12:30 C, 14:45 A, 17:00 D, 19:15 A, 21:30 B |
| 2 | 08:10 C, 10:25 A, 12:40 B, 14:55 D, 17:10 A, 19:25 C, 21:40 B |
| 3 | 08:20 E, 10:35 B, 12:50 C, 15:05 A, 17:20 D, 19:35 E |

Movie occurrences: A = 6, B = 5, C = 4, D = 3, E = 2.

### Theatre Beta: 4 screens, 22 showtimes

| Screen | Showtimes |
|---|---|
| 1 | 08:00 B, 10:15 C, 12:30 D, 14:45 A, 17:00 B, 19:15 D |
| 2 | 08:10 C, 10:25 D, 12:40 B, 14:55 A, 17:10 C, 19:25 B |
| 3 | 08:20 D, 10:35 C, 12:50 A, 15:05 B, 17:20 D |
| 4 | 08:30 B, 10:45 D, 13:00 C, 15:15 A, 17:30 E |

Movie occurrences: A = 4, B = 6, C = 5, D = 6, E = 1.

## Security and local configuration

Do not commit passwords, tokens, connection-string credentials, or signing keys. Use environment variables or an appropriate local secret store. The `.gitignore` covers common local secret files, but it cannot detect every secret; review changes before committing.
