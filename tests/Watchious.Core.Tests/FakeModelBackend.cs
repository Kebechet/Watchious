using System.Runtime.CompilerServices;
using Watchious.FoundationModels;

namespace Watchious.Core.Tests;

internal sealed class FakeModelBackend : IModelBackend
{
    public PrivateCloudComputeStatus Status { get; set; } = PrivateCloudComputeStatus.Available;

    public PrivateCloudComputeQuota Quota { get; set; } = new();

    public int QuotaOptionsShown { get; private set; }

    public ModelRequest? Request { get; private set; }

    public IReadOnlyList<ModelAnswer> Answers { get; set; } = [];

    // When the model goes on with the results of functions.
    public IReadOnlyList<ModelAnswer> AnswersAfterCalls { get; set; } = [];

    public Exception? Failure { get; set; }

    public PrivateCloudComputeQuota GetQuota()
    {
        return Quota;
    }

    public void ShowQuotaOptions()
    {
        QuotaOptionsShown++;
    }

    public async IAsyncEnumerable<ModelAnswer> AskAsync(ModelRequest request, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        Request = request;
        foreach (var answer in request.Prompt is null ? AnswersAfterCalls : Answers)
        {
            await Task.Yield();
            cancellationToken.ThrowIfCancellationRequested();
            yield return answer;
        }

        if (Failure is not null)
        {
            throw Failure;
        }
    }
}
