# Project Context: Ticket Booking Ecosystem

## Current Scope

This is a system-design learning project. The initial implementation will consist of two independent .NET Web APIs, each with its own database. The repository currently contains planning and placeholders only. Do not generate APIs, frontend code, gateways, message brokers, or an aggregator unless requested.

## Planned Repository Structure

- `infrastructure/`: future local infrastructure configuration.
- `services/theatre-alpha-api/`: .NET Web API with PostgreSQL and OAuth 2.0/OIDC bearer-token validation.
- `services/theatre-beta-api/`: .NET Web API with SQL Server and symmetric JWT bearer-token validation.
- `services/booking-aggregator/` and `clients/`: future projects, not part of the initial API implementation.

## Architectural & Coding Standards

- Keep each theatre API lightweight: use one `.csproj` and organize by feature or a simple service layer. Apply SOLID, clean code, and standard .NET dependency injection without adding MediatR, CQRS libraries, or multi-project Clean Architecture to these APIs.
- Keep databases, provider packages, migrations, and service configuration independent.
- Store and return showtimes and timestamps in UTC. Interpret theatre schedules in their configured local time zone before conversion.
- Include a `.http` file in each API project for endpoint testing when the API is created.
- Keep secrets out of source control and use configuration or a local secret store.

## Authentication Rules (Phase 1)

- Do not create end-user accounts, signup endpoints, or password management in these APIs. Initially authenticate trusted client systems using machine-to-machine tokens.
- Alpha is an OAuth resource server: validate bearer tokens against an external authority and the intended audience.
- Beta validates symmetric JWT bearer tokens. If a local token-issuing endpoint is added for learning, restrict it to development; it is not a production identity provider. Validate token signature, issuer, audience, and lifetime.
- OAuth 2.0 is an authorization framework; JWT is a token format. They are not mutually exclusive.

## Domain, Inventory & Seed Requirements

- Alpha has 3 screens and 20 showtimes in one day. Beta has 4 screens and 22 showtimes in one day. Both show the same 5 movies with different frequencies. See the README for an illustrative schedule.
- Model theatres, screens, showtimes, seats, reservations, and eventually payments as needed. Seat labels such as `A1` are unique within a screen.
- A reservation may be held temporarily, confirmed, cancelled, or expired. Expired holds must not prevent a new hold.
- Enforce seat exclusivity for each showtime in the database, including under concurrent requests. If using a filtered unique index for active holds, transition expired holds out of the indexed active state safely in the same transactional workflow; an index predicate alone does not expire them.
- Make seeding repeatable and avoid overlapping shows on a screen. Include movie runtime and a turnover interval when calculating the schedule.

## Payment Processing Rules (Simulated)

- Introduce simulated payments only after the basic hold and reservation flow works; do not collect real card data.
- Check that a hold is still valid when confirming it, and record a simulated successful payment and confirmation atomically.
- Support safe retries using a persisted idempotency key scoped to the caller or operation. Reject reuse with a different request rather than returning an unrelated receipt.
- Include a simulated failure path without confirming the reservation. Real payment integrations will require separate failure and reconciliation design.
