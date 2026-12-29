namespace PilatesStudio.Application.Common;

/// <summary>
/// Chuẩn hóa ô CSV chống tấn công chèn công thức bảng tính (CSV / Excel Formula Injection — SEC-003).
/// </summary>
public static class CsvSafe
{
    public static string EscapeCell(string? value)
    {
        var raw = value ?? "";
        var trimmed = raw.TrimStart();
        if (trimmed.Length > 0 && (trimmed[0] is '=' or '+' or '-' or '@' or '\t' or '\r'))
        {
            raw = "'" + raw;
        }
        return $"\"{raw.Replace("\"", "\"\"")}\"";
    }
}

