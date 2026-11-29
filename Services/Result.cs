namespace MicroMobility.Web.Services;

public class Result
{
    public bool Ok { get; init; }
    public string? Error { get; init; }
    public static Result Success() => new() { Ok = true };
    public static Result Fail(string error) => new() { Ok = false, Error = error };
}

public class Result<T> : Result
{
    public T? Value { get; init; }
    public static Result<T> Success(T value) => new() { Ok = true, Value = value };
    public new static Result<T> Fail(string error) => new() { Ok = false, Error = error };
}
