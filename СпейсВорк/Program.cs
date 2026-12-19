using Microsoft.AspNetCore.Authentication;
using Microsoft.OpenApi;
using SpaceWork.Api;
using SpaceWork.Core;

var builder = WebApplication.CreateBuilder(args);
if (string.IsNullOrWhiteSpace(builder.Configuration["urls"]) &&
    string.IsNullOrWhiteSpace(builder.Configuration["http_ports"]))
{
    builder.WebHost.UseUrls("http://127.0.0.1:5048");
}

var database = new Workspace(Workspace.DefaultPath());
database.Initialize(Environment.GetEnvironmentVariable("SPACEWORK_ADMIN_PASSWORD"));
builder.Services.AddSingleton(database);
builder.Services.AddMemoryCache();
builder.Services.AddSingleton<SessionTokens>();
builder.Services.AddAuthentication("Bearer")
    .AddScheme<AuthenticationSchemeOptions, SessionAuthentication>("Bearer", _ => { });
builder.Services.AddAuthorization(options =>
    options.AddPolicy("Admin", policy => policy.RequireRole("admin")));
builder.Services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = true);
builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.RespectNullableAnnotations = true;
    options.SerializerOptions.RespectRequiredConstructorParameters = true;
});
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "СпейсВорк",
        Version = "v1",
        Description = "Войдите через POST /api/auth/login и вставьте значение token в Authorize. " +
                      "Указывайте московское время с точностью до минуты без суффикса часового пояса. " +
                      "Цены и суммы указаны в копейках."
    });
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        Description = "Токен сеанса из ответа на вход. Действует 2 часа или до выхода из системы."
    });
    options.OperationFilter<ProtectedOperationFilter>();
});

var app = builder.Build();
app.UseMiddleware<ApiErrors>();
app.UseSwagger();
app.UseSwaggerUI();
app.UseAuthentication();
app.UseAuthorization();
app.MapGet("/", () => Results.Redirect("/swagger")).ExcludeFromDescription();
app.MapGet("/health", () => TypedResults.Ok(new { status = "ok" }))
    .WithTags("Сервис").WithSummary("Проверить запуск сервера");
app.MapSpaceWork();
app.Run();
