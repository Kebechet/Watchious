using Shouldly;
using Watchious.Garmin;
using Watchious.Protocol;
using Xunit;

namespace Watchious.Core.Tests.Garmin;

// The rows that the pages of the golden files give, which have every attribute of every control.
public class GarminScreenTests
{
    [Fact]
    public void EveryControl_HasARowOrIsKnownToHaveNone()
    {
        // Arrange
        var withoutRow = new SortedSet<string>(StringComparer.Ordinal);

        // Act
        foreach (var (_, root) in GoldenPages())
        {
            GarminScreenBuilder.Build(root, null, type => withoutRow.Add(type));
        }

        // Assert
        withoutRow.Except(GarminScreenBuilder.WithoutRow)
            .ShouldBeEmpty("a new control needs a row in GarminScreenBuilder, or a place in WithoutRow and in docs/setup-garmin.md");
        GarminScreenBuilder.WithoutRow.Except(withoutRow).ShouldBeEmpty("these have a row, or are no controls any more");
    }

    [Fact]
    public void EveryRowThatDoesSomething_HasAnActionAndAnIdOfItsOwn()
    {
        foreach (var (name, root) in GoldenPages())
        {
            var screen = GarminScreenBuilder.Build(root, null, _ => { });

            var ids = screen.Rows.Select(row => row.Id).OfType<string>().ToList();
            ids.ShouldBeUnique($"in {name}");
            ids.ShouldAllBe(id => screen.Actions.ContainsKey(id), $"in {name}");
            screen.Rows.ShouldAllBe(row => row.Text.Length > 0, $"in {name}");
        }
    }

    // After a broken batch, the tree refuses all others until it gets the whole page again, as the other hosts do.
    [Fact]
    public void BrokenBatch_IsMadeGoodByTheNextWholePage()
    {
        // Arrange
        var tree = new GarminTree();
        var page = GoldenFile.Parse(GoldenFile.Read("button"))[0].Patches;
        var change = new PatchWriter();
        change.Begin();
        change.SetText(1, "New");

        // Act
        Should.Throw<Exception>(() => tree.Apply(page.AsSpan(0, page.Length / 2)));
        var refused = Should.Throw<InvalidOperationException>(() => tree.Apply(change.WrittenSpan));
        tree.Apply(page);

        // Assert
        refused.Message.ShouldContain("An earlier batch failed");
        GarminScreenBuilder.Build(tree.Root, null, _ => { }).Rows.ShouldNotBeEmpty();
    }

    private static IEnumerable<(string Name, GarminNode Root)> GoldenPages()
    {
        foreach (var name in GoldenFile.Names)
        {
            var tree = new GarminTree();
            foreach (var batch in GoldenFile.Parse(GoldenFile.Read(name)))
            {
                if (batch.Tree.Count == 0)
                {
                    Should.Throw<Exception>(() => tree.Apply(batch.Patches), $"in {name}");
                    continue;
                }

                tree.Apply(batch.Patches);
                yield return (name, tree.Root);
            }
        }
    }
}
