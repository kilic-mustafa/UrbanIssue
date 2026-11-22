# UrbanIssue

ASP.NET Core MVC web app (.NET 10, PostgreSQL) where citizens report urban problems with a photo and a location, the system routes each report to the responsible institution, and the whole process is tracked in one place.

**Before any work, read `docs/PROJECT_PLAN.md` completely.** It is the single source of truth: working rules (section 0), architecture principles (4.2), business rules (6), UI reference (8.0, `docs/ui-demo/`), and the task list with acceptance criteria (12). Do only the task you are asked to do. All code, file names, comments, commit messages and docs are in English (the plan file is the only Turkish file); user-visible text comes from `Resources/SharedResource.{tr,en}.resx`.

## Commands

```powershell
# first setup: copy the template and fill in the PostgreSQL user/password (the file is git-ignored)
copy UrbanIssue.Web\appsettings.Development.example.json UrbanIssue.Web\appsettings.Development.json

dotnet run --project UrbanIssue.Web      # creates/migrates the database and seeds it in Development
dotnet build                             # must finish with 0 warnings and 0 errors
dotnet test --project UrbanIssue.Tests   # drops and recreates the urbanissue_test database every run

# migrations (the connection string must be available)
dotnet ef migrations add <Name> --project UrbanIssue.Web --output-dir Data/Migrations
```

## Git

Personal long-lived branches: `mustafa` and `ertugrul`. Never commit to `main` directly; merge with a pull request. Commit messages: English, one line, lowercase, at most 70 characters (a phase or task code may be used, e.g. `phase 0: ...`, `m1: ...`).

## Finishing a task

- Write unit or integration tests for all new code as you write it (a feature is not done without them); `dotnet test` must pass.
- Besides `dotnet build` and `dotnet test`, verify every new flow in the browser as a real user (form submits, validation messages, redirects, interactions, error paths, phone width). Integration tests alone are not enough. Fix what you find, add a test for it and rerun the tests.
- Details: section 0, rule 5 of the plan.
- The static demo in `docs/ui-demo/` is the approved interface. When it changes, carry the texts (same keys in both `.resx` files) and styles over to the app; `ResourceTests.Every_demo_text_exists_in_both_resource_files` checks the texts. Order: demo, plan, resx / CSS / shared partials, tests.
