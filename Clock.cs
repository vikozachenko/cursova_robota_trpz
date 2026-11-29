namespace MicroMobility.Web;

/// <summary>Єдине джерело «зараз» для записів у БД. MySQL DATETIME без дробової частини ОКРУГЛЮЄ секунди,
/// тому час, що збережений «з округленням угору», міг опинитися в майбутньому відносно DateTime.UtcNow
/// (помилки «бронювання ще не настало» та порушення chk_trip_end_time). Тому всі часові мітки обрізаємо до секунди.</summary>
public static class Clock
{
    public static DateTime Now
    {
        get { var t = DateTime.UtcNow; return new DateTime(t.Ticks - t.Ticks % TimeSpan.TicksPerSecond, DateTimeKind.Utc); }
    }
}
