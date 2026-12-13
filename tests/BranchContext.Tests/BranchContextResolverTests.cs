using DBLayer.Entities;

namespace BranchContext.Tests;

public sealed class BranchContextResolverTests
{
    private static readonly BranchOptionRecord[] Branches =
    [
        new(1, "BR-A", "Head Office"),
        new(2, "BR-B", "North")
    ];

    [Fact]
    public void NormalUserCannotOverrideAssignedBranch()
    {
        var result = BranchContextResolver.Resolve(
            "USER", 1, "BR-A", "BR-B", Branches);

        Assert.False(result.CanSelectBranch);
        Assert.Equal("BR-A", result.BCode);
        Assert.Equal(1, result.BranchId);
        Assert.Equal(new[] { "BR-A" }, result.Branches.Select(branch => branch.BCode));
    }

    [Theory]
    [InlineData("ADMIN")]
    [InlineData("HEAD OFFICE")]
    public void BranchSelectorsMayChooseAnyActiveBranch(string role)
    {
        var result = BranchContextResolver.Resolve(
            role, null, null, "BR-B", Branches);

        Assert.True(result.CanSelectBranch);
        Assert.Equal("BR-B", result.BCode);
        Assert.Equal(2, result.BranchId);
        Assert.Equal(new[] { null, "BR-A", "BR-B" }, result.Branches.Select(branch => branch.BCode));
    }

    [Fact]
    public void BranchSelectorDefaultsToAllBranches()
    {
        var result = BranchContextResolver.Resolve(
            "ADMIN", null, null, null, Branches);

        Assert.Null(result.BCode);
        Assert.Null(result.BranchId);
        Assert.Equal("All Branches", result.BranchName);
        Assert.Null(result.Branches[0].BCode);
    }

    [Fact]
    public void BranchSelectorRejectsUnknownBranch()
    {
        Assert.Throws<ArgumentException>(() =>
            BranchContextResolver.Resolve("ADMIN", null, null, "999", Branches));
    }

    [Fact]
    public void NormalUserMustHaveAnActiveAssignedBranch()
    {
        Assert.Throws<InvalidOperationException>(() =>
            BranchContextResolver.Resolve("USER", 3, "BR-C", "BR-A", Branches));
    }
}
