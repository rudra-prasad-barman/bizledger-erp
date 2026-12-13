using System.Security.Claims;
using BizLayer.Common.Base;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizLedger.Web.Common;

[Authorize]
[AutoValidateAntiforgeryToken]
public abstract class GenericCrudController<TModel> : Controller
    where TModel : BaseModel, new()
{
    private readonly IBaseCrudService<TModel> _service;

    protected GenericCrudController(IBaseCrudService<TModel> service)
    {
        _service = service;
    }

    protected virtual string EntityName => typeof(TModel).Name;

    [HttpGet]
    public virtual IActionResult Index() => View();

    [HttpGet]
    public virtual async Task<IActionResult> List(
        int draw = 1,
        int start = 0,
        int length = 25,
        [FromQuery(Name = "search[value]")] string? search = null,
        CancellationToken cancellationToken = default)
    {
        if (draw < 0 || start < 0 || length < 1 || length > 500)
        {
            return JsonResultHelper.Failure("Invalid list paging values.", "INVALID_PAGING");
        }
        if (!TryGetUserScope(out var companyId, out _))
        {
            return Forbid();
        }

        var page = start / length + 1;
        var result = await _service.ListAsync(companyId, page, length, search, cancellationToken);
        return Json(new
        {
            draw,
            recordsTotal = result.TotalCount,
            recordsFiltered = result.TotalCount,
            data = result.Items
        });
    }

    [HttpGet]
    public virtual IActionResult Create()
    {
        if (!TryGetUserScope(out var companyId, out _))
        {
            return Forbid();
        }

        return View(new TModel { CompanyId = companyId });
    }

    [HttpPost]
    public virtual async Task<IActionResult> Create(
        TModel model,
        CancellationToken cancellationToken = default)
    {
        if (!TryGetUserScope(out var companyId, out var userId))
        {
            return Forbid();
        }
        if (model is null)
        {
            return JsonResultHelper.Failure("The submitted model is missing.", "INVALID_MODEL");
        }
        if (!ModelState.IsValid)
        {
            return JsonResultHelper.ValidationFailure(ModelState);
        }
        if (model.Id != 0)
        {
            return JsonResultHelper.Failure("A new record cannot have an existing ID.", "INVALID_ID");
        }

        var saved = await _service.SaveAsync(companyId, userId, model, cancellationToken);
        return JsonResultHelper.Success(saved, $"{EntityName} created.", "CREATED", StatusCodes.Status201Created);
    }

    [HttpGet]
    public virtual async Task<IActionResult> Edit(int id, CancellationToken cancellationToken = default)
    {
        if (!TryGetUserScope(out var companyId, out _))
        {
            return Forbid();
        }
        if (id <= 0)
        {
            return BadRequest();
        }

        var model = await _service.GetAsync(companyId, id, cancellationToken);
        return model is null ? NotFound() : View(model);
    }

    [HttpPost]
    public virtual async Task<IActionResult> Edit(
        int id,
        TModel model,
        CancellationToken cancellationToken = default)
    {
        if (!TryGetUserScope(out var companyId, out var userId))
        {
            return Forbid();
        }
        if (model is null)
        {
            return JsonResultHelper.Failure("The submitted model is missing.", "INVALID_MODEL");
        }
        if (id <= 0 || (model.Id != 0 && model.Id != id))
        {
            return JsonResultHelper.Failure("The record ID is invalid.", "INVALID_ID");
        }
        if (!ModelState.IsValid)
        {
            return JsonResultHelper.ValidationFailure(ModelState);
        }
        var existing = await _service.GetAsync(companyId, id, cancellationToken);
        if (existing is null)
        {
            return JsonResultHelper.Failure(
                $"{EntityName} was not found.",
                "NOT_FOUND",
                StatusCodes.Status404NotFound);
        }

        model.Id = id;
        model.CreatedAt = existing.CreatedAt;
        model.CreatedBy = existing.CreatedBy;
        var saved = await _service.SaveAsync(companyId, userId, model, cancellationToken);
        return JsonResultHelper.Success(saved, $"{EntityName} updated.");
    }

    [HttpPost]
    public virtual async Task<IActionResult> Delete(int id, CancellationToken cancellationToken = default)
    {
        if (!TryGetUserScope(out var companyId, out var userId))
        {
            return Forbid();
        }
        if (id <= 0)
        {
            return JsonResultHelper.Failure("The record ID is invalid.", "INVALID_ID");
        }

        var deleted = await _service.DeleteAsync(companyId, userId, id, cancellationToken);
        return deleted
            ? JsonResultHelper.Success(new { id }, $"{EntityName} deleted.")
            : JsonResultHelper.Failure(
                $"{EntityName} was not found.",
                "NOT_FOUND",
                StatusCodes.Status404NotFound);
    }

    private bool TryGetUserScope(out int companyId, out int userId)
    {
        companyId = 0;
        userId = 0;
        return int.TryParse(User.FindFirstValue("companyId"), out companyId) &&
            int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out userId) &&
            companyId > 0 &&
            userId > 0;
    }
}
