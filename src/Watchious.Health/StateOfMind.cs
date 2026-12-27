using Kebechet.Types.Health.Models.Metrics;

namespace Watchious.Health;

// HealthKit's HKStateOfMind, with its numbers. Kebechet.Types.Health has no types for it yet: https://github.com/Kebechet/Watchious/issues/@ISSUE@

/// <summary>How the user felt, as they told an app.</summary>
public class StateOfMindDto : HealthMetricBase
{
    /// <summary>Whether it is about a moment or about the whole day.</summary>
    public required StateOfMindKind Kind { get; init; }

    /// <summary>From -1, very unpleasant, to 1, very pleasant.</summary>
    public required double Valence { get; init; }

    /// <summary>The words that the user picked for it.</summary>
    public IReadOnlyList<StateOfMindLabel> Labels { get; init; } = [];

    /// <summary>What it has to do with.</summary>
    public IReadOnlyList<StateOfMindAssociation> Associations { get; init; } = [];
}

/// <summary>How the user feels, to save in Health.</summary>
public class StateOfMindWriteData : HealthWriteData
{
    /// <summary>Whether it is about a moment or about the whole day.</summary>
    public StateOfMindKind Kind { get; init; } = StateOfMindKind.MomentaryEmotion;

    /// <summary>From -1, very unpleasant, to 1, very pleasant.</summary>
    public required double Valence { get; init; }

    /// <summary>The words that the user picked for it.</summary>
    public IReadOnlyList<StateOfMindLabel> Labels { get; init; } = [];

    /// <summary>What it has to do with.</summary>
    public IReadOnlyList<StateOfMindAssociation> Associations { get; init; } = [];
}

/// <summary>What a state of mind is about.</summary>
public enum StateOfMindKind
{
    /// <summary>How the user feels right now.</summary>
    MomentaryEmotion = 1,

    /// <summary>How the user felt on the whole day.</summary>
    DailyMood = 2,
}

/// <summary>A word for a feeling.</summary>
public enum StateOfMindLabel
{
    /// <summary>Amazed.</summary>
    Amazed = 1,

    /// <summary>Amused.</summary>
    Amused = 2,

    /// <summary>Angry.</summary>
    Angry = 3,

    /// <summary>Anxious.</summary>
    Anxious = 4,

    /// <summary>Ashamed.</summary>
    Ashamed = 5,

    /// <summary>Brave.</summary>
    Brave = 6,

    /// <summary>Calm.</summary>
    Calm = 7,

    /// <summary>Content.</summary>
    Content = 8,

    /// <summary>Disappointed.</summary>
    Disappointed = 9,

    /// <summary>Discouraged.</summary>
    Discouraged = 10,

    /// <summary>Disgusted.</summary>
    Disgusted = 11,

    /// <summary>Embarrassed.</summary>
    Embarrassed = 12,

    /// <summary>Excited.</summary>
    Excited = 13,

    /// <summary>Frustrated.</summary>
    Frustrated = 14,

    /// <summary>Grateful.</summary>
    Grateful = 15,

    /// <summary>Guilty.</summary>
    Guilty = 16,

    /// <summary>Happy.</summary>
    Happy = 17,

    /// <summary>Hopeless.</summary>
    Hopeless = 18,

    /// <summary>Irritated.</summary>
    Irritated = 19,

    /// <summary>Jealous.</summary>
    Jealous = 20,

    /// <summary>Joyful.</summary>
    Joyful = 21,

    /// <summary>Lonely.</summary>
    Lonely = 22,

    /// <summary>Passionate.</summary>
    Passionate = 23,

    /// <summary>Peaceful.</summary>
    Peaceful = 24,

    /// <summary>Proud.</summary>
    Proud = 25,

    /// <summary>Relieved.</summary>
    Relieved = 26,

    /// <summary>Sad.</summary>
    Sad = 27,

    /// <summary>Scared.</summary>
    Scared = 28,

    /// <summary>Stressed.</summary>
    Stressed = 29,

    /// <summary>Surprised.</summary>
    Surprised = 30,

    /// <summary>Worried.</summary>
    Worried = 31,

    /// <summary>Annoyed.</summary>
    Annoyed = 32,

    /// <summary>Confident.</summary>
    Confident = 33,

    /// <summary>Drained.</summary>
    Drained = 34,

    /// <summary>Hopeful.</summary>
    Hopeful = 35,

    /// <summary>Indifferent.</summary>
    Indifferent = 36,

    /// <summary>Overwhelmed.</summary>
    Overwhelmed = 37,

    /// <summary>Satisfied.</summary>
    Satisfied = 38,
}

/// <summary>A part of life that a feeling has to do with.</summary>
public enum StateOfMindAssociation
{
    /// <summary>Community.</summary>
    Community = 1,

    /// <summary>Current events.</summary>
    CurrentEvents = 2,

    /// <summary>Dating.</summary>
    Dating = 3,

    /// <summary>Education.</summary>
    Education = 4,

    /// <summary>Family.</summary>
    Family = 5,

    /// <summary>Fitness.</summary>
    Fitness = 6,

    /// <summary>Friends.</summary>
    Friends = 7,

    /// <summary>Health.</summary>
    Health = 8,

    /// <summary>Hobbies.</summary>
    Hobbies = 9,

    /// <summary>Identity.</summary>
    Identity = 10,

    /// <summary>Money.</summary>
    Money = 11,

    /// <summary>Partner.</summary>
    Partner = 12,

    /// <summary>Self care.</summary>
    SelfCare = 13,

    /// <summary>Spirituality.</summary>
    Spirituality = 14,

    /// <summary>Tasks.</summary>
    Tasks = 15,

    /// <summary>Travel.</summary>
    Travel = 16,

    /// <summary>Work.</summary>
    Work = 17,

    /// <summary>Weather.</summary>
    Weather = 18,
}
