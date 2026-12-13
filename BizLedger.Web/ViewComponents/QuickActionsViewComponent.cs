using System.Security.Claims;
using BizLayer.AppModel;
using BizLayer.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace BizLedger.Web.ViewComponents;

/// <summary>
/// Quick action buttons. An action is shown only when the user can open its menu row: locked
/// menus, menus under a locked main menu and pages of a locked module are not in the permission
/// list, so they never get a button. Entry actions also need the Add right.
/// The dashboard shows every action, grouped; the top-bar panel shows the main ones.
/// </summary>
public sealed class QuickActionsViewComponent : ViewComponent
{
    private const string DashboardContainer = "dashboard-quick-action-grid";

    private static readonly QuickActionDefinition[] Definitions =
    {
        // Sell & buy
        new("Sell & Buy", "New Sale", "Make a sale bill", "/Billing/Bill/Create?billType=SALE",
            "bi bi-cart-plus", "sale", true, true, "New Sale Bill", "Sales Voucher"),
        new("Sell & Buy", "New Purchase", "Bill for goods bought", "/Billing/Bill/Create?billType=PURCHASE",
            "bi bi-cart3", "purchase", true, true, "New Purchase Bill", "Purchase Voucher"),
        new("Sell & Buy", "Sale Return", "Customer gave goods back", "/Billing/Bill/Create?billType=SALE_RETURN",
            "bi bi-arrow-counterclockwise", "sale", true, false, "Sale Return - Credit Note"),
        new("Sell & Buy", "Purchase Return", "Goods sent back to vendor", "/Billing/Bill/Create?billType=PURCHASE_RETURN",
            "bi bi-arrow-clockwise", "purchase", true, false, "Purchase Return - Debit Note"),

        // Money
        new("Money", "Money Received", "Customer paid you", "/Accounting/Voucher/Create?voucherType=RECEIPT",
            "bi bi-cash-coin", "money-in", true, true, "Money Received", "Receipt"),
        new("Money", "Money Paid", "You paid someone", "/Accounting/Voucher/Create?voucherType=PAYMENT",
            "bi bi-cash", "money-out", true, true, "Money Paid", "Payment"),
        new("Money", "Add Expense", "Rent, electricity, salary...", "/Accounting/Voucher/QuickExpense/Index",
            "bi bi-receipt", "money-out", true, true, "Quick Expense Entry", "Expenses"),
        new("Money", "Other Income", "Income other than sales", "/Accounting/Voucher/QuickIncome/Index",
            "bi bi-cash-stack", "money-in", true, false, "Quick Other Income Entry"),
        new("Money", "Cash to Bank", "Deposit cash in bank", "/Accounting/Voucher/Create?voucherType=CONTRA&menu=Bank%20Deposit%20Entry",
            "bi bi-bank", "bank", true, false, "Bank Deposit (Cash to Bank)", "Bank Deposit Entry"),
        new("Money", "Bank to Cash", "Withdraw cash from bank", "/Accounting/Voucher/Create?voucherType=CONTRA&menu=Bank%20Withdrawal%20Entry",
            "bi bi-arrow-left-right", "bank", true, false, "Bank Withdrawal (Bank to Cash)", "Bank Withdrawal Entry"),
        new("Money", "Collect Udhar", "Money customers owe you", "/Customer/Udhar/Index",
            "bi bi-person-exclamation", "money-in", false, true, "Customer Udhar - Money to Receive"),
        new("Money", "Pay Vendor Udhar", "Money you owe vendors", "/Vendor/Udhar/Index",
            "bi bi-receipt-cutoff", "money-out", false, false, "Vendor Udhar - Money to Pay"),

        // Stock & items
        new("Stock & Items", "Stock Entry", "Add or adjust stock", "/Stocks/Stock/Entry",
            "bi bi-boxes", "stock", true, true, "Stock Adjustment / Opening", "Stock Journal"),
        new("Stock & Items", "Add Product", "New item to sell", "/Item/Product/Index",
            "bi bi-box-seam", "stock", true, false, "Product Master", "Product"),
        new("Stock & Items", "Stock Report", "What is in stock now", "/Stocks/Stock/Index",
            "bi bi-building", "stock", false, false, "Stock Register", "Stock Journal Register"),

        // People
        new("People", "Add Customer", "New customer", "/Parties/Party/Index",
            "bi bi-person-plus", "people", true, false, "Customers"),
        new("People", "Add Vendor", "New supplier", "/Vendor/Party/Index",
            "bi bi-shop", "people", true, true, "Add / Manage Vendors", "Add Vendor"),
        new("People", "Add Partner", "Business partner", "/Partner/Partner/Create",
            "bi bi-people", "people", true, false, "Add / Manage Partners", "Add Partner"),
        new("People", "Add Distributor", "New distributor", "/Distributor/Party/Create",
            "bi bi-truck", "people", true, false, "Add / Manage Distributors", "Add Distributor"),
        new("People", "Attendance", "Staff present today", "/HRM/Attendance/Index",
            "bi bi-person-check", "people", true, false, "Attendance"),

        // Car
        new("Car", "Car Trip", "Trip and income", "/Fleet/Fleet/Trips",
            "bi bi-car-front", "car", true, false, "Car Trip & Income", "Car Trip"),
        new("Car", "Car Expense", "Fuel, repair, driver pay", "/Fleet/Fleet/Expenses",
            "bi bi-fuel-pump", "car", true, false, "Car Expense & Driver Pay", "Car Expense"),

        // Reports
        new("Reports", "Profit & Loss", "Did I make money?", "/Reports/Reports/Index?ReportType=profit-loss",
            "bi bi-graph-up", "report", false, true, "Profit & Loss", "Profit And Loss"),
        new("Reports", "Day Book", "Everything entered today", "/Reports/Reports/Index?ReportType=day-book",
            "bi bi-book", "report", false, false, "Day Book"),
        new("Reports", "Cash Book", "Cash in and out", "/Reports/Reports/Index?ReportType=cash-book",
            "bi bi-wallet2", "report", false, false, "Cash Book"),
        new("Reports", "GST Summary", "GST to pay this month", "/Reports/Gst/Index?ReportType=GSTR3B",
            "bi bi-file-earmark-text", "report", false, false, "GSTR-3B Summary")
    };

    private readonly IUserAdminService _userAdminService;

    public QuickActionsViewComponent(IUserAdminService userAdminService)
    {
        _userAdminService = userAdminService;
    }

    public async Task<IViewComponentResult> InvokeAsync(string containerClass = "erp-quick-grid")
    {
        var principal = HttpContext.User;
        if (!int.TryParse(principal.FindFirst("companyId")?.Value, out var companyId)
            || !int.TryParse(principal.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var userId))
        {
            throw new InvalidOperationException("The authenticated user is missing company or user identity claims.");
        }

        var permissions = await _userAdminService.GetPermissionsAsync(companyId, userId);
        var dashboardActions = string.Equals(containerClass, DashboardContainer, StringComparison.Ordinal);
        var items = Build(permissions, dashboardActions);

        ViewData["ContainerClass"] = containerClass;
        ViewData["Grouped"] = dashboardActions;
        return View(items);
    }

    /// <summary>The actions this permission list allows (all of them, or only the main ones).</summary>
    public static IReadOnlyList<QuickActionItem> Build(
        IReadOnlyList<MenuPermissionInfo> permissions,
        bool allActions)
    {
        var items = new List<QuickActionItem>();
        foreach (var action in Definitions)
        {
            if (!allActions && !action.Main)
            {
                continue;
            }

            var menu = permissions.FirstOrDefault(permission =>
                permission.CanView
                && (!action.NeedsAdd || permission.CanAdd)
                && action.MenuNames.Any(name =>
                    string.Equals(permission.MenuName, name, StringComparison.OrdinalIgnoreCase)));
            if (menu is null)
            {
                continue;
            }

            items.Add(new QuickActionItem(
                action.Label,
                action.Url,
                action.IconClass,
                allActions ? $"dashboard-action dashboard-action-{action.Tone}" : "",
                allActions ? "" : $"erp-quick-{action.Tone}",
                action.Group,
                action.Hint));
        }

        return items;
    }

    private sealed record QuickActionDefinition(
        string Group,
        string Label,
        string Hint,
        string Url,
        string IconClass,
        string Tone,
        bool NeedsAdd,
        bool Main,
        params string[] MenuNames);

    public sealed record QuickActionItem(
        string Label,
        string Url,
        string IconClass,
        string LinkClass,
        string IconModifier,
        string Group = "",
        string Hint = "");
}
