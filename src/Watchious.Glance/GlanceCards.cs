using Microsoft.Extensions.DependencyInjection;

namespace Watchious.Glance;

internal sealed class GlanceCards(
    IServiceProvider services, IGlanceSurface surface, IReadOnlyList<string>? declaredIds, bool updatesAllAtStart = false)
    : GlanceContents(services, surface, services.GetServices<GlanceCardRegistration>().Select(registration => registration.Id), updatesAllAtStart),
        IGlanceCards
{
    private const int MostRows = 3;
    private const int MostButtons = 2;

    private readonly Dictionary<string, GlanceCardRegistration> _registrations =
        services.GetServices<GlanceCardRegistration>().ToDictionary(registration => registration.Id);

    // The ids of the project's <WatchiousGlanceCard> items. The watch knows its cards without starting the app, so they are in the build.
    public static IReadOnlyList<string>? AllOfTheProject { get; } =
        (AppContext.GetData("Watchious.GlanceCards") as string)?.Split(',', StringSplitOptions.RemoveEmptyEntries);

    protected override string Noun => "card";

    protected override string AddMethod => nameof(WatchiousAppBuilderExtensions.AddGlanceCard);

    protected override string ProviderName => nameof(IGlanceCardProvider);

    protected override IEnumerable<string>? DeclaredIds => declaredIds;

    protected override async Task<string> CreateDataAsync(
        string id, IServiceProvider services, string stamp, TimeProvider time, CancellationToken cancellationToken)
    {
        var provider = _registrations[id].CreateProvider(services);
        var cards = await provider.GetCardsAsync(cancellationToken);
        foreach (var card in cards)
        {
            Check(id, card);
        }

        return GlanceCardData.Create(stamp, cards, time.GetUtcNow()).ToJson();
    }

    // The watches have no room for more, and would leave it out without a word.
    private static void Check(string id, GlanceCard card)
    {
        if (card.Rows.Count > MostRows)
        {
            throw Mistake($"has {card.Rows.Count} rows. A card has room for {MostRows}");
        }

        if (card.Buttons.Count > MostButtons)
        {
            throw Mistake($"has {card.Buttons.Count} buttons. A card has room for {MostButtons}");
        }

        if (card.Rows.Count > 0 && (card.Body is not null || card.Value is not null))
        {
            throw Mistake("has Rows and a Body or a Value. A card shows only one of them");
        }

        if (card.ValueText is not null && card.Value is null)
        {
            throw Mistake("has a ValueText without a Value. A text without a ring is the card's Body");
        }

        if (card.Value is not null && !IsRange(card.Value.Value, card.From, card.Through))
        {
            throw Mistake("needs a Value that is a number, and a Through that is greater than From");
        }

        InvalidOperationException Mistake(string problem)
        {
            return new InvalidOperationException($"The card \"{id}\" {problem}.");
        }
    }
}
