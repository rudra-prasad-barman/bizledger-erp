using System.Reflection;
using System.Security.Claims;
using BizLayer.AppModel;
using BizLayer.Interfaces;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.WebUtilities;

namespace BizLedger.Web.Filters;

public sealed class MenuAccessFilter : IAsyncActionFilter
{
    private const string PermissionCacheKey = "BizLedger.Web.CurrentMenuPermissions";
    private readonly string _feature;
    private readonly MenuAccessOperation _operation;
    private readonly IUserAdminService _userAdminService;

    public MenuAccessFilter(
        string feature,
        MenuAccessOperation operation,
        IUserAdminService userAdminService)
    {
        _feature = feature;
        _operation = operation;
        _userAdminService = userAdminService;
    }

    public async Task OnActionExecutionAsync(
        ActionExecutingContext context,
        ActionExecutionDelegate next)
    {
        var user = context.HttpContext.User;
        if (!int.TryParse(user.FindFirstValue("companyId"), out var companyId) ||
            !int.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var userId) ||
            companyId <= 0 ||
            userId <= 0)
        {
            context.Result = new ForbidResult();
            return;
        }

        if (context.HttpContext.Items[PermissionCacheKey] is not IReadOnlyList<MenuPermissionInfo> permissions)
        {
            permissions = await _userAdminService.GetPermissionsAsync(companyId, userId);
            context.HttpContext.Items[PermissionCacheKey] = permissions;
        }

        var menuName = await ResolveMenuNameAsync(_feature, context);
        var permission = permissions.FirstOrDefault(item =>
            string.Equals(item.MenuName, menuName, StringComparison.OrdinalIgnoreCase));
        if (permission is null && LegacyMenuNames.TryGetValue(menuName, out var currentName))
        {
            permission = permissions.FirstOrDefault(item =>
                string.Equals(item.MenuName, currentName, StringComparison.OrdinalIgnoreCase));
        }
        if (permission is null)
        {
            permission = await ResolvePermissionByEndpointAsync(permissions, context);
        }

        if (permission is null ||
            !permission.CanView ||
            !HasPermission(permission, _operation, context))
        {
            context.Result = new ForbidResult();
            return;
        }

        context.HttpContext.Items[typeof(MenuPermissionInfo)] = permission;
        if (context.Controller is Controller controller)
        {
            controller.ViewData["MenuPermission"] = permission;
        }

        await next();
    }

    // Menu rows renamed by later scripts (18-21, 26): an old name resolves to the current menu row,
    // otherwise pages such as /Partner/Partner/Create match several rows by endpoint and are denied.
    private static readonly IReadOnlyDictionary<string, string> LegacyMenuNames =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["Add Partner"] = "Add / Manage Partners",
            ["Add Distributor"] = "Add / Manage Distributors",
            ["Add Vendor"] = "Add / Manage Vendors",
            ["Add / Manage Customers"] = "Customers",
            ["Company Profile"] = "Financial Year Master",
            ["Stock Entry"] = "Stock Journal",
            ["Accounts"] = "Voucher Register",
            ["Cost Centre Master"] = "Ledger",
            ["Payment Mode Master"] = "Ledger",
            ["Tax Rate Master"] = "GST Tax Slabs",
            // Duplicate rows hidden by script 37 (same page, two names): hidden name -> kept name.
            ["Ledgers"] = "Ledger",
            ["Group"] = "Account Groups",
            ["Product"] = "Product Master",
            ["Partner Investment Report"] = "Partner Investment",
            ["Stock Adjustment / Opening"] = "Stock Journal",
            ["Stock Register"] = "Stock Journal Register",
            ["Purchase Voucher"] = "New Purchase Bill",
            ["Sales Voucher"] = "New Sale Bill",
            ["Sale Register"] = "Sales Register",
            ["Money Received"] = "Receipt",
            ["Money Paid"] = "Payment",
            ["Bank Deposit (Cash to Bank)"] = "Bank Deposit Entry",
            ["Bank Withdrawal (Bank to Cash)"] = "Bank Withdrawal Entry",
            ["Adjustment Entry"] = "Journal",
            ["Profit And Loss"] = "Profit & Loss",
            ["Car Trip"] = "Car Trip & Income",
            ["Car Expense"] = "Car Expense & Driver Pay"
        };

    private static async Task<MenuPermissionInfo?> ResolvePermissionByEndpointAsync(
        IReadOnlyList<MenuPermissionInfo> permissions,
        ActionExecutingContext context)
    {
        var candidates = new List<(MenuPermissionInfo Permission, int Specificity)>();

        foreach (var permission in permissions)
        {
            var specificity = await GetEndpointSpecificityAsync(permission, context);
            if (specificity is null)
            {
                continue;
            }

            candidates.Add((permission, specificity.Value));
        }

        if (candidates.Count == 0)
        {
            return null;
        }

        var ordered = candidates.OrderByDescending(candidate => candidate.Specificity).Take(2).ToArray();
        return ordered.Length == 1 || ordered[0].Specificity > ordered[1].Specificity
            ? ordered[0].Permission
            : null;
    }

    private static async Task<int?> GetEndpointSpecificityAsync(
        MenuPermissionInfo permission,
        ActionExecutingContext context)
    {
        if (string.IsNullOrWhiteSpace(permission.Endpoint) ||
            !permission.Endpoint.StartsWith("/", StringComparison.Ordinal) ||
            permission.Endpoint.StartsWith("//", StringComparison.Ordinal))
        {
            return null;
        }

        var currentPath = (context.HttpContext.Request.Path.Value ?? "/").TrimEnd('/');
        var endpoint = new Uri(new Uri("https://tally.local"), permission.Endpoint);
        var endpointPath = endpoint.AbsolutePath.TrimEnd('/');
        var actionSeparator = endpointPath.LastIndexOf('/');
        var controllerPath = actionSeparator > 0 ? endpointPath[..actionSeparator] : endpointPath;
        if (!string.Equals(currentPath, endpointPath, StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(currentPath, controllerPath, StringComparison.OrdinalIgnoreCase) &&
            !currentPath.StartsWith(controllerPath + "/", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var requiredQuery = QueryHelpers.ParseQuery(endpoint.Query);
        foreach (var required in requiredQuery)
        {
            var current = await ReadValueAsync(context, required.Key, required.Key);
            if (!required.Value.All(expected =>
                    string.Equals(current, expected, StringComparison.OrdinalIgnoreCase)))
            {
                return null;
            }
        }

        return (string.Equals(currentPath, endpointPath, StringComparison.OrdinalIgnoreCase) ? 100000 : 0)
            + requiredQuery.Count * 1000
            + endpointPath.Length;
    }

    private static bool HasPermission(
        MenuPermissionInfo permission,
        MenuAccessOperation operation,
        ActionExecutingContext context) =>
        operation switch
        {
            MenuAccessOperation.View => permission.CanView,
            MenuAccessOperation.Add => permission.CanAdd,
            MenuAccessOperation.Update => permission.CanUpdate,
            MenuAccessOperation.Delete => permission.CanDelete,
            MenuAccessOperation.Export => permission.CanExport,
            MenuAccessOperation.Approve => permission.CanApprove,
            MenuAccessOperation.AddOrUpdate => HasAddOrUpdatePermission(permission, context),
            _ => false
        };

    private static bool HasAddOrUpdatePermission(
        MenuPermissionInfo permission,
        ActionExecutingContext context)
    {
        var id = ReadValue(context, "id") ?? ReadValue(context, "Id");
        return long.TryParse(id, out var entityId) && entityId > 0
            ? permission.CanUpdate
            : permission.CanAdd;
    }

    private static async Task<string> ResolveMenuNameAsync(
        string feature,
        ActionExecutingContext context)
    {
        var action = context.RouteData.Values["action"]?.ToString() ?? string.Empty;
        var value = string.Empty;

        switch (feature)
        {
            case "bill":
                value = await ReadValueAsync(context, "menu", "Menu");
                if (string.Equals(value, "BILL OF SUPPLY WITH E-WAY BILL", StringComparison.OrdinalIgnoreCase))
                {
                    return "Sales Register";
                }
                value = await ReadValueAsync(context, "billType", "BillType");
                var billLabel = value switch
                {
                    "PURCHASE" => "Purchase",
                    "PURCHASE_RETURN" => "Purchase Return - Debit Note",
                        "SALE" => "Sale",
                    "SALE_RETURN" => "Sale Return - Credit Note",
                    _ => string.Empty
                };
                return string.IsNullOrEmpty(billLabel)
                    ? string.Empty
                    : value is "SALE_RETURN" or "PURCHASE_RETURN"
                        ? billLabel
                    : string.Equals(action, "Create", StringComparison.OrdinalIgnoreCase)
                            ? value == "SALE" ? "New Sale Bill" : "New Purchase Bill"
                            : value == "SALE" ? "Sale Register" : "Purchase Register";
            case "voucher":
                value = await ReadValueAsync(context, "menu", "Menu");
                if (value is "BANK DEPOSIT ENTRY" or "BANK WITHDRAWAL ENTRY")
                {
                    return value == "BANK DEPOSIT ENTRY" ? "Bank Deposit Entry" : "Bank Withdrawal Entry";
                }
                if (value == "VOUCHER REGISTER")
                {
                    return "Accounts";
                }
                value = await ReadValueAsync(context, "voucherType", "VoucherType");
                return value switch
                {
                    "RECEIPT" => "Receipt",
                    "PAYMENT" => "Payment",
                    "CONTRA" => "Bank Deposit Entry",
                    "JOURNAL" => "Journal",
                    _ => string.Empty
                };
            case "party":
                value = await ReadValueAsync(context, "partyType", "PartyType");
                return value == "VENDOR" ? "Add Vendor" : value == "CUSTOMER" ? "Customers" : string.Empty;
            case "partner":
                return action switch
                {
                    "ICard" => "Partner ICard Print",
                    "Investment" or "PostInvestment" => "Partner Investment",
                    _ => "Add Partner"
                };
            case "distributor":
                return "Add Distributor";
            case "distributor-icard":
                return "Distributor ICard Print";
            case "vendor":
                return "Add Vendor";
            case "customer-udhar":
                return "Customer Udhar - Money to Receive";
            case "customer-party":
                return "Add / Manage Customers";
            case "vendor-udhar":
                return "Vendor Udhar - Money to Pay";
            case "quick-expense":
                return "Quick Expense Entry";
            case "quick-income":
                return "Quick Other Income Entry";
            case "gst-report":
                if (string.Equals(action, "Index", StringComparison.OrdinalIgnoreCase))
                {
                    value = await ReadValueAsync(context, "ReportType", "reportType");
                    return value.ToUpperInvariant() switch
                    {
                        "GSTR1" => "GSTR-1 Report",
                        "GSTR2" => "GSTR-2 Purchase GST",
                        "GSTR3B" => "GSTR-3B Summary",
                        _ => string.Empty
                    };
                }
                return action switch
                {
                    "Gstr1" => "GSTR-1 Report",
                    "Gstr2" => "GSTR-2 Purchase GST",
                    "Gstr3b" => "GSTR-3B Summary",
                    _ => string.Empty
                };
            case "gst-config":
                return "GST Settings";
            case "tax-rate":
                return "GST Tax Slabs";
            case "item":
                value = await ReadValueAsync(context, "stockMode", "StockMode");
                if (value is "OPENING" or "ADJUSTMENT")
                {
                    return "Stock Entry";
                }

                value = await ReadValueAsync(context, "itemType", "ItemType");
                if (value == "RAW_MATERIAL" || action == "RawMaterial")
                {
                    return "Raw Materials";
                }
                return "Product Master";
            case "item-master":
                return action switch
                {
                    "Category" or "SaveCategory" => "Category",
                    "SubCategory" or "SaveSubCategory" => "SubCategory",
                    "ProductRawMaterial" or "SaveProductRawMaterial" => "Bill of Materials",
                    "JarStock" or "SaveJarStock" => "Company Jar Stock",
                    _ => string.Empty
                };
            case "opening-stock":
                return "Stock Entry";
            case "stock-adjustment":
                return "Stock Entry";
            case "stocks":
                return action switch
                {
                    "Entry" => "Stock Journal",
                    "Index" => "Stock Journal Register",
                    _ => string.Empty
                };
            case "fleet":
                value = await ReadValueAsync(context, "menu", "Menu");
                if (value is "VEHICLE COMPLIANCE" or "CAR COMPLIANCE")
                {
                    return "Car Compliance";
                }
                return action switch
                {
                    "Trips" or "TripData" or "CreateTrip" => "Car Trip & Income",
                    "Expenses" or "ExpenseData" or "CreateExpense" => "Car Expense & Driver Pay",
                    "Profitability" => "Car Profitability",
                    "Compliance" => "Car Compliance",
                    _ => "Car Master"
                };
            case "loan":
                value = await ReadValueAsync(context, "menu", "Menu");
                return value == "CAR LOAN EMI" || action is "Emi" or "PostEmi"
                    or "EmiList"
                    ? "Car Loan EMI"
                    : "Car Loan Master";
            case "master":
                return await ResolveMasterMenuAsync(context, action);
            case "users":
                if (action is "MenuPermissions" or "TypePermissions")
                {
                    return "Menu Permission";
                }

                return "User Master";
            case "passwords":
                return "Password Master";
            case "company":
                value = await ReadValueAsync(context, "section", "Section");
                if (value == "SEQUENCES")
                {
                    return "Voucher Numbering";
                }
                return "Company Info";
            case "admin":
                return action switch
                {
                    "Branch" or "SaveBranch" => "Branch Master",
                    "UserType" or "SaveUserType" => "UserType Master",
                    "Designation" or "SaveDesignation" => "Designation Master",
                    "AccountsGroup" or "SaveAccountsGroup" => "Group",
                    "CodeSequence" or "SaveCodeSequence" => "Voucher Numbering",
                    _ => string.Empty
                };
            case "financial-year":
                return "Company Profile";
            case "branding":
                return "Branding";
            case "portfolio":
                return "Portfolio";
            case "backup":
                return "Backup";
            case "audit":
                return "Audit Log";
            case "bank-reconciliation":
                return "Bank Reconciliation";
            case "reports":
                return ResolveReportMenu(await ReadValueAsync(context, "reportType", "ReportType"));
            case "hrm-department":
                return "Department Master";
            case "hrm-employee":
                return "Employee Registration";
            case "hrm-salary":
                return "Employee Salary";
            case "hrm-punch":
                return "In Out Time";
            case "hrm-attendance":
                return "Attendance";
            case "hrm-salary-generate":
                return "Salary Generate";
            case "hrm-salary-payment":
                return "Salary Payment";
            default:
                return string.Empty;
        }
    }

    private static async Task<string> ResolveMasterMenuAsync(
        ActionExecutingContext context,
        string action)
    {
        var section = action switch
        {
            "Ledger" => "ledger",
            "CostCenter" => "cost",
            "TaxRate" => "tax",
            "PaymentMode" => "payment",
            "Bank" => "bank",
            _ => await ReadValueAsync(context, "section", "Section")
        };
        return section.ToLowerInvariant() switch
        {
            "ledger" => "Ledger",
            "group" => "Group",
            "cost" => "Cost Centre Master",
            "tax" => "Tax Rate Master",
            "payment" => "Payment Mode Master",
            "bank" => "Bank Account",
            _ => string.Empty
        };
    }

    private static string ResolveReportMenu(string reportType) =>
        reportType.ToLowerInvariant() switch
        {
            "" => "Day Book",
            "day-book" => "Day Book",
            "ledger" => "Ledger Report",
            "trial-balance" => "Trial Balance",
            "profit-loss" => "Profit And Loss",
            "balance-sheet" => "Balance Sheet",
            "stock-summary" => "Stock Availability Report",
            "sale-register" => "Sale Entry Report",
            "sales-daily" => "Sales Daily Report",
            "partner-investment" => "Partner Investment Report",
            "cash-book" => "Cash Book",
            "bank-book" => "Bank Book",
            "stock-register" => "Stock Register",
            "hsn" or "gstr1-b2b" => "GSTR-1 Report",
            "gst-summary" => "GSTR-3B Summary",
            "receivable-aging" or "party-outstanding" => "Customer Udhar - Money to Receive",
            _ => string.Empty
        };

    private static async Task<string> ReadValueAsync(
        ActionExecutingContext context,
        string argumentName,
        string propertyName)
    {
        var value = ReadValue(context, argumentName);
        if (value is not null)
        {
            return value.ToUpperInvariant();
        }

        value = ReadValue(context, propertyName);
        if (value is not null)
        {
            return value.ToUpperInvariant();
        }

        if (context.HttpContext.Request.Query.TryGetValue(argumentName, out var queryValue))
        {
            return queryValue.ToString().ToUpperInvariant();
        }

        if (context.HttpContext.Request.HasFormContentType)
        {
            var form = await context.HttpContext.Request.ReadFormAsync();
            if (form.TryGetValue(argumentName, out var formValue))
            {
                return formValue.ToString().ToUpperInvariant();
            }
        }

        return string.Empty;
    }

    private static string? ReadValue(ActionExecutingContext context, string name)
    {
        foreach (var argument in context.ActionArguments)
        {
            if (string.Equals(argument.Key, name, StringComparison.OrdinalIgnoreCase))
            {
                return Convert.ToString(argument.Value, System.Globalization.CultureInfo.InvariantCulture);
            }

            var property = argument.Value?.GetType().GetProperty(
                name,
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.IgnoreCase);
            if (property is not null)
            {
                return Convert.ToString(
                    property.GetValue(argument.Value),
                    System.Globalization.CultureInfo.InvariantCulture);
            }
        }

        if (context.RouteData.Values.TryGetValue(name, out var routeValue))
        {
            return Convert.ToString(routeValue, System.Globalization.CultureInfo.InvariantCulture);
        }

        return null;
    }
}
