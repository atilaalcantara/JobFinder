namespace JobFinder.Application.Analysis;

/// <summary>Par de mensagens (system + user) prontas para enviar ao modelo, para uma oportunidade específica.</summary>
public sealed record JobAnalysisPrompt(string SystemPrompt, string UserPrompt);
