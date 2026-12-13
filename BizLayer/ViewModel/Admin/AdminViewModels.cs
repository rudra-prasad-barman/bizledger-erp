using System.ComponentModel.DataAnnotations;
using BizLayer.AppModel.Admin;

namespace BizLayer.ViewModel.Admin;

public sealed class NamedMasterViewModel
{
    public string Title { get; set; } = string.Empty;
    public string NameLabel { get; set; } = "Name";
    public string SaveUrl { get; set; } = string.Empty;
    public bool HasBranchDetails { get; set; }
    public int? Id { get; set; }

    [Required, StringLength(120)]
    public string Name { get; set; } = string.Empty;

    [StringLength(1000)]
    public string? Address { get; set; }

    [StringLength(30)]
    public string? Phone { get; set; }

    public bool IsActive { get; set; } = true;
    public IReadOnlyList<AdminMasterInfo> Items { get; set; } = Array.Empty<AdminMasterInfo>();
}

public sealed class AccountsGroupViewModel
{
    public IReadOnlyList<AccountGroupInfo> Items { get; set; } = Array.Empty<AccountGroupInfo>();
    public IReadOnlyList<AdminOptionInfo> ParentGroups { get; set; } = Array.Empty<AdminOptionInfo>();

    [Required, StringLength(100)]
    public string Name { get; set; } = string.Empty;

    public int? ParentId { get; set; }

    [Required, RegularExpression("ASSET|LIABILITY|INCOME|EXPENSE")]
    public string Nature { get; set; } = "ASSET";

    public bool AffectsGrossProfit { get; set; }
}

public sealed class CodeSequencePageViewModel
{
    public IReadOnlyList<CodeSequenceInfo> Items { get; set; } = Array.Empty<CodeSequenceInfo>();
}

public sealed class UpdateCodeSequenceViewModel
{
    [Range(1, int.MaxValue)]
    public int Id { get; set; }

    [StringLength(20)]
    public string Prefix { get; set; } = string.Empty;

    [Range(1, int.MaxValue)]
    public int StartFrom { get; set; }

    [Range(1, 10)]
    public int PadLength { get; set; }
}
