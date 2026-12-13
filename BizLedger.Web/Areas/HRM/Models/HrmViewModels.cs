using System.ComponentModel.DataAnnotations;

namespace BizLedger.Web.Areas.HRM.Models;

public sealed record HrmOption(int Id, string Name);

public sealed record HrmDepartmentRow(int Id, string Name, bool IsActive);

public sealed class HrmDepartmentModel
{
    public int Id { get; set; }

    [Required, StringLength(100)]
    public string DepartmentName { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;
    public IReadOnlyList<HrmDepartmentRow> Departments { get; set; } = Array.Empty<HrmDepartmentRow>();
}

public sealed record HrmEmployeeRow(
    int Id, string Code, string Name, string Department, string? Designation,
    string? Mobile, DateTime JoiningDate, bool IsActive);

public sealed class HrmEmployeeModel
{
    public string? BCode { get; set; }

    public int Id { get; set; }

    [Required, StringLength(30)]
    public string EmployeeCode { get; set; } = string.Empty;

    [Required, StringLength(200)]
    public string FullName { get; set; } = string.Empty;

    [StringLength(150)]
    public string? FatherName { get; set; }

    [DataType(DataType.Date)]
    public DateTime? DateOfBirth { get; set; }

    [StringLength(20)]
    public string? Gender { get; set; }

    [StringLength(30)]
    public string? MobileNo { get; set; }

    [EmailAddress, StringLength(150)]
    public string? Email { get; set; }

    public string? Address { get; set; }

    [Required, DataType(DataType.Date)]
    public DateTime JoiningDate { get; set; } = DateTime.Today;

    [Range(1, int.MaxValue)]
    public int DepartmentId { get; set; }

    public int? DesignationId { get; set; }
    public int? BranchId { get; set; }

    [StringLength(30)]
    public string? ICardNo { get; set; }

    [StringLength(100)]
    public string? BankName { get; set; }

    [StringLength(40)]
    public string? BankAccountNo { get; set; }

    [StringLength(11)]
    public string? IfscCode { get; set; }

    public bool IsActive { get; set; } = true;
    public IReadOnlyList<HrmEmployeeRow> Employees { get; set; } = Array.Empty<HrmEmployeeRow>();
    public IReadOnlyList<HrmOption> Departments { get; set; } = Array.Empty<HrmOption>();
    public IReadOnlyList<HrmOption> Designations { get; set; } = Array.Empty<HrmOption>();
}

public sealed record HrmSalaryRow(
    long Id, string EmployeeCode, string EmployeeName, DateTime EffectiveFrom,
    decimal BasicSalary, decimal Hra, decimal Allowance, decimal Deduction, decimal GrossSalary);

public sealed class HrmSalaryModel
{
    public long Id { get; set; }

    [Range(1, int.MaxValue)]
    public int EmployeeId { get; set; }

    [Required, DataType(DataType.Date)]
    public DateTime EffectiveFrom { get; set; } = DateTime.Today;

    [Range(typeof(decimal), "0", "999999999999")]
    public decimal BasicSalary { get; set; }

    [Range(typeof(decimal), "0", "999999999999")]
    public decimal Hra { get; set; }

    [Range(typeof(decimal), "0", "999999999999")]
    public decimal Allowance { get; set; }

    [Range(typeof(decimal), "0", "999999999999")]
    public decimal Deduction { get; set; }

    public IReadOnlyList<HrmSalaryRow> Salaries { get; set; } = Array.Empty<HrmSalaryRow>();
    public IReadOnlyList<HrmOption> Employees { get; set; } = Array.Empty<HrmOption>();
}

public sealed record HrmPunchRow(
    long Id, string EmployeeCode, string EmployeeName, DateTime PunchDate,
    TimeSpan PunchTime, string PunchType, string? Source);

public sealed class HrmPunchModel
{
    [Range(1, int.MaxValue)]
    public int EmployeeId { get; set; }

    [Required, DataType(DataType.Date)]
    public DateTime PunchDate { get; set; } = DateTime.Today;

    [Required]
    public TimeSpan PunchTime { get; set; } = new(DateTime.Now.Hour, DateTime.Now.Minute, 0);

    [Required, RegularExpression("IN|OUT")]
    public string PunchType { get; set; } = "IN";

    [StringLength(30)]
    public string? Source { get; set; } = "Manual";

    public IReadOnlyList<HrmPunchRow> Punches { get; set; } = Array.Empty<HrmPunchRow>();
    public IReadOnlyList<HrmOption> Employees { get; set; } = Array.Empty<HrmOption>();
}

public sealed record HrmAttendanceRow(
    long Id, int EmployeeId, string EmployeeCode, string EmployeeName, DateTime Date,
    string Status, TimeSpan? InTime, TimeSpan? OutTime, int WorkedMinutes, string? Remarks);

public sealed class HrmAttendanceModel
{
    public long Id { get; set; }

    [Range(1, int.MaxValue)]
    public int EmployeeId { get; set; }

    [Required, DataType(DataType.Date)]
    public DateTime AttDate { get; set; } = DateTime.Today;

    [Required, RegularExpression("PRESENT|ABSENT|LEAVE|HOLIDAY|HALF_DAY")]
    public string Status { get; set; } = "PRESENT";

    public TimeSpan? InTime { get; set; }
    public TimeSpan? OutTime { get; set; }

    [Range(0, int.MaxValue)]
    public int WorkedMinutes { get; set; }

    public string? Remarks { get; set; }
    public IReadOnlyList<HrmAttendanceRow> Attendance { get; set; } = Array.Empty<HrmAttendanceRow>();
    public IReadOnlyList<HrmOption> Employees { get; set; } = Array.Empty<HrmOption>();
}

public sealed record HrmSalarySlipRow(
    long Id, string EmployeeCode, string EmployeeName, DateTime Month,
    decimal DaysPresent, decimal GrossSalary, decimal Deductions, decimal NetSalary, string Status);

public sealed class HrmSalaryGenerateModel
{
    [Required, DataType(DataType.Date)]
    public DateTime Month { get; set; } = new(DateTime.Today.Year, DateTime.Today.Month, 1);

    public IReadOnlyList<HrmSalarySlipRow> Slips { get; set; } = Array.Empty<HrmSalarySlipRow>();
    public string? Message { get; set; }
}

public sealed record HrmSalaryPaymentRow(
    long Id, long SlipId, string EmployeeCode, string EmployeeName,
    DateTime Month, decimal Amount, DateTime PaymentDate, string VoucherNo);

public sealed class HrmSalaryPaymentModel
{
    [Range(typeof(long), "1", "9223372036854775807")]
    public long SlipId { get; set; }

    [Required, DataType(DataType.Date)]
    public DateTime PaymentDate { get; set; } = DateTime.Today;

    [Range(1, int.MaxValue)]
    public int PaymentModeId { get; set; }

    public int? BankAccountId { get; set; }
    public IReadOnlyList<HrmSalarySlipRow> UnpaidSlips { get; set; } = Array.Empty<HrmSalarySlipRow>();
    public IReadOnlyList<HrmSalaryPaymentRow> Payments { get; set; } = Array.Empty<HrmSalaryPaymentRow>();
    public IReadOnlyList<HrmOption> PaymentModes { get; set; } = Array.Empty<HrmOption>();
    public IReadOnlyList<HrmOption> Banks { get; set; } = Array.Empty<HrmOption>();
}
