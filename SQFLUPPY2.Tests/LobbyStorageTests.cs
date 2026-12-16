using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SQFLUPPY2.Domain.Entities;
using SQFLUPPY2.Infrastructure.Data;
using SQFLUPPY2.Services;

namespace SQFLUPPY2.Tests;

/// <summary>
/// Связка "CRUD-контроллер → SQLite → кэш LobbyRegistry".
/// Контроллер пишет напрямую через репозиторий и потом зовёт Refresh/Remove,
/// поэтому проверяем именно этот сценарий.
/// </summary>
public class LobbyStorageTests
{
    [Fact]
    public void CrudLobby_SurvivesRestartAndStaysVisible()
    {
        using var harness = new LobbyHarness();

        // POST /api/lobbies глазами репозитория: лобби есть в БД, но в кэше реестра его нет.
        using (IServiceScope scope = harness.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var lobby = new Lobby
            {
                Code = "CRUD01",
                Name = "Из панели",
                NameKey = "из панели",
                HostNickname = "Админ",
                Settings = new LobbySettings()
            };
            lobby.Players.Add(new LobbyPlayer
            {
                LobbyCode = "CRUD01",
                Nickname = "Админ"
            });

            db.Lobbies.Add(lobby);
            db.SaveChanges();
        }

        harness.Registry.Refresh("CRUD01");
        Assert.NotNull(harness.Registry.FindByCode("CRUD01"));

        // Перезапуск приложения: у "игроков" нет соединений, но лобби из панели удаляться не должно.
        LobbyRegistry restarted = harness.CreateRegistry();

        Assert.NotNull(restarted.FindByCode("CRUD01"));
        Assert.NotNull(restarted.FindByName("из панели"));
    }

    [Fact]
    public void Refresh_PicksUpNewNameAndDropsOldOne()
    {
        using var harness = new LobbyHarness();
        Lobby lobby = harness.CreateLobby(name: "Старое", nickname: "Хозяин");

        using (IServiceScope scope = harness.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            Lobby row = db.Lobbies.First(l => l.Code == lobby.Code);
            row.Name = "Новое";
            row.NameKey = "новое";
            db.SaveChanges();
        }

        harness.Registry.Refresh(lobby.Code);

        // Ссылка на объект сохраняется: её держат тесты и хаб.
        Assert.Same(lobby, harness.Registry.FindByCode(lobby.Code));
        Assert.Equal("Новое", lobby.Name);
        Assert.Null(harness.Registry.FindByName("старое"));
        Assert.NotNull(harness.Registry.FindByName("новое"));
    }

    [Fact]
    public void Remove_DropsLobbyFromCacheAndConnectionMap()
    {
        using var harness = new LobbyHarness();
        Lobby lobby = harness.CreateLobby();

        harness.Registry.Remove(lobby.Code);

        Assert.Null(harness.Registry.FindByCode(lobby.Code));
        Assert.Null(harness.Registry.FindByConnection(LobbyHarness.HostConnection));
    }

    [Fact]
    public void PlayerState_IsNotWrittenToDatabaseOnEveryTick()
    {
        using var harness = new LobbyHarness();
        Lobby lobby = harness.CreateLobby();
        harness.Registry.StartGame(LobbyHarness.HostConnection, out _);

        for (int i = 0; i < 20; i++)
        {
            harness.Registry.UpdatePlayerState(LobbyHarness.HostConnection, 0.25f, 0.75f, i);
        }

        using (IServiceScope scope = harness.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            LobbyPlayer row = db.LobbyPlayers.AsNoTracking().First(p => p.LobbyCode == lobby.Code);

            // Позиции 20 Гц живут в памяти: в базе остались значения со старта раунда.
            Assert.Equal(0.5f, row.Y);
            Assert.Equal(0, row.Score);
        }
    }
}
