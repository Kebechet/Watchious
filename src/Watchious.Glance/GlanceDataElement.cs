namespace Watchious.Glance;

// A GlanceElement in the watch's file.
internal abstract record GlanceDataElement
{
    public string? Icon { get; set; }

    public string? AppleSymbol { get; set; }

    public string? MaterialIcon { get; set; }

    public string? Image { get; set; }

    protected static TData WithIconOf<TData>(GlanceElement element, TData data)
        where TData : GlanceDataElement
    {
        data.Icon = element.Icon?.ToString();
        data.AppleSymbol = element.AppleSymbol;
        data.MaterialIcon = element.MaterialIcon;
        data.Image = element.Image;
        return data;
    }
}
