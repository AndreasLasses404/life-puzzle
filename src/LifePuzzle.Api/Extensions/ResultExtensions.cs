using LifePuzzle.Application.Common;
using LifePuzzle.Application.Common.Errors;

namespace LifePuzzle.Api.Extensions;

public static class ResultExtensions
{
    /// <summary>
    /// Converts a failed <see cref="Result"/> into the matching <see cref="IResult"/> problem response.
    /// Only call this when <see cref="Result.IsFailure"/> is true.
    /// </summary>
    public static IResult ToProblem(this Result result)
    {
        if (result.IsSuccess)
        {
            throw new InvalidOperationException("A successful result cannot be converted to a problem response.");
        }

        var error = result.Error!;

        var statusCode = error.Type switch
        {
            ErrorType.NotFound => StatusCodes.Status404NotFound,
            ErrorType.Validation => StatusCodes.Status400BadRequest,
            ErrorType.Conflict => StatusCodes.Status409Conflict,
            ErrorType.Forbidden => StatusCodes.Status403Forbidden,
            _ => StatusCodes.Status500InternalServerError,
        };

        return Results.Problem(
            detail: error.Message,
            statusCode: statusCode,
            extensions: new Dictionary<string, object?> { ["errorCode"] = error.Code });
    }
}
