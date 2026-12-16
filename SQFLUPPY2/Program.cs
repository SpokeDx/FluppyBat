using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using SQFLUPPY2.Domain.Interfaces;
using SQFLUPPY2.Hubs;
using SQFLUPPY2.Infrastructure.Data;
using SQFLUPPY2.Infrastructure.Repositories;
using SQFLUPPY2.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddSignalR();

// Реестр активных игровых сессий (in-memory, real-time).
builder.Services.AddSingleton<LobbyRegistry>();

// Слой доступа к данным: EF Core + SQLite + паттерн "Репозиторий".
// SQLite не создаёт папку под файл БД, поэтому путь приводим к абсолютному
// (от корня проекта) и каталог создаём сами.
var sqlite = new SqliteConnectionStringBuilder(
    builder.Configuration.GetConnectionString("Default") ?? "Data Source=App_Data/fluppy.db");

if (!Path.IsPathRooted(sqlite.DataSource))
{
    sqlite.DataSource = Path.Combine(builder.Environment.ContentRootPath, sqlite.DataSource);
}

Directory.CreateDirectory(Path.GetDirectoryName(sqlite.DataSource)!);

builder.Services.AddDbContext<AppDbContext>(options => options.UseSqlite(sqlite.ToString()));

builder.Services.AddScoped<ILobbyRepository, LobbyRepository>();

// Blazor WASM (SQFLUPPY2.Front) работает на другом порту, поэтому нужен CORS.
const string frontPolicy = "front";
builder.Services.AddCors(options =>
{
    options.AddPolicy(frontPolicy, policy =>
        policy.AllowAnyOrigin()
              .AllowAnyHeader()
              .AllowAnyMethod());
});

var app = builder.Build();

// Для учебного проекта база создаётся автоматически при первом запуске.
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.EnsureCreated();
}

app.UseCors(frontPolicy);
app.UseDefaultFiles();
app.UseStaticFiles();
app.UseRouting();

app.MapControllers();
app.MapHub<GameHub>("/gameHub");

app.Run();
