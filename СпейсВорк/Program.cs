using SpaceWork.Data;

var builder = WebApplication.CreateBuilder(args);
var databaseSetting = builder.Configuration["SpaceWork:DatabasePath"]
    ?? throw new InvalidOperationException("Укажи путь к базе в SpaceWork:DatabasePath.");
var databasePath = Path.GetFullPath(databaseSetting, builder.Environment.ContentRootPath);

builder.Services.AddRazorPages();
builder.Services.AddSingleton(new CatalogRepository(databasePath));

var app = builder.Build();
app.MapRazorPages();
app.Run();
