using System.Diagnostics;
using System.Security.Claims;
using BizLayer.AppModel;
using BizLayer.Interfaces;
using BizLayer.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;

namespace BizLedger.Web.Controllers
{
    [Authorize]
    public class HomeController : Controller
    {
        private readonly ILogger<HomeController> _logger;
        private readonly IDashboardService _dashboardService;
        private readonly IUserAdminService _userAdminService;
        private readonly IBranchContextService _branchContextService;

        public HomeController(
            ILogger<HomeController> logger,
            IDashboardService dashboardService,
            IUserAdminService userAdminService,
            IBranchContextService branchContextService)
        {
            _logger = logger;
            _dashboardService = dashboardService;
            _userAdminService = userAdminService;
            _branchContextService = branchContextService;
        }

        public async Task<IActionResult> Index(string? bCode)
        {
            if (!TryIdentity(out var companyId, out var userId))
            {
                ViewData["MenuPermissions"] = Array.Empty<MenuPermissionInfo>();
                return View();
            }

            ViewData["MenuPermissions"] = await _userAdminService.GetPermissionsAsync(companyId, userId);
            ViewData["BranchContext"] = await _branchContextService.GetAsync(companyId, userId, bCode);
            return View();
        }

        [HttpGet]
        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public async Task<IActionResult> DashboardData(
            string range = "THIS_MONTH",
            DateOnly? from = null,
            DateOnly? to = null,
            string? bCode = null)
        {
            if (!TryIdentity(out var companyId, out var userId))
            {
                return StatusCode(StatusCodes.Status403Forbidden, new
                {
                    message = "A valid company and user identity are required.",
                    code = "IDENTITY_REQUIRED"
                });
            }
            if (!ModelState.IsValid)
            {
                return BadRequest(new
                {
                    message = "Dates must use the ISO format yyyy-MM-dd.",
                    code = "INVALID_DATE"
                });
            }

            try
            {
                var branchContext = await _branchContextService.GetAsync(companyId, userId, bCode);
                var permissions = await _dashboardService.GetPermissionsAsync(companyId, userId);
                var data = await _dashboardService.GetDataAsync(
                    companyId, permissions, range, from, to, branchContext.BCode);
                return Ok(data);
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { message = ex.Message, code = "INVALID_FILTER" });
            }
            catch (DashboardDataUnavailableException ex)
            {
                _logger.LogError(ex, "Dashboard data is unavailable for company {CompanyId}.", companyId);
                return UnprocessableEntity(new
                {
                    message = ex.Message,
                    code = "DASHBOARD_UNAVAILABLE"
                });
            }
        }

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            ViewBag.RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier;
            return View();
        }

        private bool TryIdentity(out int companyId, out int userId)
        {
            companyId = 0;
            userId = 0;
            return int.TryParse(User.FindFirstValue("companyId"), out companyId)
                && int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out userId)
                && companyId > 0
                && userId > 0;
        }
    }
}
