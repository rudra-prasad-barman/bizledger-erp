namespace BizLayer.Common.Base;

public class BaseModel
{
    public int Id { get; set; }
    public int CompanyId { get; set; }
    public DateTimeOffset? CreatedAt { get; set; }
    public int? CreatedBy { get; set; }
}
