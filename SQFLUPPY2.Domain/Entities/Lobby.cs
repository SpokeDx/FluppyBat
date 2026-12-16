using SQFLUPPY2.Domain.Common;
using SQFLUPPY2.Domain.Enums;

namespace SQFLUPPY2.Domain.Entities;

public sealed class Lobby
{
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string NameKey { get; set; } = "";
    public string? PasswordHash { get; set; }
    public string? PasswordSalt { get; set; }
    public string HostNickname { get; set; } = "";
    public List<LobbyPlayer> Players { get; set; } = [];
    public LobbySettings Settings { get; set; } = new();
    public LobbyPhase Phase { get; set; } = LobbyPhase.Waiting;
    public int RoundNumber { get; set; }
    public int Seed { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    public bool HasPassword => PasswordHash is not null;
    public bool IsFull => Players.Count >= LobbyLimits.MaxPlayers;
    public int ConnectedCount => Players.Count(p => p.IsConnected);
    public bool HasOnlinePlayers => ConnectedCount > 0;

    public LobbyPlayer? FindPlayer(string nickname) =>
        Players.FirstOrDefault(p => string.Equals(p.Nickname, nickname, StringComparison.OrdinalIgnoreCase));

    public LobbyPlayer? FindPlayerByConnection(string connectionId) =>
        Players.FirstOrDefault(p => p.ConnectionId == connectionId);

    public void StartRound(int seed)
    {
        Phase = LobbyPhase.Playing;
        RoundNumber++;
        Seed = seed;
        foreach (var player in Players)
        {
            player.ResetForRound();
        }
        UpdatedAt = DateTimeOffset.UtcNow;
    }

    public void RegisterDeath(LobbyPlayer player, int score)
    {
        if (!player.IsAlive) return;
        player.IsAlive = false;
        player.Score = Math.Max(0, score);
        player.TotalScore += player.Score;
        UpdatedAt = DateTimeOffset.UtcNow;
        CheckRoundCompletion();
    }

    public void CheckRoundCompletion()
    {
        if (Phase == LobbyPhase.Playing && Players.Where(p => p.IsConnected).All(p => !p.IsAlive))
        {
            Phase = LobbyPhase.Waiting;
        }
    }

    public void TransferHostIfNeeded()
    {
        var host = FindPlayer(HostNickname);
        if (host is { IsConnected: true }) return;

        var next = Players.FirstOrDefault(p => p.IsConnected);
        if (next is not null)
        {
            HostNickname = next.Nickname;
        }
    }
}
