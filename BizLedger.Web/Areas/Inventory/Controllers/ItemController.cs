using System.Security.Claims;
using System.Text.Json;
using BizLayer.Interfaces;
using BizLayer.AppModel;
using BizLayer.ViewModel.Item;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Npgsql;

namespace BizLedger.Web.Areas.Inventory.Controllers;

[Area("Inventory")]
[Authorize]
public sealed class ItemController : Controller
{
    private readonly IItemService _service;
    private readonly ILogger<ItemController> _logger;
    private readonly IBranchContextService _branchContextService;
    private readonly IUnitService _unitService;
    private readonly IBillService _billService;

    public ItemController(
        IItemService service, ILogger<ItemController> logger,
        IBranchContextService branchContextService, IUnitService unitService,
        IBillService billService)
    {
        _service = service;
        _logger = logger;
        _branchContextService = branchContextService;
        _unitService = unitService;
        _billService = billService;
    }

    [HttpGet]
    [RequireMenuAccess("item", MenuAccessOperation.View)]
    public IActionResult Index(string? stockMode, string? itemType)
    {
        var mode = NormalizeStockMode(stockMode);
        string? normalizedType;
        try
        {
            normalizedType = mode is null ? NormalizeItemType(itemType) : null;
        }
        catch (ArgumentException)
        {
            return BadRequest("Select Product or Raw Material.");
        }

        ViewBag.StockMode = mode;
        ViewBag.ItemType = normalizedType;
        return View();
    }

    [HttpGet("/Item/Product/Index")]
    [RequireMenuAccess("item", MenuAccessOperation.View)]
    public IActionResult Product() => ItemList("PRODUCT");

    [HttpGet("/Item/RawMaterial/Index")]
    [RequireMenuAccess("item", MenuAccessOperation.View)]
    public IActionResult RawMaterial() => ItemList("RAW_MATERIAL");

    [HttpPost]
    [RequireMenuAccess("item", MenuAccessOperation.View)]
    public async Task<IActionResult> Data(int draw, int start, int length, string? stockMode, string? itemType)
    {
        if (!TryIdentity(out var companyId, out var userId))
        {
            return Forbid();
        }

        string? normalizedType;
        try
        {
            normalizedType = NormalizeStockMode(stockMode) is null ? NormalizeItemType(itemType) : null;
        }
        catch (ArgumentException)
        {
            return BadRequest("Select Product or Raw Material.");
        }

        var search = Request.Form["search[value]"].FirstOrDefault();
        var branchContext = await _branchContextService.GetAsync(companyId, userId, null);
        var result = await _service.SearchAsync(
            companyId, search, start, length, normalizedType, branchContext.BCode);
        return Json(new
        {
            draw,
            recordsTotal = result.Total,
            recordsFiltered = result.Filtered,
            data = result.Items.Select(item => new
            {
                item.ItemId, item.Name, item.Category, item.Hsn, item.PrimaryUnit, item.PurchaseRate,
                item.SaleRate, item.OpeningStock, item.ReorderLevel, item.CurrentStock, item.IsActive,
                item.ItemType
            })
        });
    }

    [HttpGet]
    [RequireMenuAccess("item", MenuAccessOperation.Add)]
    public async Task<IActionResult> Create(string? itemType)
    {
        if (!TryIdentity(out var companyId, out _))
        {
            return Forbid();
        }

        string normalizedType;
        try
        {
            normalizedType = NormalizeItemType(itemType);
        }
        catch (ArgumentException)
        {
            return BadRequest("Select Product or Raw Material.");
        }

        await LoadItemEditorOptionsAsync(companyId);
        ViewBag.TaxOptions = await _service.TaxOptionsAsync(companyId);
        var units = ViewBag.ItemUnits as IReadOnlyList<UnitInfo> ?? [];
        var primaryUnit = units.FirstOrDefault(unit => unit.IsActive)?.Symbol ?? "";
        return View(new ItemInfo(
            0, "", null, null, null, primaryUnit, null, null, null, null,
            0, 0, 0, 0, true, 0, normalizedType,
            SaleRateUnit: primaryUnit, PurchaseRateUnit: primaryUnit));
    }

    [HttpPost("/Inventory/Item/QuickCreate")]
    [ValidateAntiForgeryToken]
    [RequireMenuAccess("item", MenuAccessOperation.Add)]
    public async Task<IActionResult> QuickCreate(
        string name, int categoryId, int? subcategoryId, string? hsn,
        int taxRateId, int baseUnitId, decimal purchaseRate = 0,
        decimal saleRate = 0, decimal reorderLevel = 0,
        int? saleRateUnitId = null, int? purchaseRateUnitId = null,
        string? extraUnitsJson = null)
    {
        if (!TryIdentity(out var companyId, out var userId))
        {
            return Forbid();
        }
        if (string.IsNullOrWhiteSpace(name) || categoryId <= 0 || taxRateId <= 0 || baseUnitId <= 0)
        {
            return BadRequest(new { success=false, message="Name, category, GST slab and base unit are required.", code="VALIDATION_ERROR" });
        }

        var units = await _unitService.GetAsync(companyId);
        var baseUnit = units.FirstOrDefault(unit => unit.UnitId == baseUnitId && unit.IsActive);
        if (baseUnit is null)
        {
            return BadRequest(new { success=false, message="Choose an active base unit.", code="VALIDATION_ERROR" });
        }
        var existing = await _service.SearchAsync(companyId, name.Trim(), 0, 20, "PRODUCT", null);
        var duplicate = existing.Items.FirstOrDefault(item =>
            string.Equals(item.Name, name.Trim(), StringComparison.OrdinalIgnoreCase));
        if (duplicate is not null)
        {
            return Conflict(new
            {
                success=false,
                data=new { id=duplicate.ItemId,name=duplicate.Name,unit=duplicate.PrimaryUnit },
                message=$"Product already exists: {duplicate.Name}",
                code="DUPLICATE_PRODUCT"
            });
        }

        var packs = new List<ItemUnitPackInfo>
        {
            new(baseUnit.UnitId, baseUnit.Symbol, 1m, 1,
                baseUnit.DecimalPlaces,
                saleRateUnitId is null || saleRateUnitId == baseUnit.UnitId,
                purchaseRateUnitId is null || purchaseRateUnitId == baseUnit.UnitId)
        };
        string? secondaryUnit = null;
        decimal? conversion = null;
        if (!string.IsNullOrWhiteSpace(extraUnitsJson))
        {
            try
            {
                using var document = JsonDocument.Parse(extraUnitsJson);
                var rank = 20;
                foreach (var row in document.RootElement.EnumerateArray())
                {
                    var unitId = row.GetProperty("unitId").GetInt32();
                    var baseQty = row.GetProperty("baseQty").GetDecimal();
                    var unit = units.FirstOrDefault(candidate =>
                        candidate.UnitId == unitId && candidate.IsActive);
                    if (unit is null || baseQty <= 1)
                    {
                        continue;
                    }
                    packs.Add(new ItemUnitPackInfo(
                        unit.UnitId, unit.Symbol, baseQty, rank,
                        unit.DecimalPlaces,
                        saleRateUnitId == unit.UnitId,
                        purchaseRateUnitId == unit.UnitId));
                    rank += 10;
                    secondaryUnit ??= unit.Symbol;
                    conversion ??= baseQty;
                }
            }
            catch (JsonException)
            {
                return BadRequest(new { success=false, message="Extra units could not be read.", code="VALIDATION_ERROR" });
            }
        }

        var saleUnit = units.FirstOrDefault(unit => unit.UnitId == (saleRateUnitId ?? baseUnit.UnitId));
        var purchaseUnit = units.FirstOrDefault(unit => unit.UnitId == (purchaseRateUnitId ?? baseUnit.UnitId));
        var item = new ItemInfo(
            0, name.Trim(), null, null,
            string.IsNullOrWhiteSpace(hsn) ? "NA" : hsn.Trim(),
            baseUnit.Symbol, secondaryUnit, conversion,
            taxRateId, null, purchaseRate, saleRate, 0, reorderLevel,
            true, 0, "PRODUCT", categoryId, subcategoryId, null, 0,
            "TAXABLE", saleUnit?.Symbol ?? baseUnit.Symbol,
            purchaseUnit?.Symbol ?? baseUnit.Symbol, packs);
        try
        {
            var itemId = await _service.UpsertAsync(companyId, userId, item);
            var billItems = await _billService.ItemsAsync(companyId, null);
            var billItem = billItems.FirstOrDefault(option => option.Id == itemId);
            return Json(new
            {
                success=true,
                data=billItem is null
                    ? new
                    {
                        id=itemId,name=name.Trim(),unit=baseUnit.Symbol,
                        secondaryUnit=(string?)null,
                        conversionFactor=(decimal?)null,
                        saleRate=0m,purchaseRate=0m,stock=0m,
                        cgstRate=0m,sgstRate=0m,igstRate=0m,
                        saleRateUnit=(string?)baseUnit.Symbol,
                        purchaseRateUnit=(string?)baseUnit.Symbol,
                        primaryUnitId=(int?)baseUnit.UnitId,
                        secondaryUnitId=(int?)null,
                        primaryBaseQuantity=1m,
                        secondaryBaseQuantity=(decimal?)null,
                        saleRateUnitBaseQuantity=1m,
                        purchaseRateUnitBaseQuantity=1m,
                        packs=packs.Select(pack=>new{unitId=pack.UnitId,unit=pack.UnitSymbol,baseQty=pack.BaseQty})
                    }
                    : new
                    {
                        id=billItem.Id,name=billItem.Name,unit=billItem.Unit,
                        secondaryUnit=(string?)billItem.SecondaryUnit,
                        conversionFactor=billItem.ConversionFactor,
                        saleRate=billItem.SaleRate,purchaseRate=billItem.PurchaseRate,
                        stock=billItem.Stock,cgstRate=billItem.CgstRate,
                        sgstRate=billItem.SgstRate,igstRate=billItem.IgstRate,
                        saleRateUnit=(string?)billItem.SaleRateUnit,
                        purchaseRateUnit=(string?)billItem.PurchaseRateUnit,
                        primaryUnitId=billItem.PrimaryUnitId,
                        secondaryUnitId=billItem.SecondaryUnitId,
                        primaryBaseQuantity=billItem.PrimaryBaseQuantity,
                        secondaryBaseQuantity=billItem.SecondaryBaseQuantity,
                        saleRateUnitBaseQuantity=billItem.SaleRateUnitBaseQuantity,
                        purchaseRateUnitBaseQuantity=billItem.PurchaseRateUnitBaseQuantity,
                        packs=packs.Select(pack=>new{unitId=pack.UnitId,unit=pack.UnitSymbol,baseQty=pack.BaseQty})
                    },
                message="Product created.",
                code="OK"
            });
        }
        catch (Exception ex)
        {
            return BadRequest(new { success=false, message=ex.Message, code="ITEM_SAVE_FAILED" });
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequireMenuAccess("item", MenuAccessOperation.Add)]
    public async Task<IActionResult> Create(ItemInfo model)
    {
        if (!TryIdentity(out var companyId, out var userId))
        {
            return Forbid();
        }

        string normalizedType;
        try
        {
            normalizedType = NormalizeItemType(model.ItemType);
        }
        catch (ArgumentException ex)
        {
            return Failure(ex.Message, "VALIDATION_ERROR");
        }
        return await SaveItemAsync(
            () => _service.UpsertAsync(companyId, userId, model with { ItemType = normalizedType }),
            ItemListUrl(normalizedType),
            $"{ItemTypeLabel(normalizedType)} saved.",
            "ITEM_SAVE_FAILED");
    }

    [HttpGet]
    [RequireMenuAccess("item", MenuAccessOperation.Update)]
    public async Task<IActionResult> Edit(int id, string? itemType)
    {
        if (!TryIdentity(out var companyId, out _))
        {
            return Forbid();
        }

        string normalizedType;
        try
        {
            normalizedType = NormalizeItemType(itemType);
        }
        catch (ArgumentException)
        {
            return BadRequest("Select Product or Raw Material.");
        }

        var item = await _service.GetAsync(companyId, id, normalizedType);
        if (item is null)
        {
            return NotFound();
        }

        await LoadItemEditorOptionsAsync(companyId);
        ViewBag.TaxOptions = await _service.TaxOptionsAsync(companyId);
        return View(item);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequireMenuAccess("item", MenuAccessOperation.Update)]
    public async Task<IActionResult> Edit(ItemInfo model)
    {
        if (!TryIdentity(out var companyId, out var userId))
        {
            return Forbid();
        }

        string normalizedType;
        try
        {
            normalizedType = NormalizeItemType(model.ItemType);
        }
        catch (ArgumentException ex)
        {
            return Failure(ex.Message, "VALIDATION_ERROR");
        }
        return await SaveItemAsync(
            async () =>
            {
                await _service.UpsertAsync(companyId, userId, model with { ItemType = normalizedType });
                return model.ItemId;
            },
            ItemListUrl(normalizedType),
            $"{ItemTypeLabel(normalizedType)} updated.",
            "ITEM_SAVE_FAILED");
    }

    [HttpGet]
    [RequireMenuAccess("item", MenuAccessOperation.View)]
    public async Task<IActionResult> Details(int id, string? itemType)
    {
        if (!TryIdentity(out var companyId, out _))
        {
            return Forbid();
        }

        string normalizedType;
        try
        {
            normalizedType = NormalizeItemType(itemType);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ex.Message);
        }

        var item = await _service.GetAsync(companyId, id, normalizedType);
        if (item is null)
        {
            return NotFound();
        }

        return View(item);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequireMenuAccess("item", MenuAccessOperation.Delete)]
    public async Task<IActionResult> Delete(int id, string itemType)
    {
        if (!TryIdentity(out var companyId, out var userId))
        {
            return Forbid();
        }

        string normalizedType;
        try
        {
            normalizedType = NormalizeItemType(itemType);
        }
        catch (ArgumentException ex)
        {
            return Failure(ex.Message, "VALIDATION_ERROR");
        }
        var item = await _service.GetAsync(companyId, id, normalizedType);
        if (item is null)
        {
            return NotFound();
        }
        if (!item.IsActive)
        {
            return Success(ItemListUrl(normalizedType), "Item is already inactive.");
        }

        return await SaveActionAsync(
            () => _service.UpsertAsync(companyId, userId, item with { IsActive = false }),
            ItemListUrl(normalizedType),
            "Item marked inactive.",
            "ITEM_DELETE_FAILED");
    }

    [HttpGet]
    [RequireMenuAccess("item", MenuAccessOperation.View)]
    public async Task<IActionResult> Stock(int? id, string? stockMode, string? itemType, string? bCode = null)
    {
        var mode = NormalizeStockMode(stockMode);
        if (id is null)
        {
            return mode is null
                ? RedirectToAction(nameof(Index))
                : RedirectToAction(nameof(Index), new { stockMode = mode });
        }
        if (!TryIdentity(out var companyId, out var userId))
        {
            return Forbid();
        }

        string? normalizedType = null;
        if (!string.IsNullOrWhiteSpace(itemType))
        {
            try
            {
                normalizedType = NormalizeItemType(itemType);
            }
            catch (ArgumentException ex)
            {
                return BadRequest(ex.Message);
            }
        }

        BranchContextInfo branchContext;
        try
        {
            branchContext = await _branchContextService.GetAsync(companyId, userId, bCode);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ex.Message);
        }
        var item = await _service.GetAsync(companyId, id.Value, normalizedType, branchContext.BCode);
        if (item is null)
        {
            return NotFound();
        }

        var from = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
        var rows = await _service.StockRegisterAsync(companyId, id.Value, from, DateTime.Today, branchContext.BCode);
        ViewBag.Item = item;
        ViewBag.Rows = rows;
        ViewBag.StockMode = mode;
        ViewBag.BranchContext = branchContext;
        return View();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequireMenuAccess("opening-stock", MenuAccessOperation.Update)]
    public async Task<IActionResult> SetOpening(
        int itemId, DateTime asOn, decimal qty, decimal? rate, string? stockMode, string? bCode)
    {
        if (!TryIdentity(out var companyId, out var userId))
        {
            return Forbid();
        }

        try
        {
            var branchContext = await _branchContextService.GetAsync(companyId, userId, bCode);
            if (branchContext.BCode is null)
            {
                return Failure("Select one branch before saving opening stock.", "BRANCH_REQUIRED");
            }
            await _service.SetOpeningStockAsync(companyId, userId, itemId, asOn, qty, rate, branchContext.BCode);
            return Success(Url.Action(nameof(Stock), new
            {
                id = itemId, stockMode = "OPENING", bCode = branchContext.BCode
            })!, "Opening stock saved.");
        }
        catch (ArgumentException ex)
        {
            return Failure(ex.Message, "VALIDATION_ERROR");
        }
        catch (PostgresException ex)
        {
            _logger.LogWarning(ex, "Opening stock write rejected for company {CompanyId}", companyId);
            return Failure("The opening stock could not be saved.", "STOCK_SAVE_FAILED");
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequireMenuAccess("stock-adjustment", MenuAccessOperation.Update)]
    public async Task<IActionResult> Adjust(
        int itemId, DateTime adjustDate, decimal qty, decimal? rate, string? stockMode, string? bCode)
    {
        if (!TryIdentity(out var companyId, out var userId))
        {
            return Forbid();
        }

        try
        {
            var branchContext = await _branchContextService.GetAsync(companyId, userId, bCode);
            if (branchContext.BCode is null)
            {
                return Failure("Select one branch before adjusting stock.", "BRANCH_REQUIRED");
            }
            await _service.AdjustStockAsync(companyId, userId, itemId, adjustDate, qty, rate, branchContext.BCode);
            return Success(Url.Action(nameof(Stock), new
            {
                id = itemId, stockMode = "ADJUSTMENT", bCode = branchContext.BCode
            })!, "Stock adjusted.");
        }
        catch (ArgumentException ex)
        {
            return Failure(ex.Message, "VALIDATION_ERROR");
        }
        catch (PostgresException ex)
        {
            _logger.LogWarning(ex, "Stock adjustment rejected for company {CompanyId}", companyId);
            return Failure("The stock adjustment could not be saved.", "STOCK_SAVE_FAILED");
        }
    }

    [HttpGet("/Item/Category/Index")]
    [RequireMenuAccess("item-master", MenuAccessOperation.View)]
    public async Task<IActionResult> Category()
    {
        if (!TryIdentity(out var companyId, out _))
        {
            return Forbid();
        }

        return View("~/Areas/Inventory/Views/Item/Category.cshtml", new CategoryMasterViewModel
        {
            Items = await _service.CategoriesAsync(companyId)
        });
    }

    [HttpPost("/Item/Category/Save")]
    [ValidateAntiForgeryToken]
    [RequireMenuAccess("item-master", MenuAccessOperation.AddOrUpdate)]
    public async Task<IActionResult> SaveCategory(int? id, string name, bool isActive = true)
    {
        if (!TryIdentity(out var companyId, out var userId))
        {
            return Forbid();
        }

        return await SaveActionAsync(
            () => _service.SaveCategoryAsync(companyId, userId, id, name, isActive),
            "/Item/Category/Index", "Category saved.", "ITEM_CATEGORY_SAVE_FAILED");
    }

    [HttpGet("/Item/SubCategory/Index")]
    [RequireMenuAccess("item-master", MenuAccessOperation.View)]
    public async Task<IActionResult> SubCategory()
    {
        if (!TryIdentity(out var companyId, out _))
        {
            return Forbid();
        }

        return View("~/Areas/Inventory/Views/Item/SubCategory.cshtml", new SubcategoryMasterViewModel
        {
            Categories = await _service.CategoriesAsync(companyId),
            Items = await _service.SubcategoriesAsync(companyId)
        });
    }

    [HttpPost("/Item/SubCategory/Save")]
    [ValidateAntiForgeryToken]
    [RequireMenuAccess("item-master", MenuAccessOperation.AddOrUpdate)]
    public async Task<IActionResult> SaveSubCategory(
        int? id, int categoryId, string name, bool isActive = true)
    {
        if (!TryIdentity(out var companyId, out var userId))
        {
            return Forbid();
        }

        return await SaveActionAsync(
            () => _service.SaveSubcategoryAsync(companyId, userId, id, categoryId, name, isActive),
            "/Item/SubCategory/Index", "Subcategory saved.", "ITEM_SUBCATEGORY_SAVE_FAILED");
    }

    [HttpGet("/Item/ProductRawMaterial/Index")]
    [RequireMenuAccess("item-master", MenuAccessOperation.View)]
    public async Task<IActionResult> ProductRawMaterial()
    {
        if (!TryIdentity(out var companyId, out _))
        {
            return Forbid();
        }

        var products = await _service.ItemOptionsAsync(companyId, "PRODUCT");
        var rawMaterials = await _service.ItemOptionsAsync(companyId, "RAW_MATERIAL");
        return View("~/Areas/Inventory/Views/Item/ProductRawMaterial.cshtml", new ProductRawMaterialMapViewModel
        {
            Products = products,
            RawMaterials = rawMaterials,
            Items = await _service.ProductRawMaterialMapsAsync(companyId)
        });
    }

    [HttpPost("/Item/ProductRawMaterial/Save")]
    [ValidateAntiForgeryToken]
    [RequireMenuAccess("item-master", MenuAccessOperation.AddOrUpdate)]
    public async Task<IActionResult> SaveProductRawMaterial(
        long? id, int productId, int rawMaterialId, decimal quantityPerUnit)
    {
        if (!TryIdentity(out var companyId, out var userId))
        {
            return Forbid();
        }

        return await SaveActionAsync(
            () => _service.SaveProductRawMaterialMapAsync(
                companyId, userId, id, productId, rawMaterialId, quantityPerUnit),
            "/Item/ProductRawMaterial/Index", "Product-material mapping saved.", "ITEM_MAPPING_SAVE_FAILED");
    }

    [HttpGet("/Item/JarStock/Index")]
    [RequireMenuAccess("item-master", MenuAccessOperation.View)]
    public async Task<IActionResult> JarStock()
    {
        if (!TryIdentity(out var companyId, out _))
        {
            return Forbid();
        }

        var productItems = await _service.ItemOptionsAsync(companyId, "PRODUCT");
        var rawItems = await _service.ItemOptionsAsync(companyId, "RAW_MATERIAL");
        return View("~/Areas/Inventory/Views/Item/JarStock.cshtml", new CompanyJarStockViewModel
        {
            Items = productItems.Concat(rawItems).OrderBy(item => item.Name).ToArray(),
            Transactions = await _service.CompanyJarStockAsync(companyId)
        });
    }

    [HttpPost("/Item/JarStock/Save")]
    [ValidateAntiForgeryToken]
    [RequireMenuAccess("item-master", MenuAccessOperation.Add)]
    public async Task<IActionResult> SaveJarStock(
        int itemId, DateTime date, string direction, decimal quantity, string? remarks)
    {
        if (!TryIdentity(out var companyId, out var userId))
        {
            return Forbid();
        }

        return await SaveActionAsync(
            () => _service.SaveCompanyJarStockAsync(
                companyId, userId, itemId, date, direction, quantity, remarks),
            "/Item/JarStock/Index", "Jar stock movement saved.", "JAR_STOCK_SAVE_FAILED");
    }

    private IActionResult ItemList(string itemType)
    {
        ViewBag.StockMode = null;
        ViewBag.ItemType = itemType;
        return View("Index");
    }

    private async Task LoadItemEditorOptionsAsync(int companyId)
    {
        ViewBag.ItemCategories = await _service.CategoriesAsync(companyId);
        ViewBag.ItemSubcategories = await _service.SubcategoriesAsync(companyId);
        ViewBag.ItemUnits = await _unitService.GetAsync(companyId);
    }

    private async Task<IActionResult> SaveItemAsync(
        Func<Task<int>> save, string redirectUrl, string successMessage, string failureCode)
    {
        try
        {
            await save();
            return Success(redirectUrl, successMessage);
        }
        catch (ArgumentException ex)
        {
            return Failure(ex.Message, "VALIDATION_ERROR");
        }
        catch (InvalidOperationException ex)
        {
            return Failure(ex.Message, "ITEM_NOT_FOUND");
        }
        catch (PostgresException ex)
        {
            _logger.LogWarning(ex, "Item write rejected for company {CompanyId}", User.FindFirstValue("companyId"));
            var message = ex.SqlState switch
            {
                "23505" => "An item with this name already exists. Enter a unique item name.",
                "23503" => "A selected category, unit, or GST rate is no longer valid. Refresh the form and select valid options.",
                "23514" => "One or more item values do not meet the database rules. Check the quantities, rates, and tax selection.",
                "42703" => "The item database schema is missing required unit columns. Apply DBScript/08_schema_restructure.sql and DBScript/13_item_sale_rate_unit.sql in order, then try again.",
                _ => $"The database rejected the item save (error {ex.SqlState}). Check the application log for details."
            };
            return Failure(message, failureCode);
        }
    }

    private async Task<IActionResult> SaveActionAsync(
        Func<Task> save, string redirectUrl, string successMessage, string failureCode)
    {
        try
        {
            await save();
            return Success(redirectUrl, successMessage);
        }
        catch (ArgumentException ex)
        {
            return Failure(ex.Message, "VALIDATION_ERROR");
        }
        catch (InvalidOperationException ex)
        {
            return Failure(ex.Message, "ITEM_MASTER_RECORD_NOT_FOUND");
        }
        catch (PostgresException ex)
        {
            _logger.LogWarning(ex, "Item Master write rejected for company {CompanyId}", User.FindFirstValue("companyId"));
            return Failure("The record could not be saved. Check for duplicate names or invalid references.", failureCode);
        }
    }

    private JsonResult Success(string redirectUrl, string message) => Json(new
    {
        success = true,
        data = new { redirectUrl },
        message,
        code = "OK"
    });

    private JsonResult Failure(string message, string code) => Json(new
    {
        success = false,
        data = (object?)null,
        message,
        code
    });

    private static string ItemListUrl(string itemType) =>
        itemType == "RAW_MATERIAL" ? "/Item/RawMaterial/Index" : "/Item/Product/Index";

    private static string ItemTypeLabel(string itemType) =>
        itemType == "RAW_MATERIAL" ? "Raw material" : "Product";

    private static string NormalizeItemType(string? itemType) => itemType?.Trim().ToUpperInvariant() switch
    {
        null or "" or "PRODUCT" => "PRODUCT",
        "RAW_MATERIAL" => "RAW_MATERIAL",
        _ => throw new ArgumentException("Select Product or Raw Material.", nameof(itemType))
    };

    private static string? NormalizeStockMode(string? mode) => mode?.Trim().ToUpperInvariant() switch
    {
        "OPENING" => "OPENING",
        "ADJUSTMENT" => "ADJUSTMENT",
        _ => null
    };

    private bool TryIdentity(out int companyId, out int userId)
    {
        companyId = 0;
        userId = 0;
        return int.TryParse(User.FindFirstValue("companyId"), out companyId)
            && int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out userId);
    }
}
