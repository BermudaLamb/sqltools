# Releasing the packages

The libraries are published to nuget.org as the `SqlTools.QueryBreakdown*` packages. A release is a version tag on the Gitea repo `bermudalamb/sqltools`; nothing is packed or pushed by hand.

## How it works

```mermaid
flowchart LR
    A[push to sql-utilities main] -->|publish-sqltools.yml| B[bermudalamb/sqltools on Gitea]
    B -->|push mirror| C[private GitHub repo]
    D[vX.Y.Z tag on sqltools] -->|push mirror| C
    C -->|publish-nuget.yml| E[nuget.org]
```

1. **Every push to `main` of sql-utilities** runs the Gitea workflow `.gitea/workflows/publish-sqltools.yml`. It takes the tracked files, leaves out the playground app, CI (`.gitea/`, `scripts/`), `.claude/`, the playground's Docker and compose files, `docs/design`, `docs/ops` and `docs/archive/superpowers`, takes the playground's projects out of the solution, checks that what's left builds, and pushes it to `bermudalamb/sqltools` as one commit, `Sync with main at <sha>`.
2. **A Gitea push mirror** copies `sqltools`, its branches and tags, to a private GitHub repo.
3. **A `vX.Y.Z` tag** reaching GitHub runs the GitHub Actions workflow `.github/workflows/publish-nuget.yml`. It:
   - checks the tag is a version, `v` then `1.2.3` or `1.2.3-beta.1`, and fails otherwise;
   - restores, builds and tests `SqlTools.QueryBreakdown.sln` in Release, with the tag's version (`-p:Version`, without the `v`);
   - packs every package, with `.snupkg` symbol packages;
   - signs in to nuget.org with trusted publishing (`NuGet/login`, through GitHub's OIDC token; the repository secret `NUGET_USER` is the nuget.org account's user name). There's no API key to keep or renew;
   - pushes the packages with `--skip-duplicate`, so a version that's already on nuget.org is left as it is.

The version comes only from the tag. The `<Version>` in each `.csproj` isn't used for a release.

## Making a release

1. Merge what's going in to `main` of sql-utilities.
2. **Check the sync.** In sql-utilities' Actions on Gitea, the **Publish SqlTools** run for the latest `main` commit must have succeeded, and its log must say `Published <sha> to bermudalamb/sqltools.` or `sqltools already matches main.`. A run that only warns that `SQLTOOLS_PUBLISH_TOKEN` isn't set published nothing. `sqltools`' latest commit should be `Sync with main at <sha>` for that commit. Tag before the sync has finished and the packages are built from the code before it.
3. **Tag it.** In `bermudalamb/sqltools` on Gitea, **Releases** › **New Release**: a new tag `vX.Y.Z` on `main`, a title, and the release notes. **Publish Release** creates the tag. The tag must start with `v`: `1.2.3` alone isn't a version tag and publishes nothing.
4. **Check the publish.** Once the mirror has copied the tag, the **Publish to NuGet** run appears in the GitHub repo's Actions. When it succeeds, the packages are on nuget.org, though nuget.org can take a few minutes to index and show them.

Use [SemVer](https://semver.org/): a breaking change to a public API needs a new major version (or, before 1.0, a new minor version).

## When something goes wrong

- **The sync failed.** Fix it on sql-utilities `main`; the next push runs it again. **Publish SqlTools** can also be run by hand (`workflow_dispatch`).
- **The publish failed before pushing**, for example a failing test. Fix it on `main`, wait for the sync, and tag a new version. The failed tag's version was never published.
- **The publish failed part way.** Run **Publish to NuGet** by hand on GitHub (`workflow_dispatch`) with the same tag. `--skip-duplicate` skips the packages that made it, and pushes the rest.
- **A published version is wrong.** nuget.org doesn't let a version be replaced. Unlist it on nuget.org if it shouldn't be used, and release a new version.

## Changing the publish workflow

Edit `.github/workflows/publish-nuget.yml` in sql-utilities. The sync copies `.github` to `sqltools` on every push to `main`, so an edit made in `sqltools` or on GitHub is overwritten. Trusted publishing on nuget.org is set up for the GitHub repo and this workflow's file name, so renaming the file means changing the policy on nuget.org too.

## What's published

| Package | Project |
|---|---|
| `SqlTools.QueryBreakdown` | `src/SqlTools.SqlBreakdown` |
| `SqlTools.QueryBreakdown.SqlServer` | `src/SqlTools.SqlServer` |
| `SqlTools.QueryBreakdown.PostgreSql` | `src/SqlTools.PostgreSql` |
| `SqlTools.QueryBreakdown.Snowflake` | `src/SqlTools.Snowflake` |
| `SqlTools.QueryBreakdown.Oracle` | `src/SqlTools.Oracle` |
| `SqlTools.QueryBreakdown.MySql` | `src/SqlTools.MySql` |
| `SqlTools.QueryBreakdown.MariaDb` | `src/SqlTools.MariaDb` |
| `SqlTools.QueryBreakdown.Sqlite` | `src/SqlTools.Sqlite` |
| `SqlTools.QueryBreakdown.BigQuery` | `src/SqlTools.BigQuery` |
| `SqlTools.QueryBreakdown.Redshift` | `src/SqlTools.Redshift` |
| `SqlTools.QueryBreakdown.SapAse` | `src/SqlTools.SapAse` |
| `SqlTools.QueryBreakdown.SqlAnywhere` | `src/SqlTools.SqlAnywhere` |
| `SqlTools.QueryBreakdown.LinqToSql` | `src/SqlTools.LinqToSql` |
| `SqlTools.QueryBreakdown.Markdown` | `src/SqlTools.Markdown` |
| `SqlTools.QueryBreakdown.EFCore` | `src/SqlTools.EFCore` |
| `SqlTools.QueryBreakdown.Query` | `src/SqlTools.Query` |
| `SqlTools.QueryBreakdown.Rules` | `src/SqlTools.Rules` |

All of them are released together, with the same version. Each package's README on nuget.org is the repository's [README.md](../README.md). The package's description, tags and `PackageReleaseNotes` come from its `.csproj`, and a release doesn't change them.

## Before a release, locally

The publish workflow builds and tests the solution itself, but the same commands find a problem sooner:

```bash
dotnet build SqlTools.QueryBreakdown.sln -c Release
dotnet test SqlTools.QueryBreakdown.sln -c Release --no-build
dotnet pack SqlTools.QueryBreakdown.sln -c Release --no-build -p:Version=1.2.3 -o ./artifacts
```

`dotnet pack` puts the `.nupkg` files in `./artifacts`, where you can open them or install one in a test project from a local source. The playground and the test projects aren't packable, so only the packages above are made.
