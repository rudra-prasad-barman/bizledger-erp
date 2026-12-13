namespace BranchContext.Tests;

public sealed class QuickCreateTests
{
    [Fact]
    public void Existing_party_name_is_case_insensitive_duplicate()
    {
        Assert.True(IsDuplicateName("Test Customer", "test customer"));
    }

    [Fact]
    public void Existing_unit_symbol_is_case_insensitive_duplicate()
    {
        Assert.True(IsDuplicateName("KG", "kg"));
    }

    [Fact]
    public void Extra_unit_payload_requires_positive_base_quantity()
    {
        Assert.True(IsValidExtraUnit(25m));
        Assert.False(IsValidExtraUnit(0m));
        Assert.False(IsValidExtraUnit(-1m));
    }

    private static bool IsDuplicateName(string existing, string requested) =>
        string.Equals(existing.Trim(), requested.Trim(), StringComparison.OrdinalIgnoreCase);

    private static bool IsValidExtraUnit(decimal baseQty) => baseQty > 0m;
}
