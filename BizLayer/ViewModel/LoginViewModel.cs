using System.ComponentModel.DataAnnotations;
using BizLayer.AppModel;

namespace BizLayer.ViewModel;

public sealed class LoginViewModel
{
    [Range(1, int.MaxValue)]
    public int CompanyId { get; set; }

    public IReadOnlyList<LoginCompanyInfo> Companies { get; set; } =
        Array.Empty<LoginCompanyInfo>();
}
