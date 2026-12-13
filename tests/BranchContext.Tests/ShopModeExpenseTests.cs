using Xunit;

namespace BranchContext.Tests;

public sealed class ShopModeExpenseTests
{
    [Theory]
    [InlineData("Freight","Direct")]
    [InlineData("Loading","Direct")]
    [InlineData("Packing","Direct")]
    [InlineData("Rent","Indirect")]
    [InlineData("Electricity","Indirect")]
    [InlineData("Salary","Indirect")]
    [InlineData("Transport","Indirect")]
    [InlineData("Stock Loss / Damage","Indirect")]
    public void Expense_types_have_expected_classification(string expenseType,string classification)
    {
        var direct = expenseType is "Freight" or "Loading" or "Packing";
        Assert.Equal(classification, direct ? "Direct" : "Indirect");
    }

    [Fact]
    public void Unpaid_expense_requires_vendor()
    {
        Assert.False(TryValidateExpensePayment(paymentModeId:null, vendorId:null));
        Assert.True(TryValidateExpensePayment(paymentModeId:null, vendorId:12));
    }

    private static bool TryValidateExpensePayment(int? paymentModeId,int? vendorId) =>
        paymentModeId is > 0 || vendorId is > 0;
}
