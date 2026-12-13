using BizLayer.ViewModel;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizLedger.Web.Areas.Master.Controllers;

[Area("Master")]
[Authorize]
public sealed class BackupController : Controller
{
    private readonly IWebHostEnvironment _environment;

    public BackupController(IWebHostEnvironment environment)
    {
        _environment = environment;
    }

    [HttpGet]
    [RequireMenuAccess("backup", MenuAccessOperation.View)]
    public IActionResult Index() => View(new BackupStatusViewModel
    {
        Environment = _environment.EnvironmentName
    });
}
