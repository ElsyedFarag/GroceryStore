namespace GroceryStore.Application.Common;

/// <summary>
/// Wraps a service outcome so controllers can distinguish "worked", "not found", and
/// "business rule violated" without relying on exceptions for expected, common cases.
/// </summary>
public class Result
{
    public bool Succeeded { get; protected init; }
    public string[] Errors { get; protected init; } = Array.Empty<string>();

    public static Result Success() => new() { Succeeded = true };
    public static Result Failure(params string[] errors) => new() { Succeeded = false, Errors = errors };
}

public class Result<T> : Result
{
    public T? Data { get; private init; }

    public static Result<T> Success(T data) => new() { Succeeded = true, Data = data };
    public new static Result<T> Failure(params string[] errors) => new() { Succeeded = false, Errors = errors };
}
