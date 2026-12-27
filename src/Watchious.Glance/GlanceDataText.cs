namespace Watchious.Glance;

// Text has {0} in the place of the time that is left until End, or has passed since Start. Times are milliseconds since 1970, in UTC.
internal sealed record GlanceDataText(string Text, long? End, long? Start)
{
    public static GlanceDataText? Create(GlanceText? text)
    {
        return text is null
            ? null
            : new GlanceDataText(text.Text, text.End?.ToUnixTimeMilliseconds(), text.Start?.ToUnixTimeMilliseconds());
    }
}
