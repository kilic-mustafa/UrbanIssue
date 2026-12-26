# UrbanIssue

> Urban issues, all in one place. (TR: *Şehrindeki sorunlar artık tek yerde.*)

UrbanIssue is a web application where citizens report urban problems (potholes, rubbish, broken street lights, ...) with a photo and a location. The system finds the responsible institution from the category, the district and the road type, assigns the report to it, and everybody can follow the process in one place: status changes, private messages with the institution, notifications, a public feed (Explore) and the rating of the result.

The project plan, business rules, roles and task list are in [`docs/PROJECT_PLAN.md`](docs/PROJECT_PLAN.md) (Turkish). The approved interface is a static demo in [`docs/ui-demo/`](docs/ui-demo/index.html).

## Windows quick start

After the database configuration below, run `start.cmd` from this repository. It selects the x64 SDK, stops any existing Debug app from this checkout in the current Windows session, builds the web project, runs pending migrations in Development and opens http://localhost:5106 after startup. For the existing local urbanissue database on port 5432, the launcher checks the schema before migration and starts PostgreSQL 18 from %USERPROFILE%\pgdata if the connection is refused. It leaves other clusters alone. For a fresh database, use the manual setup below first. Stop the server with Ctrl+C.

The floating shortcut opens a pinned conversation at `/Messages/Assistant`. The AssistantConversations migration stores the private history separately from institution messages. The latest 50 exchanges are displayed. With consent, Gemini receives the question and up to six prior Gemini exchanges with public routing rules. Status lookups stay local.

Urban Assistant works locally by default. To enable optional Gemini suggestions set `Ai__ApiKey` and optionally `Ai__Model` in the process environment before launching. Never commit a key. The user must opt in to sending text, and separately opt in to sending a resized first photo. Status queries use the signed-in account. Recommendations do not submit reports or override the routing rules.

Institution staff can publish or withdraw notices under Announcements. Citizens can subscribe to one district from the home page. Selecting the off option and saving removes the subscription. The archive is available from either panel's incident list.

## Nearby alerts and demo notices

Citizens can opt in on Home or Notifications. While a public-layout tab is visible, the browser checks once per minute. Coordinates are used for that request only. Session storage holds report IDs for duplicate suppression. Accuracy must be within 100 m. The list excludes private, closed and self-reported issues. Phone geolocation requires a secure context such as HTTPS. The localhost launcher is for the host computer.

Development with `Seed:DemoData` adds six labelled bilingual sample notices after applying the BilingualNotices migration. Publishing an English version is optional. Run `node --test UrbanIssue.Tests/nearby.test.cjs` for browser logic tests with simulated location readings.

## Technology

.NET 10 (LTS) · ASP.NET Core MVC + Razor · Entity Framework Core 10 + PostgreSQL (Npgsql) · ASP.NET Core Identity · Bootstrap 5.3.9 + Bootstrap Icons · TR / EN localization (`.resx`) · xUnit v3 (Microsoft.Testing.Platform)

## Requirements

- .NET SDK 10.0 (see `global.json`)
- PostgreSQL 16 or newer. The database user needs the `CREATEDB` permission: the app creates the databases `urbanissue` and (for tests) `urbanissue_test` itself.

## Run it

1. Create the local settings file. It is ignored by git because it contains passwords:

   ```powershell
   copy UrbanIssue.Web\appsettings.Development.example.json UrbanIssue.Web\appsettings.Development.json
   ```

2. Open `UrbanIssue.Web/appsettings.Development.json` and set:
   - `ConnectionStrings:Default`: your PostgreSQL user and password (database name `urbanissue`)
   - `Seed:AdminEmail`: the e-mail of the administrator account
   - `Seed:DemoPassword` and `Seed:AdminPassword`: use **the same value** for both, so that every sample account (citizens, institution users and the administrator) has one password (at least 8 characters, a letter and a digit)

3. Start the app. In Development it creates and migrates the database and adds the start data (roles, administrator, Manisa and its districts, categories and the demo data) by itself:

   ```powershell
   dotnet run --project UrbanIssue.Web
   ```

   `dotnet ef database update --project UrbanIssue.Web` is only needed if you turn `Database:MigrateOnStartup` off.

   The start data is only added to an **empty** database. If you already ran the app before and want the newest sample data (or a changed password), drop the database first (`dotnet ef database drop --project UrbanIssue.Web`) and start the app again.

## Demo accounts

When `Seed:DemoData` is `true` (Development only) the login page shows a **quick sign in** panel with a citizen, an institution user and the administrator. Every account below, the administrator included, signs in with the same password (the value you set for `Seed:DemoPassword` and `Seed:AdminPassword`).

| Role | E-mail |
|---|---|
| Citizen | `elif@example.com` (also `mert@`, `zeynep@`, `can@example.com`) |
| Institution user (Manisa Metropolitan Municipality) | `ahmet@mbb.urbanissue.io` |
| Institution user (other institutions) | `selin@yunusemre.urbanissue.io`, `burak@sehzadeler.urbanissue.io`, `hakan@maski.urbanissue.io`, `deniz@gdz.urbanissue.io`, `murat@kgm.urbanissue.io` |
| Administrator | the value of `Seed:AdminEmail` |

`/Dev/Components` (Development only) shows the shared partials with the sample data.

## Tests

```powershell
dotnet test --project UrbanIssue.Tests
```

The integration tests run the real app against a real PostgreSQL database called `urbanissue_test`. **The database is dropped and recreated at the start of every run.** Its connection is derived from `appsettings.Development.json` (same server, database `urbanissue_test`); set `URBANISSUE_TEST_CONNECTION` to use another one. The database name must end with `_test`.

## Project structure

```
UrbanIssue.Web/     the application (controllers, areas Institution and Admin, views, services, data)
UrbanIssue.Tests/   unit and integration tests
docs/               project plan and the static UI demo
```

See section 4.4 of the plan for the folder details and section 12.0 for who owns which files.

## Troubleshooting

- **Build or test fails with "file is locked" / MSB3026** while the app is running from Visual Studio (debug): stop debugging, or build into another folder inside the repository (the tests look for `UrbanIssue.slnx` above the output folder):

  ```powershell
  dotnet test --project UrbanIssue.Tests "-p:BaseOutputPath=C:\Codes\Projects\UrbanIssue\UrbanIssue.Tests\bin\alt\"
  ```

  `bin` folders are ignored by git; delete the `alt` folder afterwards.
- **A page prints a raw tag such as `<vc:panel-context>`:** the view component tag helper is not registered; `Views/_ViewImports.cshtml` needs `@addTagHelper *, UrbanIssue.Web`.

## Team workflow

Two developers, one long-lived branch each: `mustafa` and `ertugrul`. `main` is protected; work is merged with pull requests (approval is not required, so nobody waits for a review; ask the other developer to look at risky changes). Force pushes and branch deletion are blocked. Before starting work, pull the latest `main` into your branch.
