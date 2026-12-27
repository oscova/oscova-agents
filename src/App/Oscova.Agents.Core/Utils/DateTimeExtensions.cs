namespace Oscova.Agents.Core.Utils;

public static class DateTimeExtensions
{
    /// <summary>
    /// Converts a <see cref="DateTimeOffset"/> to the specified timezone.
    /// </summary>
    public static DateTimeOffset ToUserTime(this DateTimeOffset dateTime, TimeZoneInfo timeZone)
    {
        return TimeZoneInfo.ConvertTime(dateTime, timeZone);
    }
}
