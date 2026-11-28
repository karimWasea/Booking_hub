namespace BookingHub.Application.Common;

public sealed class Result
{
    private Result(ServiceError? error) => Error = error;

    public ServiceError? Error { get; }

    public bool IsSuccess => Error is null;

    public static Result Success() => new(null);

    public static Result Failure(ServiceError error) => new(error);
}

public sealed class Result<T>
{
    private Result(T? value, ServiceError? error)
    {
        Value = value;
        Error = error;
    }

    public T? Value { get; }

    public ServiceError? Error { get; }

    public bool IsSuccess => Error is null;

    public static Result<T> Success(T value) => new(value, null);

    public static Result<T> Failure(ServiceError error) => new(default, error);
}
