using Microsoft.AspNetCore.Mvc;

namespace BizLedger.Web.Common;

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = false, Inherited = true)]
public sealed class PermissionFilterAttribute : TypeFilterAttribute
{
    public PermissionFilterAttribute(int menuId, string action)
        : base(typeof(PermissionFilter))
    {
        Arguments = new object[] { menuId, action };
    }
}
