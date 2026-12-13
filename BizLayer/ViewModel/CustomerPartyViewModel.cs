using System.ComponentModel.DataAnnotations;

namespace BizLayer.ViewModel;

public sealed class CustomerPartyViewModel
{
    public int CustomerId { get; set; }

    [Required, StringLength(200)]
    public string Name { get; set; } = string.Empty;

    [StringLength(30)]
    public string? Code { get; set; }

    [Required, StringLength(30)]
    public string Mobile { get; set; } = string.Empty;

    [EmailAddress, StringLength(150)]
    public string? Email { get; set; }

    [StringLength(15)]
    public string? Gstin { get; set; }

    [StringLength(10)]
    public string? Pan { get; set; }

    [StringLength(500)]
    public string? BillingAddress { get; set; }

    [StringLength(500)]
    public string? ShippingAddress { get; set; }

    [StringLength(80)]
    public string? City { get; set; }

    [StringLength(10)]
    public string? PinCode { get; set; }

    [Range(1, int.MaxValue)]
    public int StateId { get; set; }

    [Range(1, int.MaxValue)]
    public int DistrictId { get; set; }

    [Range(typeof(decimal), "0", "999999999999")]
    public decimal CreditLimit { get; set; }

    [Range(0, 3650)]
    public int CreditDays { get; set; }

    public bool IsActive { get; set; } = true;
}
