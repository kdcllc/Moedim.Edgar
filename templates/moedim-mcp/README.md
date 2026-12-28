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
# dotnet run --project src/My.Mcp.Server/My.Mcp.Server.csproj
```

## What’s included

- .github workflows (CI and publish)
- Claude Code agents, skills and rules (`.claude/`) plus `.mcp.json`
- .config/dotnet-tools.json
- .vscode settings and MCP config wired to the generated project
- Directory.Build.props, Directory.Packages.props, GitVersion.yml, .gitignore, LICENSE
- Sample MCP server project (Program, Tools, .mcp/server.json, README, QUICKSTART)
- Central package management with ModelContextProtocol and hosting/logging packages
