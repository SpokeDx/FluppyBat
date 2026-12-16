using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using SQFLUPPY2.Domain.Common;
using SQFLUPPY2.Domain.Entities;
using SQFLUPPY2.Infrastructure.Data;
using SQFLUPPY2.Services;

namespace SQFLUPPY2.Tests;

/// <summary>
/// Изолированный реестр лобби с собственной базой SQLite во временной папке.
/// Каждый тест получает свой файл БД, поэтому тесты не мешают друг другу.
/// </summary>
public sealed class LobbyHarness : IDisposable
{
    private readonly string _directory;
    private readonly ServiceProvider _services;

    public LobbyHarness()
    {
        _directory = Path.Combine(Path.GetTempPath(), "fluppy-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_directory);

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<AppDbContext>(options =>
            options.UseSqlite($"Data Source={Path.Combine(_directory, "fluppy.db")}"));

        _services = services.BuildServiceProvider();

        using (IServiceScope scope = _services.CreateScope())
        {
            scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.EnsureCreated();
        }

        Registry = CreateRegistry();
    }

    public const string HostConnection = "conn-host";
    public const string GuestConnection = "conn-guest";

    public LobbyRegistry Registry { get; }

    /// <summary>
    /// Второй реестр над той же базой — имитация перезапуска приложения.
    /// </summary>
    public LobbyRegistry CreateRegistry() =>
        new(_services.GetRequiredService<IServiceScopeFactory>(), NullLogger<LobbyRegistry>.Instance);

    /// <summary>
    /// Scope с <see cref="AppDbContext"/> — чтобы тест мог записать лобби так же,
    /// как это делает CRUD-контроллер через репозиторий.
    /// </summary>
    public IServiceScope CreateScope() => _services.CreateScope();

    public Lobby CreateLobby(string name = "Пещера", string? password = null, string nickname = "Хозяин") =>
        Registry.Create(name, password, nickname, HostConnection).Unwrap();

    public void Dispose()
    {
        _services.Dispose();

        // SQLite держит файл открытым через пул соединений — освобождаем перед удалением папки.
        SqliteConnection.ClearAllPools();

        try { Directory.Delete(_directory, recursive: true); } catch { /* временная папка */ }
    }
}
