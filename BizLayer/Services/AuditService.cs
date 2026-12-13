using BizLayer.AppModel;
using BizLayer.Interfaces;
using DBLayer.Repositories;

namespace BizLayer.Services;

public sealed class AuditService : IAuditService
{
    private const int PageSize = 50;
    private static readonly HashSet<string> Operations = new(
        new[] { "INSERT", "UPDATE", "DELETE" }, StringComparer.Ordinal);
    private readonly AuditRepository _repository;

    public AuditService(AuditRepository repository)
    {
        _repository = repository;
    }

    public async Task<AuditFilterOptions> GetFilterOptionsAsync(int companyId)
    {
        var options = await _repository.GetFilterOptionsAsync(companyId);
        return new AuditFilterOptions(
            options.Tables,
            options.Users.Select(x => new AuditFilterOption(x.Id, x.Name)).ToArray());
    }

    public async Task<AuditSearchResult> SearchAsync(
        int companyId, AuditSearchFilter filter, string? bcode)
    {
        var options = await _repository.GetFilterOptionsAsync(companyId);
        if (!string.IsNullOrWhiteSpace(filter.TableName) &&
            !options.Tables.Contains(filter.TableName, StringComparer.Ordinal))
        {
            throw new ArgumentException("Select a table from the available audit records.");
        }

        if (filter.UserId.HasValue && options.Users.All(x => x.Id != filter.UserId.Value))
        {
            throw new ArgumentException("Select a user from the current company.");
        }

        if (!string.IsNullOrWhiteSpace(filter.Operation) && !Operations.Contains(filter.Operation))
        {
            throw new ArgumentException("Select a valid audit operation.");
        }

        if (filter.From.HasValue && filter.To.HasValue &&
            filter.From.Value.Date > filter.To.Value.Date)
        {
            throw new ArgumentException("The start date cannot be after the end date.");
        }

        if (filter.Page < 1)
        {
            throw new ArgumentException("The page number must be positive.");
        }

        DateTime? from = filter.From.HasValue
            ? DateTime.SpecifyKind(filter.From.Value.Date, DateTimeKind.Local).ToUniversalTime()
            : null;
        DateTime? to = filter.To.HasValue
            ? DateTime.SpecifyKind(filter.To.Value.Date.AddDays(1).AddTicks(-10), DateTimeKind.Local).ToUniversalTime()
            : null;
        var result = await _repository.SearchAsync(
            companyId, filter.TableName, filter.RecordId?.Trim(),
            filter.UserId, filter.Operation, from, to, filter.Page, PageSize, bcode);

        var page = filter.Page;
        var pageCount = Math.Max(1, (int)Math.Ceiling(result.Total / (double)PageSize));
        if (page > pageCount)
        {
            page = pageCount;
            result = await _repository.SearchAsync(
                companyId, filter.TableName, filter.RecordId?.Trim(),
                filter.UserId, filter.Operation, from, to, page, PageSize, bcode);
        }

        return new AuditSearchResult(
            result.Rows.Select(Map).ToArray(), result.Total, page, PageSize);
    }

    private static AuditRecord Map(DBLayer.Entities.AuditRecord record) => new(
        record.Id, record.TableName, record.RecordId, record.Operation, record.UserId,
        record.UserName, record.IpAddress, record.ChangedAt, record.OldData, record.NewData);
}
