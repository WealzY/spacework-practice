using System.Globalization;
using System.Text.Json;
using SpaceWork.Core;

namespace SpaceWork.Api;

internal sealed record RegisterInput(string Name, string Email, string Password);
internal sealed record Credentials(string Email, string Password);
internal sealed record BookingInput(long SpaceId, DateTime Start, DateTime End);
internal sealed record IssueInput(long UserId, long PlanId, DateOnly StartsOn);
internal sealed record SpaceInput(long Id, string Name, string Kind, int Capacity, double MapX, double MapY, long RateId);

internal static class Routes
{
    public static void MapSpaceWork(this WebApplication app)
    {
        var auth = app.MapGroup("/api/auth").WithTags("Вход и регистрация");
        auth.MapPost("/register", (Workspace db, RegisterInput input) =>
        {
            var user = db.Register(input.Name, input.Email, input.Password);
            return TypedResults.Created("/api/me", user);
        }).WithSummary("Зарегистрировать клиента").ProducesProblem(400).ProducesProblem(409);

        auth.MapPost("/login", (Workspace db, Credentials input, SessionTokens tokens) =>
            tokens.Issue(db.Login(input.Email, input.Password)))
            .WithSummary("Получить токен сеанса").ProducesProblem(400).ProducesProblem(401);

        var account = app.MapGroup("/api").RequireAuthorization().WithTags("Личный кабинет");
        account.MapPost("/auth/logout", (HttpContext http, SessionTokens tokens) =>
        {
            tokens.Revoke(http.Request.Headers.Authorization.ToString()[7..]);
            return TypedResults.NoContent();
        }).WithSummary("Выйти из системы");
        account.MapGet("/me", (HttpContext http) => Current(http).User)
            .WithSummary("Моя учётная запись");
        account.MapGet("/memberships", (HttpContext http) => Current(http).Memberships())
            .WithSummary("Мои абонементы");

        var reservations = app.MapGroup("/api").RequireAuthorization().WithTags("Бронирование");
        reservations.MapGet("/spaces", (HttpContext http, string start, string end) =>
            Current(http).Spaces(ReadTime(start), ReadTime(end)))
            .WithSummary("Показать места и их занятость")
            .WithDescription("Формат start и end — ГГГГ-ММ-ДДTчч:мм по Москве. Пример 2027-01-10T14:00 или 2027-01-10T11:00:00Z в UTC.")
            .ProducesProblem(400);

        reservations.MapPost("/bookings/preview", (HttpContext http, BookingInput input) =>
            Current(http).Preview(input.SpaceId, input.Start, input.End))
            .WithSummary("Рассчитать стоимость с учётом абонемента")
            .ProducesProblem(400).ProducesProblem(404).ProducesProblem(409);

        reservations.MapPost("/bookings", (HttpContext http, BookingInput input) =>
        {
            var booking = Current(http).Book(input.SpaceId, input.Start, input.End);
            return TypedResults.Created("/api/bookings", booking);
        }).WithSummary("Забронировать место и получить код пропуска")
            .ProducesProblem(400).ProducesProblem(404).ProducesProblem(409);

        reservations.MapGet("/bookings", (HttpContext http) => Current(http).Bookings())
            .WithSummary("Мои брони или все брони для администратора");

        reservations.MapPost("/bookings/{id:long}/cancel", (HttpContext http, long id) =>
        {
            Current(http).Cancel(id);
            return TypedResults.NoContent();
        }).WithSummary("Отменить бронь")
            .ProducesProblem(403).ProducesProblem(404).ProducesProblem(409);

        var admin = app.MapGroup("/api/admin").WithTags("Администратор")
            .RequireAuthorization("Admin");
        MapAdmin(admin);
    }

    private static Session Current(HttpContext http) => http.Features.Get<Session>()
        ?? throw new PracticeException("Войдите в систему.", 401);

    // Время из строки запроса без часового пояса трактуется как московское даже в Docker.
    private static DateTime ReadTime(string text)
    {
        if (DateTime.TryParseExact(text, ["yyyy-MM-dd'T'HH:mm", "yyyy-MM-dd'T'HH:mm:ss"],
            CultureInfo.InvariantCulture, DateTimeStyles.None, out var time))
            return time;
        if (DateTime.TryParseExact(text, ["yyyy-MM-dd'T'HH:mm'Z'", "yyyy-MM-dd'T'HH:mm:ss'Z'"],
            CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out time))
            return time;
        throw new PracticeException("Укажите дату и время по Москве в формате ГГГГ-ММ-ДДTчч:мм.");
    }

    private static void MapAdmin(RouteGroupBuilder admin)
    {
        const string saveNote = "Для создания укажите id = 0, для изменения — номер существующей записи.";
        admin.MapGet("/clients", (HttpContext http) => Current(http).Clients())
            .WithSummary("Список клиентов");
        admin.MapGet("/plans", (HttpContext http) => Current(http).Plans())
            .WithSummary("Виды абонементов");
        admin.MapPut("/plans", (HttpContext http, Plan plan) =>
        {
            Current(http).SavePlan(plan);
            return TypedResults.NoContent();
        }).WithSummary("Сохранить вид абонемента").WithDescription(saveNote);
        admin.MapPost("/memberships", (HttpContext http, IssueInput input) =>
        {
            Current(http).Issue(input.UserId, input.PlanId, input.StartsOn);
            return TypedResults.NoContent();
        }).WithSummary("Выдать абонемент клиенту");

        admin.MapGet("/rates", (HttpContext http) => Current(http).Rates())
            .WithSummary("Список тарифов");
        admin.MapPut("/rates", (HttpContext http, Rate rate) =>
        {
            Current(http).SaveRate(rate);
            return TypedResults.NoContent();
        }).WithSummary("Сохранить тариф").WithDescription(saveNote);
        admin.MapPut("/spaces", (HttpContext http, SpaceInput input) =>
        {
            Current(http).SaveSpace(input.Id, input.Name, input.Kind, input.Capacity,
                input.MapX, input.MapY, input.RateId);
            return TypedResults.NoContent();
        }).WithSummary("Сохранить место")
            .WithDescription(saveNote + " Тип kind — desk или meeting_room, координаты от 0 до 100.");
        admin.MapPost("/catalog", (HttpContext http, JsonElement catalog) =>
            Current(http).Import(catalog.GetRawText()))
            .WithSummary("Импортировать каталог с массивами rates и spaces из JSON")
            .WithDescription("""
                Пример для импорта одного тарифа и одного места. Существующие записи с тем же названием обновляются.

                ```json
                {
                  "rates": [{"name": "Почасовой", "hourly_price_kopecks": 15000}],
                  "spaces": [{"name": "Стол 10", "kind": "desk", "capacity": 1, "map_x": 10, "map_y": 30, "rate": "Почасовой"}]
                }
                ```
                """);

        const string mime = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
        admin.MapGet("/report", (HttpContext http) =>
            TypedResults.File(Current(http).ExportReport(), mime, "bookings.xlsx"))
            .WithSummary("Скачать отчёт по бронированиям в Excel")
            .Produces(200, typeof(byte[]), mime);
    }
}
