using System.ComponentModel.DataAnnotations;
using BizLayer.AppModel;

namespace BizLayer.ViewModel.Stocks;

public sealed class StockEntryCreateViewModel
{
    public string? BCode { get; set; }

    [Required]
    public DateTime Date { get; set; } = DateTime.Today;

    [Required]
    public string Type { get; set; } = "IN";

    [StringLength(100)]
    public string? Reason { get; set; }

    [StringLength(1000)]
    public string? Remarks { get; set; }

    [MinLength(1, ErrorMessage = "Add at least one stock line.")]
    public List<StockEntryLineInputViewModel> Lines { get; set; } = [new()];

    public IReadOnlyList<ItemOptionInfo> Items { get; set; } = [];
}

public sealed class StockEntryLineInputViewModel
{
    [Range(1, int.MaxValue, ErrorMessage = "Select an item.")]
    public int ItemId { get; set; }

    [Range(typeof(decimal), "0.001", "99999999999.999", ErrorMessage = "Quantity must be greater than zero.")]
    public decimal Quantity { get; set; }

    [Range(typeof(decimal), "0", "999999999999.99", ErrorMessage = "Rate cannot be negative.")]
    public decimal Rate { get; set; }
}

public sealed class StockEntryListViewModel
{
    public DateTime? From { get; set; }
    public DateTime? To { get; set; }
    public string? Type { get; set; }
    public IReadOnlyList<StockEntryInfo> Entries { get; set; } = [];
}
