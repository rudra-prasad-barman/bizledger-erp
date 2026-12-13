using System.ComponentModel.DataAnnotations;

namespace BizLayer.ViewModel;

public sealed class UnitPageViewModel
{
    public IReadOnlyList<BizLayer.AppModel.UnitInfo> Units { get; set; }
        = Array.Empty<BizLayer.AppModel.UnitInfo>();
}

public sealed class UnitSaveViewModel
{
    public int UnitId { get; set; }

    [Required, StringLength(50)]
    public string Name { get; set; } = string.Empty;

    [Required, StringLength(20)]
    public string Symbol { get; set; } = string.Empty;

    [StringLength(15)]
    public string? UqcCode { get; set; }

    [Range(0, 3)]
    public short DecimalPlaces { get; set; } = 2;

    public bool IsActive { get; set; } = true;
}
