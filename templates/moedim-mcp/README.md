# Moedim MCP Server Template

A full-repo starter for building Model Context Protocol (MCP) servers with .NET. Includes .github, .config, .vscode, GitVersion, central package management, and a sample MCP server project with basic tools.

## Usage

```bash
# install the template locally from the repo root
# dotnet new install ./templates

# scaffold a new MCP server repo
# dotnet new moedim-mcp -n MyMcpServer \
#   --Author "Your Name" \
#   --Company "Your Company" \
#   --RepositoryUrl "https://github.com/your/repo" \
#   --PackageDescription "My MCP server" \
#   --PackageId "My.Mcp.Server" \
#   --ServerName "io.github.yourname/mcp-server" \
#   --ServerVersion "1.0.0"

# restore and run
# cd MyMcpServer
# dotnet restore
# dotnet run --project src/MyMcpServer/MyMcpServer.csproj
```

## What’s included

- .github workflows: CI (build, test, CHANGELOG check) and publish (NuGet push plus a GitHub Release)
- `.github/scripts/` (`changelog-section.sh`, `create-release.sh`) and `CHANGELOG.md`
- Solution file `Moedim.Mcp.Template.sln` (renamed to `<name>.sln` by `-n`)
- Claude Code agents, skills and rules (`.claude/`) plus `.mcp.json`
- .config/dotnet-tools.json
- .vscode settings and MCP config wired to the generated project
- Directory.Build.props, Directory.Packages.props, GitVersion.yml, .gitignore, LICENSE
- Sample MCP server project (Program, Tools, .mcp/server.json, README, QUICKSTART)
- Central package management with ModelContextProtocol and hosting/logging packages

## Branching and releases

- Branches: `master` plus short-lived `feature/*` branches; there is no development branch. Open pull requests against `master`.
- Publishing: a push to `master` that changes packaged inputs (`src/`, `Directory.*.props`, `GitVersion.yml`, the publish workflow) or a manual `workflow_dispatch` runs the publish workflow. It builds, tests, packs and pushes to NuGet.
- GitHub Releases: after a successful publish, `.github/scripts/create-release.sh` creates a release for the version, with notes taken from the matching `## [x.y.z]` section of `CHANGELOG.md` (generated notes when there is no section).
- Changelog check: a pull request that changes `src/` or `samples/` must also change `CHANGELOG.md`. Add the `skip-changelog` label to bypass the check.
- NuGet trusted publishing: set the `NUGET_USER` repository variable, and in the nuget.org trusted publishing policy leave the Environment field empty (not `*`), because the publish job does not use a GitHub environment.
