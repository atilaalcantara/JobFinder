namespace JobFinder.Infrastructure.LinkedIn.Client;

/// <summary>
/// Erro ao comunicar com o LinkedIn MCP (conexão indisponível, tool inválida,
/// resposta inesperada). Encapsula a exceção original do transporte/SDK MCP para
/// não deixar tipos de terceiros vazarem para quem consome <see cref="ILinkedInMcpClient"/>.
/// </summary>
public sealed class LinkedInMcpException : Exception
{
    public LinkedInMcpException(string message, Exception? innerException = null)
        : base(message, innerException)
    {
    }
}
