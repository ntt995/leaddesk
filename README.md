# LeadDesk

A sales lead management tool for a single clinic. The clinic's booking platform
pushes enquiries in. Salespeople work one shared inbox, open a lead to see its
full history, and log follow-ups in a few seconds. Built with a .NET 10 API,
PostgreSQL, an Angular web app, and Keycloak (OIDC) for sign-in.

> Local only. Every credential in this repository is **demo-only**. Never reuse
> any of them anywhere else.

## Quick start

You need Docker with Compose v2. Then run:

```bash
docker compose up --build
```

Open http://localhost:4200 and sign in with one of the demo accounts below.

- **First run:** the first build pulls and builds images, which takes a few
  minutes. Later starts take seconds.
- **Start order:** services wait for each other's health checks:
  - the database and Keycloak start first;
  - the API applies migrations and seeds 12 demo leads into an empty database,
    then starts;
  - the web app and the booking-platform simulator start once the API is
    healthy.
- **Ports:** host ports **4200**, **5251** and **8080** must be free. Stop any
  `npm start` or `dotnet run` dev servers first.

| What | URL |
|---|---|
| Web app | http://localhost:4200 |
| API | http://localhost:5251 (health: http://localhost:5251/health) |
| Keycloak admin console | http://localhost:8080 (`admin` / `admin`, demo-only) |

Every port is bound to `127.0.0.1`, so nothing is reachable from other machines.
The database has no host port; only the API talks to it.

## Demo accounts

All passwords are `demo`.

| User | Role | Can |
|---|---|---|
| `maya.chen` | Salesperson | Read leads, log activities, change status |
| `leo.martins` | Sales manager | Same as a salesperson |
| `olivia.reed` | Clinic owner | Read leads and their history only |

## The booking-platform simulator

The `simulator` service plays the clinic booking platform:

- **Sign-in:** it gets a Client Credentials token with the `leads:ingest` scope.
- **Leads:** it posts a fake lead to `POST /api/leads` on start, then one every
  30 seconds.
- **Retries:** it resends a lead that was not acknowledged with the same
  external reference, so LeadDesk never stores a duplicate.

Refresh the inbox to see new leads. To change the pace, copy `.env.example` to
`.env` and set `SIMULATOR_INTERVAL` (`hh:mm:ss`).

To post a lead yourself, see the intake requests in
`src/LeadDesk.Api/LeadDesk.Api.http`.

## Stop, reset and configure

```bash
docker compose down        # stop; data is kept in the db-data volume
docker compose down -v     # stop and wipe the database (demo leads are seeded again on next start)
```

- **Configuration:** `.env.example` lists every value you can override, all
  demo-only. Compose works without a `.env` file.
- **Realm changes:** after editing `keycloak/leaddesk-realm.json`, re-import with
  `docker compose up -d --force-recreate keycloak`. This signs everyone out.

## Tests

```bash
dotnet test LeadDesk.sln                   # xUnit: domain, API integration (needs Docker), simulator
npm test --prefix web -- --watch=false     # Vitest: Angular components and helpers
```

The API integration tests start a throwaway PostgreSQL container through
Testcontainers, so Docker must be running.

## Local development

For day-to-day work, run the API and web app on your machine and only Keycloak
in Docker:

```bash
docker compose up -d keycloak                 # identity provider only
dotnet run --project src/LeadDesk.Api         # http://localhost:5251, migrates and seeds in Development
npm start --prefix web                        # http://localhost:4200, proxies /api to the API
dotnet run --project src/LeadDesk.Simulator   # optional: post fake leads every 30 s
```

The API expects PostgreSQL on `localhost:5432` with database, user and password
`leaddesk`, as set in `src/LeadDesk.Api/appsettings.Development.json`. For
example:

```bash
docker run -d --name leaddesk-db -p 5432:5432 \
  -e POSTGRES_DB=leaddesk -e POSTGRES_USER=leaddesk -e POSTGRES_PASSWORD=leaddesk postgres:18
```

## Design decisions

- **Four .NET projects, dependencies pointing inward:**
  - `Domain` holds entities and rules;
  - `Application` holds use-case interfaces;
  - `Infrastructure` holds EF Core and PostgreSQL;
  - `Api` holds Minimal API endpoints, auth and wiring.

  There is no mediator, generic repository, or mapping library.
- **Sign-in through standard OIDC.**
  - The web app uses Authorization Code + PKCE as a public client.
  - The API is a resource server that validates issuer, audience, signature and
    expiry.
  - Only OIDC discovery is used, so another provider such as Entra ID or Auth0
    is a configuration change.
- **Permissions, not roles, at the endpoints.**
  - One map in `Permissions.cs` turns identity-provider roles into permissions.
  - The booking platform has no user. Its Client Credentials token carries the
    `leads:ingest` scope, which grants only lead intake.
- **Idempotent intake.**
  - The first post of an external reference returns 201.
  - A repeat returns 200 with the same lead and never changes it.
  - A unique index settles concurrent duplicates.
- **Append-only activity log.** Activities are never edited or deleted.
  - Status changes are recorded in the log.
  - The first contact moves a lead from New to Contacted, in the same
    transaction.
- **Optimistic concurrency on status changes.** A stale edit gets 409 instead of
  overwriting someone else's change.
- **Personal data stays out of logs.** Logs carry identifiers only, and all seed
  and simulated data is invented.
- **Known trade-off:** access tokens live in the browser. A backend-for-frontend
  is the production next step.
- **Compose is local only:**
  - Keycloak runs in dev mode with a realm import.
  - The API runs in the Development environment, which applies migrations and
    seeds on start.
  - Keycloak's issuer is pinned to `http://localhost:8080`. The browser and the
    containers see the same issuer, and containers still reach Keycloak inside
    the Compose network.

## Troubleshooting

- **"port is already allocated":**
  - Something else holds 4200, 5251 or 8080. Usually a dev server is still
    running.
  - Stop it, or find it with `lsof -nP -iTCP:4200 -sTCP:LISTEN`.
- **A service stays unhealthy:**
  - Check `docker compose ps`, then `docker compose logs <service>`, for example
    `docker compose logs api`.
- **Signed out after a restart:** recreating the Keycloak container re-imports
  the realm and ends every session. Sign in again.
