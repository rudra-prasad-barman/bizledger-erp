using DBLayer.Common.Base;

namespace BizLayer.Common.Base;

public abstract class BaseService<TModel, TRepository> : IBaseCrudService<TModel>
    where TModel : BaseModel
    where TRepository : IBaseRepository<TModel>
{
    protected BaseService(TRepository repository)
    {
        Repository = repository;
    }

    protected TRepository Repository { get; }

    public virtual Task<TModel?> GetAsync(
        int companyId,
        int id,
        CancellationToken cancellationToken = default)
    {
        ValidateScope(companyId);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(id);
        return Repository.GetAsync(companyId, id, cancellationToken);
    }

    public virtual async Task<PagedResult<TModel>> ListAsync(
        int companyId,
        int page,
        int pageSize,
        string? search,
        CancellationToken cancellationToken = default)
    {
        ValidateScope(companyId);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(page);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(pageSize);

        var result = await Repository.ListAsync(companyId, page, pageSize, search, cancellationToken);
        return new PagedResult<TModel>(result.Items, result.TotalCount, page, pageSize);
    }

    public virtual Task<TModel> SaveAsync(
        int companyId,
        int userId,
        TModel model,
        CancellationToken cancellationToken = default)
    {
        ValidateScope(companyId);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(userId);
        ArgumentNullException.ThrowIfNull(model);
        ArgumentOutOfRangeException.ThrowIfNegative(model.Id);

        model.CompanyId = companyId;
        if (model.Id <= 0)
        {
            model.CreatedBy = userId;
        }
        return Repository.SaveAsync(companyId, userId, model, cancellationToken);
    }

    public virtual Task<bool> DeleteAsync(
        int companyId,
        int userId,
        int id,
        CancellationToken cancellationToken = default)
    {
        ValidateScope(companyId);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(userId);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(id);
        return Repository.DeleteAsync(companyId, userId, id, cancellationToken);
    }

    private static void ValidateScope(int companyId)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(companyId);
    }
}
