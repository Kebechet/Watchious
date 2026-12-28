namespace Watchious.FoundationModels;

/// <summary>How much of the day's questions the user has left. Apple gives no numbers.</summary>
public sealed class PrivateCloudComputeQuota
{
    /// <summary>Whether the model answers nothing more until ResetsAt.</summary>
    public bool IsLimitReached { get; init; }

    /// <summary>Whether only a few questions are left.</summary>
    public bool IsApproachingLimit { get; init; }

    /// <summary>When the user can ask again. Null when the watch doesn't know, or while the limit is far.</summary>
    public DateTimeOffset? ResetsAt { get; init; }

    /// <summary>Whether a larger iCloud+ plan has more, which IPrivateCloudCompute.ShowQuotaOptions offers.</summary>
    public bool CanBeRaised { get; init; }
}
