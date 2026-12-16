namespace SQFLUPPY2.Models;

/// <summary>Настройки лобби в ответе REST API.</summary>
public sealed record LobbySettingsDto(string Difficulty, string BiomeMode, int BiomeIndex);

/// <summary>Представление лобби для Blazor-клиента.</summary>
public sealed record LobbyDto(
    string Code,
    string Name,
    bool HasPassword,
    string HostNickname,
    string Phase,
    int RoundNumber,
    LobbySettingsDto Settings,
    int MaxPlayers);

/// <summary>Тело POST /api/lobbies.</summary>
public sealed class CreateLobbyRequest
{
    public string Name { get; set; } = "";
    public string HostNickname { get; set; } = "";
    public string? Password { get; set; }
    public string Difficulty { get; set; } = Domain.Entities.LobbyDifficulty.Normal;
    public string BiomeMode { get; set; } = Domain.Entities.LobbyBiomeMode.Auto;
    public int BiomeIndex { get; set; }
}

/// <summary>Тело PUT /api/lobbies/{code}.</summary>
public sealed class UpdateLobbyRequest
{
    public string Name { get; set; } = "";
    public string Difficulty { get; set; } = Domain.Entities.LobbyDifficulty.Normal;
    public string BiomeMode { get; set; } = Domain.Entities.LobbyBiomeMode.Auto;
    public int BiomeIndex { get; set; }
}
