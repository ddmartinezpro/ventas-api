# CLAUDE.md

Guidance for Claude Code in this repository.

## Project

`VentasBack`: ASP.NET Core Web API (.NET 10, controllers) + EF Core 10 + PostgreSQL 16 (local service, db `ventasdb`, port 5433). It is the backend of the "Ventas" demo of David's Angular portfolio (repo `ddmartinezpro/ddmartinezpro.github.io`, local folder `C:\Users\LENOVO\Desktop\David\Work\RazamyPortfolio`; the API contract the front expects is in Anexo A of its `docs/plan-implementacion.md`). Domain names are in Spanish.

This repo is also a **hands-on backend course** for David: `docs/curso/README.md` is the plan, workflow, rubric and progress table. Read it before doing anything here.

## Commands

```powershell
dotnet tool restore                                  # local dotnet-ef (dotnet-tools.json)
dotnet build
dotnet run --project VentasBack                      # http://localhost:5297, docs at /scalar
dotnet run --project VentasBack -- --reseed          # wipe + fake data (Bogus), Development only
dotnet ef migrations list --project VentasBack
```

The connection string lives in user-secrets (`ConnectionStrings:DefaultConnection`), never in appsettings. Never print it.

## Course rules (important)

- **David writes the exercise code.** Do not implement exercises (E*.*) or fix incidents (INC-*) for him, and do not give full solutions; give graduated hints when asked.
- **Reviews** ("revisa E1.1"): read the PR diff (`gh pr diff`, or `git diff main...ej/E1.1-*`), run it, and write `docs/curso/revisiones/E1.1.md` with the rubric from the course README (✅/⚠️/❌ per criterion, grade 0–10, must-fix vs suggestions, line references). Update the progress table. Be honest and specific; praise what is genuinely good.
- **Replicas**: when an exercise is the "model" for repeated CRUDs (e.g. E3.1 → EstadoVentas, CategoriaProductos, Proveedores), Claude implements the replicas in its own PR after the model is merged.
- **Module content**: advanced/expert module summaries are written when David reaches them, following the format of modules 1–3 (Objetivos, Resumen, Errores típicos, Autoevaluación, Ejercicios, Para profundizar). Create one GitHub issue per exercise when a module starts (labels `ejercicio`, `modulo-N`).
- **Incidents**: some existing bugs are deliberately left in the code as future incidents, and their causes must not be revealed in the repo, issues or docs before David solves them. The private list lives in engram (topic `curso-backend/incidencias`). Publish an incident as an issue (label `incidencia`) with symptoms only when its module is reached.
- `gh` on this machine defaults to a work account through the `GITHUB_TOKEN` env var; run gh for this repo as `env -u GITHUB_TOKEN gh ...` (account `ddmartinezpro`). The repo's local git config uses the same trick as credential helper.
