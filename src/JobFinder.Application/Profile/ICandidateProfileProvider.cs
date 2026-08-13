using JobFinder.Domain;

namespace JobFinder.Application.Profile;

/// <summary>
/// Fonte do perfil profissional do candidato (ver <c>config/profile.json</c>).
/// A implementação concreta (JobFinder.Infrastructure) resolve o caminho, lê o arquivo,
/// desserializa, valida e devolve o modelo forte de domínio — nenhum detalhe de
/// filesystem/JSON deve vazar para quem consome esta interface.
///
/// Não mantém cache permanente: cada chamada pode reler o arquivo, permitindo que o
/// perfil seja editado sem recompilar/reiniciar a aplicação.
/// </summary>
public interface ICandidateProfileProvider
{
    /// <exception cref="CandidateProfileValidationException">
    /// Arquivo ausente, vazio, com JSON inválido, ou com dados semanticamente inválidos.
    /// </exception>
    Task<CandidateProfile> GetAsync(CancellationToken cancellationToken = default);
}
