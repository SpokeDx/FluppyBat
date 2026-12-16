namespace SQFLUPPY2.Domain.Common;

public static class LobbyErrors
{
    public const string LobbyNotFound = "lobby_not_found";
    public const string LobbyFull = "lobby_full";
    public const string NameTaken = "name_taken";
    public const string NicknameTaken = "nickname_taken";
    public const string WrongPassword = "wrong_password";
    public const string PasswordTooShort = "password_too_short";
    public const string InvalidName = "invalid_name";
    public const string InvalidNickname = "invalid_nickname";
    public const string NotInLobby = "not_in_lobby";
    public const string NotHost = "not_host";
    public const string AlreadyPlaying = "already_playing";
    public const string NotPlaying = "not_playing";
    public const string PlayerNotFound = "player_not_found";
}
