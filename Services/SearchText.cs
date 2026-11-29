namespace MicroMobility.Web.Services;

public static class SearchText
{
    /// <summary>Запит виду «#12» — пошук за номером запису (так номери показані у списках).</summary>
    public static bool IsIdQuery(string s, out long id)
    {
        id = 0;
        return s.StartsWith('#') && long.TryParse(s[1..].Trim(), out id);
    }
}
