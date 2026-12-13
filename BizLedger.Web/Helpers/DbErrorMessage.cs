using Npgsql;

namespace BizLedger.Web;

/// <summary>
/// Posting procedures raise their business rules with RAISE EXCEPTION (SQLSTATE P0001), for example
/// "Only 5 PCS available" or "No financial year defined for date ...". Those texts are written for
/// the user and should be shown instead of a generic "could not be posted" message. Any other
/// database or runtime error keeps the generic message (details stay in the log).
/// </summary>
public static class DbErrorMessage
{
    public static bool IsBusinessRule(Exception exception) =>
        exception is PostgresException { SqlState: PostgresErrorCodes.RaiseException };

    public static string For(Exception exception, string fallback) =>
        exception is PostgresException { SqlState: PostgresErrorCodes.RaiseException } pg ? pg.MessageText : fallback;
}
