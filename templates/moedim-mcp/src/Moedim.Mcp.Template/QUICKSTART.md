# Quickstart

1. Install tools

```bash
dotnet tool restore
```

2. Restore & run

```bash
dotnet restore
dotnet run --project src/Moedim.Mcp.Template/Moedim.Mcp.Template.csproj
```

3. Wire MCP client

- VS Code: use .vscode/mcp.json entry for Moedim.Mcp.Template
- Other clients: configure stdio command `dotnet run --project src/Moedim.Mcp.Template/Moedim.Mcp.Template.csproj`
