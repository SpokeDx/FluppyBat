using System.Security.Cryptography;
using Microsoft.AspNetCore.Mvc;
using SQFLUPPY2.Domain.Common;
using SQFLUPPY2.Domain.Entities;
using SQFLUPPY2.Domain.Interfaces;
using SQFLUPPY2.Models;
using SQFLUPPY2.Services;

namespace SQFLUPPY2.Controllers;

/// <summary>
/// CRUD-контроллер лобби. Все операции выполняются через <see cref="ILobbyRepository"/>,
/// поэтому контроллер не знает, как именно устроено хранение (EF Core + SQLite).
///
/// После записи в БД контроллер сообщает об этом <see cref="LobbyRegistry"/>: SQLite — источник
/// истины, но у реестра есть горячий кэш для SignalR, и его нужно синхронизировать.
/// </summary>
[ApiController]
[Route("api/lobbies")]
public sealed class LobbiesController(ILobbyRepository repository, LobbyRegistry registry) : ControllerBase
{
    // GET /api/lobbies
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<LobbyDto>>> GetAll(CancellationToken ct)
    {
        var lobbies = await repository.GetAllAsync(ct);
        return Ok(lobbies
            .OrderByDescending(l => l.CreatedAt)
            .Select(Map)
            .ToList());
    }

    // GET /api/lobbies/ABC123
    [HttpGet("{code}")]
    public async Task<ActionResult<LobbyDto>> GetByCode(string code, CancellationToken ct)
    {
        var lobby = await repository.GetByCodeAsync(NormalizeCode(code), ct);
        return lobby is null ? NotFound() : Ok(Map(lobby));
    }

    // GET /api/lobbies/by-name/Пещера
    [HttpGet("by-name/{name}")]
    public async Task<ActionResult<LobbyDto>> GetByName(string name, CancellationToken ct)
    {
        var lobby = await repository.GetByNameAsync(NormalizeName(name), ct);
        return lobby is null ? NotFound() : Ok(Map(lobby));
    }

    // POST /api/lobbies
    [HttpPost]
    public async Task<ActionResult<LobbyDto>> Create(CreateLobbyRequest request, CancellationToken ct)
    {
        var name = (request.Name ?? "").Trim();
        var nickname = (request.HostNickname ?? "").Trim();

        if (name.Length < LobbyLimits.MinNameLength || name.Length > LobbyLimits.MaxNameLength)
            return BadRequest(new { error = LobbyErrors.InvalidName });

        if (nickname.Length is 0 or > LobbyLimits.MaxNicknameLength)
            return BadRequest(new { error = LobbyErrors.InvalidNickname });

        if (await repository.GetByNameAsync(NormalizeName(name), ct) is not null)
            return Conflict(new { error = LobbyErrors.NameTaken });

        var settings = new LobbySettings();
        settings.Apply(request.Difficulty, request.BiomeMode, request.BiomeIndex);
        if (!settings.IsValid())
            return BadRequest(new { error = "invalid_settings" });

        string? passwordError = ValidatePassword(request.Password, optional: true);
        if (passwordError is not null)
            return BadRequest(new { error = passwordError });

        var lobby = new Lobby
        {
            Code = await GenerateUniqueCodeAsync(ct),
            Name = name,
            NameKey = NormalizeName(name),
            HostNickname = nickname,
            Settings = settings,
            Phase = Domain.Enums.LobbyPhase.Waiting
        };

        if (!string.IsNullOrEmpty(request.Password))
        {
            var (hash, salt) = LobbyPasswordHasher.Create(request.Password);
            lobby.PasswordHash = hash;
            lobby.PasswordSalt = salt;
        }

        lobby.Players.Add(new LobbyPlayer
        {
            LobbyCode = lobby.Code,
            Nickname = nickname,
            ConnectionId = null,
            IsAlive = false
        });

        await repository.AddAsync(lobby, ct);
        registry.Refresh(lobby.Code);

        return CreatedAtAction(nameof(GetByCode), new { code = lobby.Code }, Map(lobby));
    }

    // PUT /api/lobbies/ABC123
    [HttpPut("{code}")]
    public async Task<ActionResult<LobbyDto>> Update(
        string code,
        UpdateLobbyRequest request,
        CancellationToken ct)
    {
        var lobby = await repository.GetByCodeAsync(NormalizeCode(code), ct);
        if (lobby is null) return NotFound();

        var name = (request.Name ?? "").Trim();
        if (name.Length < LobbyLimits.MinNameLength || name.Length > LobbyLimits.MaxNameLength)
            return BadRequest(new { error = LobbyErrors.InvalidName });

        string nameKey = NormalizeName(name);
        var sameName = await repository.GetByNameAsync(nameKey, ct);
        if (sameName is not null && !string.Equals(sameName.Code, lobby.Code, StringComparison.OrdinalIgnoreCase))
            return Conflict(new { error = LobbyErrors.NameTaken });

        lobby.Name = name;
        lobby.NameKey = nameKey;
        lobby.Settings.Apply(request.Difficulty, request.BiomeMode, request.BiomeIndex);
        lobby.UpdatedAt = DateTimeOffset.UtcNow;

        await repository.UpdateAsync(lobby, ct);
        registry.Refresh(lobby.Code);
        return Ok(Map(lobby));
    }

    // DELETE /api/lobbies/ABC123
    [HttpDelete("{code}")]
    public async Task<IActionResult> Delete(string code, CancellationToken ct)
    {
        var lobby = await repository.GetByCodeAsync(NormalizeCode(code), ct);
        if (lobby is null) return NotFound();

        await repository.DeleteAsync(lobby.Code, ct);
        registry.Remove(lobby.Code);
        return NoContent();
    }

    private async Task<string> GenerateUniqueCodeAsync(CancellationToken ct)
    {
        const string alphabet = LobbyLimits.RoomCodeAlphabet;
        char[] buffer = new char[LobbyLimits.RoomCodeLength];

        for (int attempt = 0; attempt < 100; attempt++)
        {
            for (int i = 0; i < buffer.Length; i++)
            {
                buffer[i] = alphabet[RandomNumberGenerator.GetInt32(alphabet.Length)];
            }

            string candidate = new(buffer);
            if (await repository.GetByCodeAsync(candidate, ct) is null)
                return candidate;
        }

        throw new InvalidOperationException("Не удалось сгенерировать уникальный код лобби.");
    }

    private static string? ValidatePassword(string? password, bool optional)
    {
        if (string.IsNullOrEmpty(password))
            return optional ? null : LobbyErrors.PasswordTooShort;

        if (password.Length < LobbyLimits.MinPasswordLength || password.Length > LobbyLimits.MaxPasswordLength)
            return LobbyErrors.PasswordTooShort;

        return null;
    }

    private static string NormalizeCode(string code) => (code ?? "").Trim().ToUpperInvariant();

    private static string NormalizeName(string name) => (name ?? "").Trim().ToLowerInvariant();

    private static LobbyDto Map(Lobby lobby) => new(
        lobby.Code,
        lobby.Name,
        lobby.HasPassword,
        lobby.HostNickname,
        lobby.Phase.ToString(),
        lobby.RoundNumber,
        new LobbySettingsDto(
            lobby.Settings.Difficulty,
            lobby.Settings.BiomeMode,
            lobby.Settings.BiomeIndex),
        LobbyLimits.MaxPlayers);
}
