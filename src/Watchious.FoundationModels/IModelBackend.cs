namespace Watchious.FoundationModels;

// The platform's side of PrivateCloudCompute.
internal interface IModelBackend
{
    PrivateCloudComputeStatus Status { get; }

    PrivateCloudComputeQuota GetQuota();

    void ShowQuotaOptions();

    // Throws a PrivateCloudComputeException when the answer fails.
    IAsyncEnumerable<ModelAnswer> AskAsync(ModelRequest request, CancellationToken cancellationToken);
}

// The answer so far, all of its text each time.
internal sealed record ModelAnswer(string Text)
{
    // Only the last one has it.
    public ModelUsage? Usage { get; init; }

    // The model waits for the results of these functions, and what it thought before. Only the last answer can have them.
    public IReadOnlyList<ModelCall>? Calls { get; init; }

    public IReadOnlyList<ModelThought>? Thoughts { get; init; }

    // The model, or Apple's guardrails, didn't want to answer.
    public bool IsRefused { get; init; }
}

internal sealed record ModelUsage(int Input, int CachedInput, int Output, int Reasoning);

internal sealed class UnavailableModel : IModelBackend
{
    public PrivateCloudComputeStatus Status => PrivateCloudComputeStatus.NotSupported;

    public PrivateCloudComputeQuota GetQuota()
    {
        throw new NotSupportedException();
    }

    public void ShowQuotaOptions()
    {
        throw new NotSupportedException();
    }

    public IAsyncEnumerable<ModelAnswer> AskAsync(ModelRequest request, CancellationToken cancellationToken)
    {
        throw new NotSupportedException();
    }
}
