using BizLayer.Services;
using DBLayer.Entities;
using Xunit;

namespace BranchContext.Tests;

public sealed class MenuTreeShopModeTests
{
    private static MenuEntity Parent(int id, string name, int code, int order) =>
        new(id, name, null, null, code, 0, order);

    private static MenuEntity Child(int id, string name, int parentCode, int order, bool advanced) =>
        new(id, name, $"/Test/{id}/Index", null, null, parentCode, order, advanced);

    [Fact]
    public void Every_sub_menu_stays_under_its_own_main_menu()
    {
        var tree = MenuService.BuildTree(new[]
        {
            Parent(1, "Admin", 10, 10),
            Child(11, "Company Info", 10, 1, false),
            Child(12, "Password Master", 10, 11, true),
            Parent(2, "Partner", 30, 30),
            Child(21, "Add / Manage Partners", 30, 1, true),
            Parent(3, "HRM", 120, 120),
            Child(31, "Attendance", 120, 8, true)
        });

        Assert.Equal(new[] { "Admin", "Partner", "HRM" }, tree.Select(node => node.Name));
        Assert.Equal(new[] { 11, 12 }, tree[0].Children.Select(node => node.MenuId));
        Assert.Equal(new[] { 21 }, tree[1].Children.Select(node => node.MenuId));
        Assert.Equal(new[] { 31 }, tree[2].Children.Select(node => node.MenuId));
        // No extra group, and the shown text is the real menu name.
        Assert.All(tree.SelectMany(node => node.Children), child => Assert.Equal(child.Name, child.DisplayName));
    }

    [Fact]
    public void Sub_menus_follow_display_order_then_name()
    {
        var tree = MenuService.BuildTree(new[]
        {
            Parent(1, "Sale", 80, 80),
            Child(12, "Sale Register", 80, 2, false),
            Child(11, "New Sale Bill", 80, 1, false),
            Child(13, "Customers", 80, 2, true)
        });

        Assert.Single(tree);
        Assert.Equal(new[] { "New Sale Bill", "Customers", "Sale Register" }, tree[0].Children.Select(node => node.Name));
    }

    [Fact]
    public void Main_menu_without_visible_sub_menus_is_hidden()
    {
        var tree = MenuService.BuildTree(new[]
        {
            Parent(1, "Sale", 80, 80), Child(10, "New Sale Bill", 80, 1, false),
            Parent(2, "HRM", 120, 120)
        });

        Assert.Equal(new[] { "Sale" }, tree.Select(node => node.Name));
    }
}
