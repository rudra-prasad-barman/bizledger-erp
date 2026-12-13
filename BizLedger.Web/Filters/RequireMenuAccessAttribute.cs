using Microsoft.AspNetCore.Mvc;

namespace BizLedger.Web.Filters;

public enum MenuAccessOperation
{
    View,
    Add,
    Update,
    Delete,
    Export,
    Approve,
    AddOrUpdate
}

[AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = true)]
public sealed class RequireMenuAccessAttribute : TypeFilterAttribute
{
    public RequireMenuAccessAttribute(string feature, MenuAccessOperation operation)
        : base(typeof(MenuAccessFilter))
    {
        Arguments = new object[] { feature, operation };
    }
}
