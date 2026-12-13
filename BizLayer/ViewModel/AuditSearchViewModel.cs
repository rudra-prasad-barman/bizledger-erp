using System.ComponentModel.DataAnnotations;
using BizLayer.AppModel;

namespace BizLayer.ViewModel;

public sealed class AuditSearchViewModel
{
    [StringLength(80)]
    public string? TableName { get; set; }

    [StringLength(80)]
    public string? RecordId { get; set; }

    public int? UserId { get; set; }

    [StringLength(6)]
    public string? Operation { get; set; }

    [DataType(DataType.Date)]
    public DateTime? From { get; set; } = DateTime.Today.AddDays(-30);

    [DataType(DataType.Date)]
    public DateTime? To { get; set; } = DateTime.Today;

    [Range(1, int.MaxValue)]
    public int Page { get; set; } = 1;
    public string? BCode { get; set; }
    public IReadOnlyList<BranchOptionInfo> Branches { get; set; } = Array.Empty<BranchOptionInfo>();

    public const int PageSize = 50;
    public string? Error { get; set; }
    public int Total { get; set; }
    public IReadOnlyList<string> Tables { get; set; } = Array.Empty<string>();
    public IReadOnlyList<AuditFilterOption> Users { get; set; } = Array.Empty<AuditFilterOption>();
    public IReadOnlyList<AuditRecord> Rows { get; set; } = Array.Empty<AuditRecord>();

    public int PageCount => Math.Max(1, (int)Math.Ceiling(Total / (double)PageSize));
}
