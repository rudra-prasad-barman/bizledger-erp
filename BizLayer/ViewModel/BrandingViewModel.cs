using System.ComponentModel.DataAnnotations;

namespace BizLayer.ViewModel;

public sealed class BrandingViewModel
{
    public string LogoUrl { get; set; } = "/img/default-logo.png";
    public string BackgroundUrl { get; set; } = "/img/default-login-bg.png";

    [Range(typeof(decimal), "0", "1")]
    public decimal OverlayOpacity { get; set; } = 0.15m;

    public bool ResetLogo { get; set; }
    public bool ResetBackground { get; set; }
}

public sealed class BackupStatusViewModel
{
    public string Environment { get; set; } = "Development";
    public string ScheduleStatus { get; set; } = "Not configured";
    public int RetentionDays { get; set; } = 30;
    public string RestoreTestStatus { get; set; } = "Pending";
}
