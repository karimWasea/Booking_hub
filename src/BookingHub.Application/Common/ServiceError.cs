namespace BookingHub.Application.Common;

public enum ServiceErrorType
{
    Validation,
    NotFound,
    Conflict
}

public sealed record ServiceError(
    ServiceErrorType Type,
    string Title,
    string Detail,
    IReadOnlyDictionary<string, string[]>? ValidationErrors = null)
{
    public static ServiceError Validation(string propertyName, string message) =>
        new(
            ServiceErrorType.Validation,
            "Validation failed",
            message,
            new Dictionary<string, string[]> { [propertyName] = [message] });

    public static ServiceError NotFound(string title, string detail) =>
        new(ServiceErrorType.NotFound, title, detail);

    public static ServiceError Conflict(string title, string detail) =>
        new(ServiceErrorType.Conflict, title, detail);
}
