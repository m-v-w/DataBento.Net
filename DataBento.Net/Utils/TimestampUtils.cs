namespace DataBento.Net.Utils;

public static class TimestampUtils
{
    public const ulong UndefTimestamp = ulong.MaxValue;
    private static readonly long UnixEpochTicks = DateTimeOffset.UnixEpoch.Ticks;
    public static ulong DateTimeToUnixNano(DateTime dt)
    {
        if(dt.Kind != DateTimeKind.Utc)
            throw new ArgumentException("DateTime must be in UTC");
        if(dt.Ticks < UnixEpochTicks)
            throw new ArgumentException("DateTime must be after Unix epoch");
        return (ulong)((dt.Ticks - UnixEpochTicks) * 100L);
    }

    public static DateTime UnixNanoToDateTime(ulong unixNano)
    {
        if(unixNano == UndefTimestamp)
            throw new ArgumentException("Undefined timestamp");
        return new DateTime(UnixNanoToTicks(unixNano), DateTimeKind.Utc);
    }
    public static long UnixNanoToTicks(ulong unixNano)
    {
        return checked((long)(unixNano / 100UL)) + UnixEpochTicks;
    }
    public static TimeSpan UnixNanoToTimeSpan(ulong unixNano)
    {
        var ticks = checked((long)(unixNano / 100UL));
        return new TimeSpan(ticks);
    }
}