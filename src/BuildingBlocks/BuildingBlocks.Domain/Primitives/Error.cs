namespace BookingHub.BuildingBlocks.Domain.Primitives;

public enum ErrorType
{
    Validation = 1,
    NotFound = 2,
    Conflict = 3
}

public sealed record Error(
    string Code,
    string Title,
    string Message,
    ErrorType Type,
    IReadOnlyDictionary<string, string[]>? ValidationErrors = null)
{
    public static Error Validation(string code, string propertyName, string message) =>
        new(
            code,
            "Validation failed",
            message,
            ErrorType.Validation,
            new Dictionary<string, string[]> { [propertyName] = [message] });

    public static Error Validation(string code, string message) =>
        new(
            code,
            "Validation failed",
            message,
            ErrorType.Validation,
            new Dictionary<string, string[]> { [code] = [message] });

    public static Error NotFound(string code, string title, string message) =>
        new(code, title, message, ErrorType.NotFound);

    public static Error Conflict(string code, string title, string message) =>
        new(code, title, message, ErrorType.Conflict);
}
