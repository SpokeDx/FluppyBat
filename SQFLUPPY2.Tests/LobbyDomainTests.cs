using SQFLUPPY2.Domain.Entities;
using SQFLUPPY2.Domain.Enums;
using Xunit;

namespace SQFLUPPY2.Tests;

public sealed class LobbyDomainTests
{
    [Fact]
    public void StartRound_SetsPlayingPhaseAndResetsPlayers()
    {
        var lobby = new Lobby { Code = "ABC123", Name = "Test", HostNickname = "Host" };
        lobby.Players.Add(new LobbyPlayer { Nickname = "Host", ConnectionId = "conn1", Score = 15 });

        lobby.StartRound(42);

        Assert.Equal(LobbyPhase.Playing, lobby.Phase);
        Assert.Equal(1, lobby.RoundNumber);
        Assert.Equal(42, lobby.Seed);
        Assert.True(lobby.Players[0].IsAlive);
        Assert.Equal(0, lobby.Players[0].Score);
    }

    [Fact]
    public void RegisterDeath_CompletesRoundWhenAllConnectedPlayersDie()
    {
        var lobby = new Lobby { Code = "ABC123", Name = "Test", HostNickname = "Host" };
        var player = new LobbyPlayer { Nickname = "Host", ConnectionId = "conn1" };
        lobby.Players.Add(player);
        lobby.StartRound(100);

        lobby.RegisterDeath(player, 12);

        Assert.False(player.IsAlive);
        Assert.Equal(12, player.TotalScore);
        Assert.Equal(LobbyPhase.Waiting, lobby.Phase);
    }
}
