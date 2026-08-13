namespace JobFinder.Infrastructure.LinkedIn.Client;

/// <summary>
/// Resultado bruto (ainda não parseado) de uma chamada de tool ao LinkedIn MCP.
/// </summary>
/// <param name="IsError">Indica se o servidor MCP sinalizou a chamada como erro (`isError`).</param>
/// <param name="RawText">
/// Texto concatenado de todos os blocos de conteúdo do tipo "text" retornados pela tool.
/// Este texto é, em si, uma string JSON (ver docs/linkedin-mcp/*.json) que deve ser
/// desserializada pelos parsers — nunca deve ser exposto fora de JobFinder.Infrastructure.
/// </param>
public sealed record LinkedInMcpToolResult(bool IsError, string? RawText);
