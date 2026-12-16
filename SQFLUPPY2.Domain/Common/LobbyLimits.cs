namespace SQFLUPPY2.Domain.Common;

public static class LobbyLimits
{
    public const int MaxPlayers = 16;
    public const int RoomCodeLength = 6;
    public const int MinNameLength = 3;
    public const int MaxNameLength = 32;
    public const int MaxNicknameLength = 16;
    public const int MinPasswordLength = 4;
    public const int MaxPasswordLength = 64;
    public const string RoomCodeAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
    public static readonly TimeSpan ReservationWindow = TimeSpan.FromSeconds(60);
}
