using System.ComponentModel.DataAnnotations;
using BizLayer.AppModel;

namespace BizLayer.ViewModel;

public sealed class VehicleViewModel
{
    public int Id { get; set; }

    [Required, StringLength(20)]
    public string Number { get; set; } = "";

    [StringLength(100)]
    public string? VehicleModel { get; set; }

    [StringLength(150)]
    public string? Owner { get; set; }

    [DataType(DataType.Date)]
    public DateTime? InsuranceExpiry { get; set; }

    [DataType(DataType.Date)]
    public DateTime? PermitExpiry { get; set; }

    [DataType(DataType.Date)]
    public DateTime? FitnessExpiry { get; set; }

    [DataType(DataType.Date)]
    public DateTime? PucExpiry { get; set; }

    public bool IsActive { get; set; } = true;
}

public sealed class FleetTripViewModel
{
    [Required, DataType(DataType.Date)]
    public DateTime Date { get; set; } = DateTime.Today;
    public int VehicleId { get; set; }
    [Range(typeof(decimal), "0.01", "999999999999.99")]
    public decimal Amount { get; set; }
    public int? CustomerId { get; set; }
    public int? SettlementLedgerId { get; set; }
    [StringLength(120)]
    public string? DriverName { get; set; }
    [StringLength(30)]
    public string? DriverMobile { get; set; }
    [Range(typeof(decimal), "0", "999999999999.99")]
    public decimal DriverPayAmount { get; set; }
    [Required, RegularExpression("^(PAID|UNPAID)$")]
    public string DriverPayStatus { get; set; } = "PAID";
    public List<FleetPaymentSplitViewModel> PaymentSplits { get; set; } = new();
    [StringLength(150)]
    public string? From { get; set; }
    [StringLength(150)]
    public string? To { get; set; }
    [StringLength(1000)]
    public string? Remarks { get; set; }
    public FleetOptions Options { get; set; } = EmptyOptions;
    public static FleetOptions EmptyOptions { get; } = new(
        Array.Empty<FleetOption>(), Array.Empty<FleetOption>(), Array.Empty<FleetOption>(),
        Array.Empty<FleetOption>(), Array.Empty<FleetOption>());
}

public sealed class FleetPaymentSplitViewModel
{
    [Range(1, int.MaxValue)]
    public int PaymentModeId { get; set; }
    public int? BankAccountId { get; set; }
    [Range(typeof(decimal), "0.01", "999999999999.99")]
    public decimal Amount { get; set; }
    [StringLength(60)]
    public string? ReferenceNo { get; set; }
}

public sealed class FleetExpenseViewModel
{
    [Required, DataType(DataType.Date)]
    public DateTime Date { get; set; } = DateTime.Today;
    public int VehicleId { get; set; }
    [Required]
    public string ExpenseType { get; set; } = "FUEL";
    [Range(typeof(decimal), "0.01", "999999999999.99")]
    public decimal Amount { get; set; }
    public int PaymentLedgerId { get; set; }
    public int? PaymentModeId { get; set; }
    public int? BankAccountId { get; set; }
    [StringLength(120)]
    public string? DriverName { get; set; }
    [StringLength(60)]
    public string? ReferenceNo { get; set; }
    [StringLength(1000)]
    public string? Remarks { get; set; }
    public FleetOptions Options { get; set; } = FleetTripViewModel.EmptyOptions;
}

public sealed class FleetProfitabilityViewModel
{
    public int VehicleId { get; set; }
    [Required, DataType(DataType.Date)]
    public DateTime From { get; set; }
    [Required, DataType(DataType.Date)]
    public DateTime To { get; set; }
    public IReadOnlyList<FleetOption> Vehicles { get; set; } = Array.Empty<FleetOption>();
    public VehicleProfitability? Result { get; set; }
}
