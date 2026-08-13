namespace JobFinder.Domain;

/// <summary>
/// Origem de uma oportunidade de vaga descoberta pela aplicação.
/// </summary>
public enum JobSource
{
    /// <summary>Vaga descoberta a partir de uma publicação (post) do LinkedIn.</summary>
    LinkedInPost,

    /// <summary>Vaga descoberta a partir do LinkedIn Jobs (search_jobs / get_job_details).</summary>
    LinkedInJob,
}
