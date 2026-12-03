using BookingHub.BuildingBlocks.Domain.Primitives;
using Microsoft.AspNetCore.Http;
using HttpResult = Microsoft.AspNetCore.Http.IResult;

namespace BookingHub.BuildingBlocks.Web.Extensions;

public static class ResultExtensions
{
    public static HttpResult ToHttpResult(this Error error)
    {
        ArgumentNullException.ThrowIfNull(error);

        return error.Type switch
        {
            ErrorType.Validation => ToValidationProblem(error),
            ErrorType.NotFound => ToProblem(error, StatusCodes.Status404NotFound),
            ErrorType.Conflict => ToProblem(error, StatusCodes.Status409Conflict),
            _ => throw new ArgumentOutOfRangeException(
                nameof(error),
                error.Type,
                "Unknown domain error type.")
        };
    }

    private static HttpResult ToProblem(Error error, int statusCode)
    {
        Dictionary<string, object?> extensions = new()
        {
            ["errorCode"] = error.Code
        };

        return Results.Problem(
            title: error.Title,
            detail: error.Message,
            statusCode: statusCode,
            extensions: extensions);
    }

    private static HttpResult ToValidationProblem(Error error)
    {
        Dictionary<string, string[]> errors = error.ValidationErrors is { Count: > 0 }
            ? error.ValidationErrors.ToDictionary(pair => pair.Key, pair => pair.Value)
            : new Dictionary<string, string[]>
            {
                [string.IsNullOrWhiteSpace(error.Code) ? "Request" : error.Code] = [error.Message]
            };

        Dictionary<string, object?> extensions = new()
        {
            ["errorCode"] = error.Code
        };

        return Results.ValidationProblem(
            errors,
            title: error.Title,
            detail: error.Message,
            extensions: extensions);
    }
}
