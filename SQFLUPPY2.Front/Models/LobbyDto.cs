namespace SQFLUPPY2.Front.Models;

public sealed class LobbySettingsDto
{
    public string Difficulty { get; set; } = "normal";
    public string BiomeMode { get; set; } = "auto";
    public int BiomeIndex { get; set; }
}

public sealed class LobbyDto
{
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public bool HasPassword { get; set; }
    public string HostNickname { get; set; } = "";
    public string Phase { get; set; } = "Waiting";
    public int RoundNumber { get; set; }
    public LobbySettingsDto Settings { get; set; } = new();
    public int MaxPlayers { get; set; } = 16;
}

public sealed class CreateLobbyForm
{
    public string Name { get; set; } = "";
    public string HostNickname { get; set; } = "";
    public string? Password { get; set; }
    public string Difficulty { get; set; } = "normal";
    public string BiomeMode { get; set; } = "auto";
    public int BiomeIndex { get; set; }
}

public sealed class UpdateLobbyForm
{
    public string Name { get; set; } = "";
    public string Difficulty { get; set; } = "normal";
    public string BiomeMode { get; set; } = "auto";
    public int BiomeIndex { get; set; }
}
