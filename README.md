# Meet Planner

A training log and meet-day assistant for powerlifters. Log your squat, bench and deadlift, see your estimated max over time, and turn it into nine planned attempts. On meet day, it shows the plates to load and suggests the next weight after each lift.

**Stack:** React and TypeScript, ASP.NET Core on .NET 10, Entity Framework Core, PostgreSQL

## Features

- Log sets in pounds or kilograms, with an estimated one-rep max for each
- Chart each lift's progress over time
- Plan conservative, standard or aggressive attempts from recent training
- Record attempts on a phone-friendly meet-day screen that follows the attempt rules
- Try everything in a one-click demo, with no sign-up

## Run it

You need the .NET 10 SDK, Node 26 and PostgreSQL 18. The commands are for PowerShell on Windows. Keep the project in a short folder path: the TypeScript compiler fails when paths go past 260 characters.

```powershell
.\db.ps1 start                               # a local database for this project, on port 5433
dotnet run --project src/MeetPlanner.Api     # the API, on port 5085
```

In a second terminal:

```powershell
cd web
npm install
npm run dev                                  # the app, on http://localhost:5173
```

The API creates and updates its database when it starts. To use a different PostgreSQL server, set `ConnectionStrings__Default`.

## Test it

```powershell
dotnet test          # needs the database running
cd web
npm test
npm run lint
npm run build
```

The API tests run against real PostgreSQL. Each one creates its own database from the migrations and drops it afterwards. Set `MEETPLANNER_TEST_DB` to use another server.

## Deploy it

[DEPLOY.md](DEPLOY.md) covers hosting on Fly.io and Neon. GitHub Actions runs every test and tries the Docker image on each pull request.

## How it is organized

| Folder | Contents |
|---|---|
| `src/MeetPlanner.Core` | Attempt planning, meet rules, max estimates and unit conversion, with no web or database code |
| `src/MeetPlanner.Api` | Endpoints, accounts and the database |
| `web` | The React app |
| `tests` | Unit tests for the core and integration tests for the API |

## Design decisions

- **Weights are stored in kilograms to four decimals**, with the unit the lifter typed. A set logged at 225 lb always reads back as 225 lb.
- **Data is private by default.** A query filter in `PlannerDb` limits every query to the signed-in account, so a new endpoint cannot forget the check. Tests confirm that one account cannot read or change another's data.
- **Sign-in uses an HttpOnly, SameSite=Strict cookie**, not a token in browser storage, so page scripts cannot read it and other sites cannot use it.
- **Every demo visitor gets a private copy of the sample data.** Demos older than 24 hours are deleted when the next one starts, so no scheduled job is needed.
- **Plans use the last 12 weeks of training**, so an old personal record does not inflate the opener.
- **Only the latest attempt can be corrected**, because later attempts depend on the earlier ones.

## Limits

- There is no email verification or password reset yet.
- Record attempts, which allow jumps smaller than 2.5 kg, are not supported.
- Maxes are estimated with the Epley formula, from sets of 10 reps or fewer. Treat them as a guide.
