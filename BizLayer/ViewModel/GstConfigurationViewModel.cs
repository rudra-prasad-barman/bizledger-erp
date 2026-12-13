using System.ComponentModel.DataAnnotations;

namespace BizLayer.ViewModel;

public sealed class GstConfigurationViewModel
{
    [Required]
    [RegularExpression("^(REGULAR|COMPOSITION|UNREGISTERED)$")]
    public string RegistrationType { get; set; } = "REGULAR";

    [StringLength(15, MinimumLength = 15)]
    public string? Gstin { get; set; }

    public bool EnableGst { get; set; } = true;

    [Range(typeof(decimal), "0", "999999999999.99")]
    public decimal EwayBillThreshold { get; set; } = 50000;

    public bool EnableReverseCharge { get; set; }

    [Range(typeof(decimal), "0", "100", ErrorMessage = "Composition tax rate must be between 0 and 100 percent.")]
    public decimal CompositionTaxRate { get; set; }
}

public sealed class TaxRateViewModel
{
    public int? Id { get; set; }

    [Required, StringLength(60)]
    public string Label { get; set; } = "";

    [Range(typeof(decimal), "0", "100", ErrorMessage = "GST rate must be between 0 and 100 percent.")]
    public decimal GstRate { get; set; }

    public bool IsActive { get; set; } = true;
}
