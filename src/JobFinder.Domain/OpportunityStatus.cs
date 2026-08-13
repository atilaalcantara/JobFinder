namespace JobFinder.Domain;

/// <summary>
/// Status do ciclo de vida de uma oportunidade dentro da aplicação.
///
/// Preparado para as fases futuras (Telegram/scoring), mas nesta fase somente
/// <see cref="Discovered"/> é efetivamente utilizado.
/// </summary>
public enum OpportunityStatus
{
    /// <summary>Encontrada pelo discovery pipeline. Único status usado nesta fase.</summary>
    Discovered,

    /// <summary>Notificada ao usuário (ex: via Telegram). Não implementado ainda.</summary>
    Notified,

    /// <summary>Salva/favoritada explicitamente pelo usuário. Não implementado ainda.</summary>
    Saved,

    /// <summary>Usuário já se candidatou. Não implementado ainda.</summary>
    Applied,

    /// <summary>Descartada explicitamente pelo usuário. Não implementado ainda.</summary>
    Ignored,
}
