using BizLayer.AppModel;
using BizLayer.Interfaces;
using DBLayer.Repositories;

namespace BizLayer.Services;

public sealed class BranchContextService : IBranchContextService
{
    private readonly BranchRepository _repository;

    public BranchContextService(BranchRepository repository)
    {
        _repository = repository;
    }

    public async Task<BranchContextInfo> GetAsync(
        int companyId, int userId, string? requestedBCode)
    {
        var context = await _repository.GetContextAsync(companyId, userId, requestedBCode);
        return new BranchContextInfo(
            context.CanSelectBranch,
            context.BranchId,
            context.BCode,
            context.BranchName,
            context.Branches.Select(branch =>
                new BranchOptionInfo(branch.Id, branch.BCode, branch.Name)).ToArray());
    }
}
