using BizLayer.AppModel;

namespace BizLayer.Interfaces;

public interface IAuditService
{
    Task<AuditFilterOptions> GetFilterOptionsAsync(int companyId);
    Task<AuditSearchResult> SearchAsync(int companyId, AuditSearchFilter filter, string? bcode);
}
