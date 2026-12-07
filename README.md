# Pothole Alert API

An embeddable API that lets any app report potholes and warn drivers of potholes ahead.

> **Status:** under development. Report, nearby, confirm and dismiss endpoints work, protected by API keys with per-client rate limits. Not yet deployed.

## Purpose

Provide a simple, embeddable service that lets any app report potholes and warn drivers of potholes ahead.

This project is **not** a Waze competitor or a navigation app. It is a pothole data platform with an API, in the same way a maps API is embedded in many apps regardless of their purpose. A small reference app (one tap or one voice command to report) sits on top as the API's first customer.

## Goals (version 1)

1. Report a pothole with one tap or one voice command.
2. Warn drivers of confirmed potholes ahead in their direction of travel.
3. Keep data accurate with confirm, dismiss and expiry.
4. Launch in one city first (Johannesburg), then scale to the whole country.

**Success target:** a pothole reported by one user warns the next driver within 60 seconds.

## Core capabilities (v1)

| Capability | Description |
|---|---|
| Report | Submit a pothole: coordinates, timestamp and optional heading |
| Query | Get confirmed potholes near a position, filtered by direction |
| Verify | Confirm or dismiss a pothole; unconfirmed reports expire |
| Access control | API keys per integrating app, with rate limits |

## Proposed API (draft)

| Method | Endpoint | Purpose |
|---|---|---|
| POST | `/v1/potholes` | Report a new pothole |
| GET | `/v1/potholes/nearby` | Get potholes ahead (lat, lng, heading, radius) |
| POST | `/v1/potholes/{id}/confirm` | Vote: the pothole is still there |
| POST | `/v1/potholes/{id}/dismiss` | Vote: the pothole is gone |

Every call carries an API key in the `X-API-Key` header.

## Run it locally

Requires the .NET SDK and SQL Server (Express is fine). Edit the `PotholeDb` connection string in `src/PotholeAlert.Api/appsettings.json` to point at your instance. Do not commit real credentials.

```powershell
# Create the database and tables
dotnet ef database update --project src/PotholeAlert.Api

# Register an app and get its API key (shown once, not stored)
dotnet run --project src/PotholeAlert.Api -- create-client "My app" 60

# Start the API (listens on http://localhost:5041)
dotnet run --project src/PotholeAlert.Api

# Ask for potholes near a point
curl.exe -H "X-API-Key: pk_YOUR_KEY" "http://localhost:5041/v1/potholes/nearby?latitude=-26.2041&longitude=28.0473"
```

The last argument of `create-client` is the client's requests-per-minute limit (default 60).

### Errors

| Status | Meaning |
|---|---|
| 400 | The request failed validation (details in the response body) |
| 401 | The `X-API-Key` header is missing or invalid |
| 404 | No pothole with that id |
| 409 | The pothole has expired and can no longer be confirmed or dismissed |
| 429 | The client is over its requests-per-minute limit; see the `Retry-After` header |

## Tech stack (planned)

- **Backend:** C# with ASP.NET Core Web API
- **Database:** SQL Server `geography` type with a spatial index (EF Core + NetTopologySuite)
- **Reference app:** React Native or .NET MAUI
- **Docs and testing:** Swagger/OpenAPI and a simulated driver for end-to-end tests

## Repository layout

```
docs/     Project definition and design documents
src/      API source code
tests/    Automated tests
```

## Roadmap

1. **Define:** data model and API contract
2. **Build:** ASP.NET Core API on a spatial database
3. **Simulate:** test end to end with a virtual driver
4. **Secure:** API keys, rate limits and public docs
5. **Reference app:** one-tap and voice client
6. **Pilot:** Johannesburg first, then nationwide

## Working agreement

- `main` stays stable; each feature is built on its own branch and merged by pull request.
- Secrets (connection strings, keys) never go in the repository. Use user-secrets or environment variables locally.

## Licence

Not yet chosen. Until a licence is added, all rights are reserved.
