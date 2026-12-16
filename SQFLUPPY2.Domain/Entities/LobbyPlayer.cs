using SQFLUPPY2.Domain.Common;

namespace SQFLUPPY2.Domain.Entities;

public sealed class LobbyPlayer
{
    public int Id { get; set; }
    public string LobbyCode { get; set; } = "";
    public string Nickname { get; set; } = "";
    public string? ConnectionId { get; set; }
    public bool IsAlive { get; set; }
    public int Score { get; set; }
    public int TotalScore { get; set; }
    public float X { get; set; }
    public float Y { get; set; }
    public DateTimeOffset? ReservedUntil { get; set; }

    public bool IsConnected => ConnectionId is not null;
    public bool IsSpectating => !IsAlive;

    public void MarkDisconnected(DateTimeOffset now)
    {
        ConnectionId = null;
        IsAlive = false;
        ReservedUntil = now + LobbyLimits.ReservationWindow;
    }

    public void Reconnect(string connectionId)
    {
        ConnectionId = connectionId;
        ReservedUntil = null;
    }

    public void ResetForRound()
    {
        IsAlive = IsConnected;
        Score = 0;
        X = 0f;
        Y = 0.5f;
    }
}
