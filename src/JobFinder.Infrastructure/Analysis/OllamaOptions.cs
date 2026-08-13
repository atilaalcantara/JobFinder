namespace JobFinder.Infrastructure.Analysis;

/// <summary>
/// Configuração tipada (Options Pattern) do provedor de IA (Ollama). Mapeia a seção
/// "AI:Ollama" do appsettings.json. Nenhum valor é hardcoded na implementação.
/// </summary>
public sealed class OllamaOptions
{
    public const string SectionName = "AI:Ollama";

    /// <summary>Endpoint HTTP do servidor Ollama local (ex: http://127.0.0.1:11434).</summary>
    public required string Endpoint { get; set; }

    /// <summary>Nome do modelo a usar (ex: "gemma4:e2b-it-qat").</summary>
    public required string Model { get; set; }

    /// <summary>
    /// Habilita "thinking"/reasoning do modelo. O benchmark do projeto mostrou que
    /// <see langword="false"/> é mais rápido (~28s vs ~96s por classificação) E com melhor
    /// qualidade/Structured Output — portanto é o valor padrão de produção, não uma otimização opcional.
    /// </summary>
    public bool Think { get; set; }

    /// <summary>Temperatura de amostragem. 0 para saída determinística/factual (padrão de produção).</summary>
    public float Temperature { get; set; }

    /// <summary>Tamanho da janela de contexto (num_ctx).</summary>
    public int ContextSize { get; set; } = 4096;

    /// <summary>Timeout por análise. Hardware ARM de produção é mais lento que o benchmark local.</summary>
    public int TimeoutSeconds { get; set; } = 120;

    /// <summary>Total attempts for a failed model call. Keep this low because inference is expensive.</summary>
    public int MaxAttempts { get; set; } = 1;

    /// <summary>Delay between model-call attempts.</summary>
    public int RetryDelaySeconds { get; set; } = 10;
}
