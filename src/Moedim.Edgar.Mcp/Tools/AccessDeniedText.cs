using Moedim.Edgar.Client;

namespace Moedim.Edgar.Mcp.Tools;

/// <summary>
/// Actionable tool output for SEC access denials, shared by all tool classes.
/// </summary>
internal static class AccessDeniedText
{
    public static string For(SecEdgarAccessDeniedException ex)
    {
        if (ex.IsUndeclaredAutomatedTool)
        {
            return "Error: SEC denied access to an undeclared automated tool; set EDGAR_APP_NAME / EDGAR_EMAIL.";
        }

        return ex.BlockedUntil is { } blockedUntil
            ? FormattableString.Invariant($"Error: SEC rate-limited this client until {blockedUntil:u}")
            : "Error: SEC rate-limited this client. Retry later.";
    }
}
