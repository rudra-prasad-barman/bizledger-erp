using BizLayer.Common.Base;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace BizLedger.Web.Common;

public static class JsonResultHelper
{
    public static JsonResult Success<T>(
        T? data,
        string message = "Success",
        string code = "OK",
        int statusCode = StatusCodes.Status200OK)
    {
        return new JsonResult(ApiResult<T>.Ok(data, message, code))
        {
            StatusCode = statusCode
        };
    }

    public static JsonResult Failure(
        string message,
        string code = "ERROR",
        int statusCode = StatusCodes.Status400BadRequest,
        object? data = null)
    {
        return new JsonResult(ApiResult<object?>.Fail(data, message, code))
        {
            StatusCode = statusCode
        };
    }

    public static JsonResult ValidationFailure(ModelStateDictionary modelState)
    {
        ArgumentNullException.ThrowIfNull(modelState);

        var fieldErrors = modelState
            .Where(entry => entry.Value?.Errors.Count > 0)
            .GroupBy(entry => entry.Key, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(
                group => group.Key,
                group => group.SelectMany(entry => entry.Value!.Errors)
                    .Select(error => string.IsNullOrWhiteSpace(error.ErrorMessage)
                        ? "Invalid value."
                        : error.ErrorMessage)
                    .ToArray(),
                StringComparer.OrdinalIgnoreCase);

        return Failure(
            "Please correct the highlighted fields.",
            "VALIDATION_FAILED",
            StatusCodes.Status400BadRequest,
            new { fieldErrors });
    }
}
