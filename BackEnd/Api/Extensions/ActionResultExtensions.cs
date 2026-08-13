using Common;
using Microsoft.AspNetCore.Mvc;

namespace Api;

public static class ActionResultExtensions
{
    public static IActionResult ToActionResult<T>(this ServiceResult<T> result) where T : class
    {
        if (result.IsSuccess)
            return new OkObjectResult(result);

        var code = result.StatusCode is >= 400 and < 600 ? result.StatusCode : 400;
        return new ObjectResult(result) { StatusCode = code };
    }
}
