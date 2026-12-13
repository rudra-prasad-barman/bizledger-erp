using System.ComponentModel.DataAnnotations;

namespace BizLayer.ViewModel;

public sealed class CompanySetupViewModel
{
    [Required, StringLength(200)]
    public string CompanyName { get; set; } = string.Empty;

    [StringLength(200)]
    public string? MailingName { get; set; }

    [StringLength(60)]
    public string? ShortName { get; set; }

    public string? Address { get; set; }

    [StringLength(60)]
    public string? Country { get; set; } = "India";

    [StringLength(10)]
    public string? Pincode { get; set; }

    [StringLength(30)]
    public string? TelephoneNo { get; set; }

    [StringLength(30)]
    public string? FaxNo { get; set; }

    [EmailAddress, StringLength(150)]
    public string? Email { get; set; }

    [StringLength(150)]
    public string? OwnerName { get; set; }

    [StringLength(30)]
    public string? MobileNumber { get; set; }

    [DataType(DataType.Date)]
    public DateTime? FinancialYearFrom { get; set; }

    [DataType(DataType.Date)]
    public DateTime? BooksBeginningFrom { get; set; }

    public bool MaintainAccounts { get; set; } = true;
    public bool MaintainInventory { get; set; } = true;
    public bool MaintainGodowns { get; set; }
    public bool ShopMode { get; set; } = true;
    public bool ShowSimpleMeanings { get; set; } = true;

    [DataType(DataType.Date)]
    public DateTime? EstablishDate { get; set; }

    [StringLength(100)]
    public string? BusinessType { get; set; }

    [RegularExpression(@"^$|^[A-Za-z0-9]{15}$", ErrorMessage = "GSTIN must be 15 letters or digits.")]
    public string? Gstin { get; set; }

    [RegularExpression(@"^$|^[A-Za-z0-9]{10}$", ErrorMessage = "PAN must be 10 letters or digits.")]
    public string? Pan { get; set; }

    [StringLength(60)]
    public string? StateName { get; set; }

    [RegularExpression(@"^$|^[0-9]{2}$", ErrorMessage = "State code must be 2 digits.")]
    public string? StateCode { get; set; }

    [StringLength(21)]
    public string? Cin { get; set; }

    [RegularExpression(@"^$|^[0-9]{14}$", ErrorMessage = "FSSAI license number must contain 14 digits.")]
    public string? Fssai { get; set; }

    [Url, StringLength(200)]
    public string? Website { get; set; }

    [StringLength(150)]
    public string? Signatory { get; set; }

    public string? InvoiceFooter { get; set; }

    public string? CompanyQrPath { get; set; }

    public IReadOnlyList<FinancialYearViewModel> FinancialYears { get; set; }
        = Array.Empty<FinancialYearViewModel>();
}

public sealed class FinancialYearViewModel
{
    public int FinancialYearId { get; set; }
    public string Label { get; set; } = string.Empty;
    [DataType(DataType.Date)]
    public DateTime StartDate { get; set; }
    [DataType(DataType.Date)]
    public DateTime EndDate { get; set; }
    public bool IsClosed { get; set; }
    public bool IsCurrent { get; set; }
}

public sealed class CreateFinancialYearViewModel : IValidatableObject
{
    [Required, StringLength(10)]
    public string Label { get; set; } = string.Empty;

    [Required, DataType(DataType.Date)]
    public DateTime? StartDate { get; set; }

    [Required, DataType(DataType.Date)]
    public DateTime? EndDate { get; set; }

    public bool IsCurrent { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (StartDate.HasValue && EndDate.HasValue && EndDate.Value.Date <= StartDate.Value.Date)
        {
            yield return new ValidationResult(
                "End date must be after start date.", new[] { nameof(EndDate) });
        }
    }
}
