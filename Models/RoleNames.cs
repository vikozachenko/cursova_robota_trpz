namespace MicroMobility.Web.Models;

public static class RoleNames
{
    public const string Customer = "customer";
    public const string Administrator = "administrator";
    public const string Operator = "operator";
    public const string Technician = "technician";
    public const string AdminOrOperator = Administrator + "," + Operator;
    public const string Staff = Administrator + "," + Operator + "," + Technician;
    public static readonly string[] All = { Customer, Administrator, Operator, Technician };
}
