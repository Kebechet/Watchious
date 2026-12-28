using Microsoft.Extensions.AI;
using Watchious.Essentials;

namespace Watchious.FoundationModels;

internal sealed class PrivateCloudCompute(IModelBackend backend) : IPrivateCloudCompute
{
    public bool IsAvailable => Status == PrivateCloudComputeStatus.Available;

    public PrivateCloudComputeStatus Status => backend.Status;

    public PrivateCloudComputeQuota GetQuota()
    {
        ThrowIfNotSupported(Status);
        return backend.GetQuota();
    }

    public void ShowQuotaOptions()
    {
        ThrowIfNotSupported(Status);
        backend.ShowQuotaOptions();
    }

    public IChatClient CreateChatClient()
    {
        return new PrivateCloudComputeChatClient(backend);
    }

    internal static void ThrowIfNotSupported(PrivateCloudComputeStatus status)
    {
        if (status == PrivateCloudComputeStatus.NotSupported)
        {
            throw new FeatureNotSupportedException("Apple's model on Private Cloud Compute is there on an Apple Watch only.");
        }

        if (status == PrivateCloudComputeStatus.DeviceNotEligible)
        {
            throw new FeatureNotSupportedException("This watch, its iPhone or the region has no Apple Intelligence.");
        }
    }
}
