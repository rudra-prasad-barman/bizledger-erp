using System.Security.Claims;
using DBLayer.Common.Base;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Npgsql;
using NpgsqlTypes;

namespace BizLedger.Web.Common;

public sealed class PermissionFilter : IAsyncAuthorizationFilter
{
    private static readonly HashSet<string> SupportedActions = new(StringComparer.Ordinal)
    {
        "VIEW",
        "ADD",
        "UPDATE",
        "DELETE",
        "EXPORT",
        "APPROVE"
    };

    private readonly int _menuId;
    private readonly string _action;
    private readonly BaseAdo _ado;

    public PermissionFilter(int menuId, string action, BaseAdo ado)
    {
        if (menuId <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(menuId));
        }

        var normalizedAction = action?.Trim().ToUpperInvariant();
        if (normalizedAction is null || !SupportedActions.Contains(normalizedAction))
        {
            throw new ArgumentException("The permission action is not supported.", nameof(action));
        }

        _menuId = menuId;
        _action = normalizedAction;
        _ado = ado;
    }

    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        var principal = context.HttpContext.User;
        if (!int.TryParse(principal.FindFirstValue("companyId"), out var companyId) ||
            !int.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var userId) ||
            companyId <= 0 ||
            userId <= 0)
        {
            context.Result = new ForbidResult();
            return;
        }

        var hasPermission = await _ado.ExecuteScalarAsync<bool>(
            "SELECT fn_get_user_right(@companyId, @userId, @menuId, @action)",
            parameters =>
            {
                parameters.Add(new NpgsqlParameter("companyId", NpgsqlDbType.Integer) { Value = companyId });
                parameters.Add(new NpgsqlParameter("userId", NpgsqlDbType.Integer) { Value = userId });
                parameters.Add(new NpgsqlParameter("menuId", NpgsqlDbType.Integer) { Value = _menuId });
                parameters.Add(new NpgsqlParameter("action", NpgsqlDbType.Text) { Value = _action });
            },
            context.HttpContext.RequestAborted);

        if (!hasPermission)
        {
            context.Result = new ForbidResult();
        }
    }
}
