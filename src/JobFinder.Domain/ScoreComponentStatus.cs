namespace JobFinder.Domain;

/// <summary>
/// Estado de um componente do <see cref="JobOpportunityScore"/>. Permite que consumidores
/// futuros (ex: mensagens do Telegram) montem explicações sem reinterpretar números.
/// </summary>
public enum ScoreComponentStatus
{
    /// <summary>Correspondência forte entre a vaga e o perfil.</summary>
    Matched,

    /// <summary>Correspondência parcial (ex: senioridade um nível acima/abaixo do alvo).</summary>
    Partial,

    /// <summary>A vaga informa um requisito claro, mas o perfil não o atende.</summary>
    Missing,

    /// <summary>A vaga não forneceu evidência suficiente para avaliar este componente.</summary>
    Unknown,

    /// <summary>A vaga não impôs nenhum requisito estruturado para este componente (ex: sem preferred skills).</summary>
    NotApplicable,

    /// <summary>Incompatibilidade forte e confirmada (ex: stack principal divergente, país não elegível).</summary>
    Incompatible,
}
