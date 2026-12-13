namespace DBLayer.Entities;

public static class BranchContextResolver
{
    public static BranchContextRecord Resolve(
        string role,
        int? assignedBranchId,
        string? assignedBCode,
        string? requestedBCode,
        IReadOnlyList<BranchOptionRecord> branches)
    {
        if (branches.Count == 0)
        {
            throw new InvalidOperationException("No active branches are configured for this company.");
        }

        var canSelectBranch = role is "ADMIN" or "HEAD OFFICE";
        if (!canSelectBranch)
        {
            if (assignedBCode is null ||
                !branches.Any(branch => string.Equals(branch.BCode, assignedBCode, StringComparison.Ordinal)))
            {
                throw new InvalidOperationException("The user does not have an active assigned branch.");
            }

            var assignedBranch = branches.Single(branch => branch.BCode == assignedBCode);
            return new BranchContextRecord(
                false, assignedBranchId, assignedBCode, assignedBranch.Name, new[] { assignedBranch });
        }

        var requested = string.IsNullOrWhiteSpace(requestedBCode) ? null : requestedBCode.Trim();
        if (requested is not null &&
            !branches.Any(branch => string.Equals(branch.BCode, requested, StringComparison.Ordinal)))
        {
            throw new ArgumentException("Select an active branch from Branch Master.", nameof(requestedBCode));
        }

        var options = new List<BranchOptionRecord>
        {
            new(null, null, "All Branches")
        };
        options.AddRange(branches);
        var selectedBranch = requested is null
            ? null
            : branches.Single(branch => branch.BCode == requested);
        return new BranchContextRecord(
            true, selectedBranch?.Id, requested, selectedBranch?.Name ?? "All Branches", options);
    }
}
