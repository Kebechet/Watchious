namespace Watchious.FoundationModels;

/// <summary>Whether Apple's model on Private Cloud Compute answers, or why it doesn't.</summary>
public enum PrivateCloudComputeStatus
{
    /// <summary>The model answers.</summary>
    Available,

    /// <summary>The watch, the paired iPhone or the region has no Apple Intelligence.</summary>
    DeviceNotEligible,

    /// <summary>The watch can't reach the model yet, such as while Apple Intelligence is turned off. It can be there later.</summary>
    NotReady,

    /// <summary>A Wear OS watch, the preview, live mode or a test, which never have it.</summary>
    NotSupported,
}
