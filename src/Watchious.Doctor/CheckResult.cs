namespace Watchious.Doctor;

public enum CheckOutcome
{
    Passed,

    /// <summary>Worth knowing, but a build works without it.</summary>
    Note,
    Failed,
}

/// <param name="Area">The part of the output it belongs to, such as ".NET" or "Wear OS".</param>
/// <param name="Text">What is there or, for a failed check, what is wrong and how to fix it.</param>
/// <param name="Code">The number of the WATCHIOUS diagnostic that the build would fail with, or the doctor's own.</param>
public sealed record CheckResult(string Area, CheckOutcome Outcome, string Text, string Code = CheckResult.DoctorCode)
{
    public const string DoctorCode = "025";

    public static CheckResult Passed(string area, string text)
    {
        return new CheckResult(area, CheckOutcome.Passed, text);
    }

    public static CheckResult Note(string area, string text)
    {
        return new CheckResult(area, CheckOutcome.Note, text);
    }

    public static CheckResult Failed(string area, string text, string code = DoctorCode)
    {
        return new CheckResult(area, CheckOutcome.Failed, text, code);
    }
}
