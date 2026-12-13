namespace DBLayer.Common.Base;

public interface IBaseRepository<TModel>
    where TModel : class
{
    Task<TModel?> GetAsync(int companyId, int id, CancellationToken cancellationToken = default);

    Task<(IReadOnlyList<TModel> Items, int TotalCount)> ListAsync(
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
