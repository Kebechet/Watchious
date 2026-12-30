using System.Text.Json;
using Shouldly;
using Xunit;

namespace Watchious.Core.Tests;

// tests/budgets.json, which .github/scripts/budgets.py compares with what CI measured.
public class BudgetTests
{
    [Fact]
    public void EveryBudget_HasALimitAndAReason()
    {
        // Arrange
        var file = Path.Combine(HostCoverageTests.FindRepositoryRoot(), "tests", "budgets.json");
        using var budgets = JsonDocument.Parse(File.ReadAllText(file));

        // Assert
        foreach (var budget in budgets.RootElement.EnumerateObject())
        {
            budget.Value.GetProperty("what").GetString().ShouldNotBeNullOrWhiteSpace(budget.Name);
            budget.Value.GetProperty("reason").GetString().ShouldNotBeNullOrWhiteSpace(budget.Name);
            budget.Value.GetProperty("unit").GetString().ShouldBeOneOf("MB", "s", "times");
            budget.Value.GetProperty("limit").GetDouble().ShouldBeGreaterThan(0, budget.Name);
        }
    }
}
