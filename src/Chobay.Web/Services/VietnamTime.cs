namespace Chobay.Web.Services;

/// <summary>
/// Quy đổi mốc thời gian UTC từ API sang múi giờ Việt Nam (UTC+7) ở tầng hiển thị
/// và chuyển ngược giờ địa phương người bán nhập trên giao diện về UTC khi gửi API.
/// </summary>
public static class VietnamTime
{
    public static readonly TimeZoneInfo Zone = ResolveVietnamZone();

    private static TimeZoneInfo ResolveVietnamZone()
    {
        foreach (var id in new[] { "SE Asia Standard Time", "Asia/Ho_Chi_Minh" })
        {
            try { return TimeZoneInfo.FindSystemTimeZoneById(id); }
            catch (TimeZoneNotFoundException) { }
            catch (InvalidTimeZoneException) { }
        }

        return TimeZoneInfo.CreateCustomTimeZone(
            "ICT",
            TimeSpan.FromHours(7),
            "Vietnam Standard Time",
            "Vietnam Standard Time");
    }

    public static DateTime ToVietnam(DateTime utc)
    {
        var normalized = utc.Kind == DateTimeKind.Unspecified
            ? DateTime.SpecifyKind(utc, DateTimeKind.Utc)
            : utc.ToUniversalTime();
        return TimeZoneInfo.ConvertTimeFromUtc(normalized, Zone);
    }

    public static string Format(DateTime utc)
        => ToVietnam(utc).ToString("dd/MM/yyyy HH:mm");

    public static string FormatShort(DateTime utc)
        => ToVietnam(utc).ToString("dd/MM HH:mm");

    public static DateTime ToUtcFromVietnam(DateTime vnLocal)
    {
        var unspec = DateTime.SpecifyKind(vnLocal, DateTimeKind.Unspecified);
        return TimeZoneInfo.ConvertTimeToUtc(unspec, Zone);
    }

    public static DateTime DateStartUtc(DateTime vnDate)
        => ToUtcFromVietnam(vnDate.Date);

    public static DateTime DateEndUtc(DateTime vnDate)
        => ToUtcFromVietnam(vnDate.Date.AddDays(1).AddSeconds(-1));
}
