namespace MicroMobility.Web.Services;

/// <summary>Поточний час без часток секунди: MySQL DATETIME округлює секунди, тому обрізаємо їх самі.</summary>
public static class Clock
{
    public static DateTime Now
    {
        get { var t = DateTime.UtcNow; return new DateTime(t.Ticks - t.Ticks % TimeSpan.TicksPerSecond, DateTimeKind.Utc); }
    }
}
