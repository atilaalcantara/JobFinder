using OllamaSharp;
using OllamaSharp.Models;
using OllamaSharp.Models.Chat;

namespace JobFinder.UnitTests.Analysis;

/// <summary>
/// Fake mínimo de <see cref="IOllamaApiClient"/> para testar <c>OllamaJobOpportunityAnalyzer</c>
/// sem depender de um servidor Ollama real. Só implementa <see cref="ChatAsync"/> (o único
/// método realmente usado pelo adapter); os demais membros da interface não são exercitados
/// nesse fluxo e lançam <see cref="NotSupportedException"/> se chamados por engano.
/// </summary>
internal sealed class FakeOllamaApiClient : IOllamaApiClient
{
    private readonly Func<ChatRequest, CancellationToken, Task<string>> _respond;

    public FakeOllamaApiClient(Func<ChatRequest, CancellationToken, Task<string>> respond)
    {
        _respond = respond;
    }

    public FakeOllamaApiClient(string jsonResponse)
        : this((_, _) => Task.FromResult(jsonResponse))
    {
    }

    /// <summary>Última request recebida por <see cref="ChatAsync"/>, para inspeção pelos testes.</summary>
    public ChatRequest? LastRequest { get; private set; }

    public Uri Uri => new("http://fake-ollama/");

    public string SelectedModel { get; set; } = string.Empty;

    public async IAsyncEnumerable<ChatResponseStream?> ChatAsync(
        ChatRequest request,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        LastRequest = request;

        var content = await _respond(request, cancellationToken).ConfigureAwait(false);

        yield return new ChatResponseStream
        {
            Model = request.Model,
            Message = new Message(ChatRole.Assistant, content),
            Done = true,
        };
    }

    public Task CopyModelAsync(CopyModelRequest request, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public IAsyncEnumerable<CreateModelResponse> CreateModelAsync(CreateModelRequest request, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public Task DeleteModelAsync(DeleteModelRequest request, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public Task<EmbedResponse> EmbedAsync(EmbedRequest request, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public IAsyncEnumerable<GenerateResponseStream?> GenerateAsync(GenerateRequest request, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public Task<string> GetVersionAsync(CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public Task<bool> IsBlobExistsAsync(string digest, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public Task<bool> IsRunningAsync(CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public Task<IEnumerable<Model>> ListLocalModelsAsync(CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public Task<IEnumerable<RunningModel>> ListRunningModelsAsync(CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public IAsyncEnumerable<PullModelResponse> PullModelAsync(PullModelRequest request, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public Task PushBlobAsync(string digest, byte[] bytes, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public IAsyncEnumerable<PushModelResponse> PushModelAsync(PushModelRequest request, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public Task<ShowModelResponse> ShowModelAsync(ShowModelRequest request, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();
}
