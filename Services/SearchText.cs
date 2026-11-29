using MicroMobility.Web.Models.Entities;

namespace MicroMobility.Web.Services;

public static class SearchText
{
    /// <summary>Запит виду «#12» — пошук за номером запису (так номери показані у списках).</summary>
    public static bool IsIdQuery(string s, out long id)
    {
        id = 0;
        return s.StartsWith('#') && long.TryParse(s[1..].Trim(), out id);
    }

    /// <summary>Пошук користувачів: «#номер» або частина пошти, імені, прізвища, телефону, «Ім’я Прізвище» чи «Прізвище Ім’я».</summary>
    public static IQueryable<User> SearchUsers(this IQueryable<User> users, string s) =>
        IsIdQuery(s, out var id)
            ? users.Where(u => u.UserId == id)
            : users.Where(u => u.Email.Contains(s) || u.FirstName.Contains(s) || u.LastName.Contains(s) || u.Phone.Contains(s)
                || (u.FirstName + " " + u.LastName).Contains(s) || (u.LastName + " " + u.FirstName).Contains(s));
}
