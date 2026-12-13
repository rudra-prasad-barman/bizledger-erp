namespace BizLayer;

public static class DatabaseHelper
{
    public static void RequireText(string? value, string fieldName)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException($"{fieldName} is required.", fieldName);
        }
    }

    public static void RequireNonNegative(decimal value, string fieldName)
    {
        if (value < 0)
        {
            throw new ArgumentException($"{fieldName} cannot be negative.", fieldName);
        }
    }

    public static string CleanText(string? value)
        => string.IsNullOrWhiteSpace(value) ? "" : value.Trim();
}
