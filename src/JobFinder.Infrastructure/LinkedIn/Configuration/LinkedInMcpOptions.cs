namespace JobFinder.Infrastructure.LinkedIn.Configuration;

/// <summary>
/// Configuração tipada (Options Pattern) para o LinkedIn MCP.
/// Mapeia a seção "LinkedInMcp" do appsettings.json — nunca deve ser hardcoded
/// dentro da implementação do cliente.
/// </summary>
public sealed class LinkedInMcpOptions
{
    public const string SectionName = "LinkedInMcp";

    /// <summary>
    /// Endpoint Streamable HTTP do servidor LinkedIn MCP.
    /// Desenvolvimento local: http://127.0.0.1:8080/mcp.
    /// </summary>
    public required string Endpoint { get; set; }

    /// <summary>Maximum time allowed for one MCP tool invocation.</summary>
    public int ToolTimeoutSeconds { get; set; } = 300;

    /// <summary>Total attempts for transient transport, timeout, and browser-busy failures.</summary>
    public int MaxAttempts { get; set; } = 3;

    /// <summary>Base delay used by the bounded linear retry policy.</summary>
    public int RetryDelaySeconds { get; set; } = 10;
}
