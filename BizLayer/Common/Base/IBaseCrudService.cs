namespace BizLayer.Common.Base;

public interface IBaseCrudService<TModel>
    where TModel : BaseModel
{
    Task<TModel?> GetAsync(int companyId, int id, CancellationToken cancellationToken = default);

    Task<PagedResult<TModel>> ListAsync(
        int companyId,
        int page,
        int pageSize,
        string? search,
        CancellationToken cancellationToken = default);

    Task<TModel> SaveAsync(
        int companyId,
        int userId,
        TModel model,
        CancellationToken cancellationToken = default);

    Task<bool> DeleteAsync(
        int companyId,
        int userId,
        int id,
        CancellationToken cancellationToken = default);
}
