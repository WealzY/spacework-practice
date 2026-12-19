using Microsoft.Data.Sqlite;
using SpaceWork.Core;

namespace SpaceWork.Api;

internal sealed class ApiErrors(RequestDelegate next, ILogger<ApiErrors> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (PracticeException error) when (!context.Response.HasStarted)
        {
            await Results.Problem(statusCode: error.StatusCode, detail: error.Message).ExecuteAsync(context);
        }
        catch (BadHttpRequestException error) when (!context.Response.HasStarted)
        {
            await Results.Problem(statusCode: error.StatusCode, detail: "Проверьте параметры запроса.")
                .ExecuteAsync(context);
        }
        catch (SqliteException error) when (error.SqliteErrorCode is 5 or 6 && !context.Response.HasStarted)
        {
            await Results.Problem(statusCode: 503, detail: "База данных занята. Повторите запрос позже.")
                .ExecuteAsync(context);
        }
        catch (Exception error) when (!context.Response.HasStarted && !context.RequestAborted.IsCancellationRequested)
        {
            logger.LogError(error, "Ошибка при обработке запроса {Path}", context.Request.Path);
            await Results.Problem(statusCode: 500, detail: "Ошибка сервера при выполнении операции.")
                .ExecuteAsync(context);
        }
    }
}
