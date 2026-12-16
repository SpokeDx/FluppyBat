using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SQFLUPPY2.Domain.Common;
using SQFLUPPY2.Domain.Entities;
using SQFLUPPY2.Domain.Enums;
using SQFLUPPY2.Infrastructure.Data;
using SQFLUPPY2.Models;

namespace SQFLUPPY2.Services
{
    /// <summary>
    /// Потокобезопасный реестр лобби.
    ///
    /// Единственное хранилище — SQLite (см. <see cref="AppDbContext"/>). В памяти держится
    /// "горячий" кэш объектов, потому что рассылка позиций идёт 20 раз в секунду и ходить
    /// за этим в базу нельзя.
    ///
    /// Правило: любое изменение, которое должно пережить перезапуск, пишется в БД через
    /// <see cref="SaveLobby"/>. Позиции игроков (X/Y/Score во время раунда) живут только
    /// в памяти и попадают в базу при смерти игрока или старте нового раунда.
    /// </summary>
    public sealed class LobbyRegistry
    {
        public static readonly TimeSpan ReservationWindow = TimeSpan.FromSeconds(60);

        private readonly object _sync = new();
        private readonly Dictionary<string, Lobby> _byCode = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, string> _codeByName = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, string> _lobbyByConnection = new(StringComparer.Ordinal);
        private readonly IServiceScopeFactory _scopes;
        private readonly ILogger<LobbyRegistry> _logger;

        /// <summary>
        /// Реестр живёт как Singleton, а <see cref="AppDbContext"/> — Scoped.
        /// Поэтому контекст берём из фабрики scope'ов на каждую запись в БД.
        /// </summary>
        public LobbyRegistry(IServiceScopeFactory scopes, ILogger<LobbyRegistry> logger)
        {
            _scopes = scopes;
            _logger = logger;
            LoadCache();
        }

        public LobbyResult Create(string? name, string? password, string? nickname, string connectionId)
        {
            string lobbyName = (name ?? "").Trim();
            string player = (nickname ?? "").Trim();

            if (lobbyName.Length < 3 || lobbyName.Length > LobbyLimits.MaxNameLength)
                return LobbyResult.Fail(LobbyErrors.InvalidName);

            if (!IsNicknameValid(player))
                return LobbyResult.Fail(LobbyErrors.InvalidNickname);

            string? passwordError = ValidatePassword(password, optional: true);
            if (passwordError is not null)
                return LobbyResult.Fail(passwordError);

            lock (_sync)
            {
                PurgeExpired();

                string nameKey = NormalizeName(lobbyName);
                if (_codeByName.ContainsKey(nameKey))
                    return LobbyResult.Fail(LobbyErrors.NameTaken);

                var lobby = new Lobby
                {
                    Code = GenerateCode(),
                    Name = lobbyName,
                    NameKey = nameKey,
                    HostNickname = player,
                    Seed = RandomNumberGenerator.GetInt32(int.MaxValue),
                    RoundNumber = 0
                };

                if (!string.IsNullOrEmpty(password))
                {
                    var (hash, salt) = LobbyPasswordHasher.Create(password);
                    lobby.PasswordHash = hash;
                    lobby.PasswordSalt = salt;
                }

                lobby.Players.Add(new LobbyPlayer
                {
                    LobbyCode = lobby.Code,
                    Nickname = player,
                    ConnectionId = connectionId,
                    IsAlive = false
                });

                _byCode[lobby.Code] = lobby;
                _codeByName[nameKey] = lobby.Code;
                _lobbyByConnection[connectionId] = lobby.Code;

                SaveLobby(lobby);
                return LobbyResult.Ok(lobby);
            }
        }

        public LobbyResult JoinByCode(string? code, string? nickname, string? password, string connectionId)
        {
            string normalizedCode = (code ?? "").Trim().ToUpperInvariant();

            lock (_sync)
            {
                PurgeExpired();

                if (!_byCode.TryGetValue(normalizedCode, out Lobby? lobby))
                    return LobbyResult.Fail(LobbyErrors.LobbyNotFound);

                return JoinLocked(lobby, nickname, password, connectionId);
            }
        }

        public LobbyResult JoinByName(string? name, string? nickname, string? password, string connectionId)
        {
            string nameKey = NormalizeName((name ?? "").Trim());

            lock (_sync)
            {
                PurgeExpired();

                if (nameKey.Length == 0 || !_codeByName.TryGetValue(nameKey, out string? code))
                    return LobbyResult.Fail(LobbyErrors.LobbyNotFound);

                return JoinLocked(_byCode[code], nickname, password, connectionId);
            }
        }

        public LobbyResult JoinById(string? lobbyId, string? nickname, string? password, string connectionId) =>
            JoinByCode(lobbyId, nickname, password, connectionId);

        private LobbyResult JoinLocked(Lobby lobby, string? nickname, string? password, string connectionId)
        {
            string player = (nickname ?? "").Trim();

            if (!IsNicknameValid(player))
                return LobbyResult.Fail(LobbyErrors.InvalidNickname);

            if (lobby.HasPassword && !LobbyPasswordHasher.Verify(password ?? "", lobby.PasswordHash, lobby.PasswordSalt))
                return LobbyResult.Fail(LobbyErrors.WrongPassword);

            // Возврат на зарезервированное место не занимает новый слот.
            LobbyPlayer? existing = lobby.FindPlayer(player);
            if (existing is { IsConnected: false })
            {
                existing.ConnectionId = connectionId;
                existing.ReservedUntil = null;
                _lobbyByConnection[connectionId] = lobby.Code;
                lobby.UpdatedAt = DateTimeOffset.UtcNow;
                SaveLobby(lobby);
                return LobbyResult.Ok(lobby);
            }

            if (existing is not null)
                return LobbyResult.Fail(LobbyErrors.NicknameTaken);

            if (lobby.IsFull)
                return LobbyResult.Fail(LobbyErrors.LobbyFull);

            lobby.Players.Add(new LobbyPlayer
            {
                LobbyCode = lobby.Code,
                Nickname = player,
                ConnectionId = connectionId,
                IsAlive = false
            });

            _lobbyByConnection[connectionId] = lobby.Code;
            lobby.UpdatedAt = DateTimeOffset.UtcNow;

            SaveLobby(lobby);
            return LobbyResult.Ok(lobby);
        }

        /// <summary>
        /// Освобождает соединение игрока. Место удерживается <see cref="ReservationWindow"/> для переподключения.
        /// </summary>
        public LobbyResult Leave(string connectionId, out string? nickname)
        {
            nickname = null;

            lock (_sync)
            {
                if (!_lobbyByConnection.TryGetValue(connectionId, out string? code))
                    return LobbyResult.Fail(LobbyErrors.NotInLobby);

                _lobbyByConnection.Remove(connectionId);

                if (!_byCode.TryGetValue(code, out Lobby? lobby))
                    return LobbyResult.Fail(LobbyErrors.LobbyNotFound);

                LobbyPlayer? player = lobby.Players.FirstOrDefault(p => p.ConnectionId == connectionId);
                if (player is null)
                    return LobbyResult.Fail(LobbyErrors.PlayerNotFound);

                nickname = player.Nickname;
                player.ConnectionId = null;
                player.IsAlive = false;
                player.ReservedUntil = DateTimeOffset.UtcNow + ReservationWindow;
                lobby.UpdatedAt = DateTimeOffset.UtcNow;

                TransferHostIfNeeded(lobby);
                PurgeExpired();

                SaveLobby(lobby);
                return LobbyResult.Ok(lobby);
            }
        }

        public LobbyResult StartGame(string connectionId, out string? nickname)
        {
            nickname = null;

            lock (_sync)
            {
                PurgeExpired();

                Lobby? lobby = FindByConnection(connectionId);
                if (lobby is null) return LobbyResult.Fail(LobbyErrors.NotInLobby);

                LobbyPlayer? player = lobby.FindPlayerByConnection(connectionId);
                if (player is null) return LobbyResult.Fail(LobbyErrors.PlayerNotFound);

                nickname = player.Nickname;

                if (!string.Equals(player.Nickname, lobby.HostNickname, StringComparison.OrdinalIgnoreCase))
                    return LobbyResult.Fail(LobbyErrors.NotHost);

                if (lobby.Phase == LobbyPhase.Playing)
                    return LobbyResult.Fail(LobbyErrors.AlreadyPlaying);

                lobby.StartRound(RandomNumberGenerator.GetInt32(int.MaxValue));
                lobby.UpdatedAt = DateTimeOffset.UtcNow;
                SaveLobby(lobby);
                return LobbyResult.Ok(lobby);
            }
        }

        public LobbyResult SubmitDeath(string connectionId, int score, out string? nickname)
        {
            nickname = null;

            lock (_sync)
            {
                PurgeExpired();

                Lobby? lobby = FindByConnection(connectionId);
                if (lobby is null) return LobbyResult.Fail(LobbyErrors.NotInLobby);
                if (lobby.Phase != LobbyPhase.Playing) return LobbyResult.Fail(LobbyErrors.NotPlaying);

                LobbyPlayer? player = lobby.FindPlayerByConnection(connectionId);
                if (player is null) return LobbyResult.Fail(LobbyErrors.PlayerNotFound);

                nickname = player.Nickname;
                if (!player.IsAlive) return LobbyResult.Ok(lobby);

                lobby.RegisterDeath(player, score);
                SaveLobby(lobby);
                return LobbyResult.Ok(lobby);
            }
        }

        public LobbyResult EndRound(string connectionId)
        {
            lock (_sync)
            {
                Lobby? lobby = FindByConnection(connectionId);
                if (lobby is null) return LobbyResult.Fail(LobbyErrors.NotInLobby);

                if (lobby.Phase == LobbyPhase.Playing)
                {
                    lobby.Phase = LobbyPhase.Waiting;
                    foreach (LobbyPlayer p in lobby.Players)
                    {
                        p.IsAlive = false;
                    }

                    lobby.UpdatedAt = DateTimeOffset.UtcNow;
                    SaveLobby(lobby);
                }

                return LobbyResult.Ok(lobby);
            }
        }

        public LobbyResult TransferHost(string connectionId, string newHostNickname)
        {
            lock (_sync)
            {
                Lobby? lobby = FindByConnection(connectionId);
                if (lobby is null) return LobbyResult.Fail(LobbyErrors.NotInLobby);

                LobbyPlayer? player = lobby.FindPlayerByConnection(connectionId);
                if (player is null) return LobbyResult.Fail(LobbyErrors.PlayerNotFound);

                if (!string.Equals(player.Nickname, lobby.HostNickname, StringComparison.OrdinalIgnoreCase))
                    return LobbyResult.Fail(LobbyErrors.NotHost);

                LobbyPlayer? target = lobby.FindPlayer(newHostNickname.Trim());
                if (target is null) return LobbyResult.Fail(LobbyErrors.PlayerNotFound);

                lobby.HostNickname = target.Nickname;
                lobby.UpdatedAt = DateTimeOffset.UtcNow;
                SaveLobby(lobby);
                return LobbyResult.Ok(lobby);
            }
        }

        public LobbyResult UpdateSettings(string connectionId, string? difficulty, string? biomeMode, int? biomeIndex)
        {
            lock (_sync)
            {
                Lobby? lobby = FindByConnection(connectionId);
                if (lobby is null) return LobbyResult.Fail(LobbyErrors.NotInLobby);

                LobbyPlayer? player = lobby.FindPlayerByConnection(connectionId);
                if (player is null) return LobbyResult.Fail(LobbyErrors.PlayerNotFound);

                if (!string.Equals(player.Nickname, lobby.HostNickname, StringComparison.OrdinalIgnoreCase))
                    return LobbyResult.Fail(LobbyErrors.NotHost);

                if (lobby.Phase == LobbyPhase.Playing)
                    return LobbyResult.Fail(LobbyErrors.AlreadyPlaying);

                lobby.Settings.Apply(difficulty, biomeMode, biomeIndex);
                lobby.UpdatedAt = DateTimeOffset.UtcNow;
                SaveLobby(lobby);
                return LobbyResult.Ok(lobby);
            }
        }

        /// <summary>
        /// Обновление позиции игрока (20 Гц). Специально НЕ пишет в БД:
        /// иначе SQLite захлебнётся. Значения уедут в базу при смерти или старте раунда.
        /// </summary>
        public LobbyResult UpdatePlayerState(string connectionId, float x, float y, int score)
        {
            lock (_sync)
            {
                Lobby? lobby = FindByConnection(connectionId);
                if (lobby is null) return LobbyResult.Fail(LobbyErrors.NotInLobby);

                LobbyPlayer? player = lobby.FindPlayerByConnection(connectionId);
                if (player is null) return LobbyResult.Fail(LobbyErrors.PlayerNotFound);

                if (lobby.Phase != LobbyPhase.Playing || !player.IsAlive)
                    return LobbyResult.Ok(lobby);

                player.X = Math.Clamp(x, 0f, 1f);
                player.Y = Math.Clamp(y, 0f, 1f);
                player.Score = Math.Max(0, score);

                return LobbyResult.Ok(lobby);
            }
        }

        public LobbyResult Sync(string connectionId)
        {
            lock (_sync)
            {
                PurgeExpired();

                Lobby? lobby = FindByConnection(connectionId);
                return lobby is null ? LobbyResult.Fail(LobbyErrors.NotInLobby) : LobbyResult.Ok(lobby);
            }
        }

        public Lobby? FindByConnection(string connectionId)
        {
            lock (_sync)
            {
                return _lobbyByConnection.TryGetValue(connectionId, out string? code)
                    && _byCode.TryGetValue(code, out Lobby? lobby)
                        ? lobby
                        : null;
            }
        }

        public Lobby? FindByCode(string? code)
        {
            if (string.IsNullOrWhiteSpace(code)) return null;

            lock (_sync)
            {
                PurgeExpired();
                return _byCode.TryGetValue(code.Trim(), out Lobby? lobby) ? lobby : null;
            }
        }

        public Lobby? FindByName(string? name)
        {
            string nameKey = NormalizeName((name ?? "").Trim());
            if (nameKey.Length == 0) return null;

            lock (_sync)
            {
                PurgeExpired();
                return _codeByName.TryGetValue(nameKey, out string? code) && _byCode.TryGetValue(code, out Lobby? lobby)
                    ? lobby
                    : null;
            }
        }

        public LobbySnapshot TakeSnapshot(Lobby lobby)
        {
            lock (_sync)
            {
                List<LobbyPlayerView> players = lobby.Players
                    .Select(p => new LobbyPlayerView(
                        p.Nickname,
                        string.Equals(p.Nickname, lobby.HostNickname, StringComparison.OrdinalIgnoreCase),
                        p.IsConnected,
                        p.IsAlive,
                        p.Score,
                        p.TotalScore,
                        p.X,
                        p.Y))
                    .ToList();

                return new LobbySnapshot(
                    lobby.Code,
                    lobby.Name,
                    lobby.HasPassword,
                    lobby.HostNickname,
                    lobby.Phase.ToString(),
                    lobby.RoundNumber,
                    lobby.Seed,
                    lobby.Settings.Clone(),
                    players,
                    LobbyLimits.MaxPlayers);
            }
        }

        public IReadOnlyList<RoundResultView> BuildResults(Lobby lobby) =>
            lobby.Players
                .OrderByDescending(p => p.IsAlive)
                .ThenByDescending(p => p.Score)
                .Select(p => new RoundResultView(
                    p.Nickname,
                    p.Score,
                    p.TotalScore,
                    string.Equals(p.Nickname, lobby.HostNickname, StringComparison.OrdinalIgnoreCase)))
                .ToList();

        /// <summary>
        /// Подтянуть лобби из БД в кэш. Нужен CRUD-контроллеру: он пишет напрямую через
        /// репозиторий, и без этого кэш реестра остался бы со старыми данными.
        /// Живые игроки не перетираются — только добавляются недостающие.
        /// </summary>
        public void Refresh(string? code)
        {
            if (string.IsNullOrWhiteSpace(code)) return;

            string normalizedCode = code.Trim().ToUpperInvariant();
            Lobby? stored;

            try
            {
                using IServiceScope scope = _scopes.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

                stored = db.Lobbies
                    .Include(l => l.Players)
                    .Include(l => l.Settings)
                    .AsNoTracking()
                    .FirstOrDefault(l => l.Code == normalizedCode);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Не удалось перечитать лобби {Code} из базы данных", normalizedCode);
                return;
            }

            lock (_sync)
            {
                if (stored is null)
                {
                    RemoveLocked(normalizedCode);
                    return;
                }

                if (_byCode.TryGetValue(normalizedCode, out Lobby? cached))
                {
                    SyncFrom(cached, stored);
                    IndexByName(cached);
                }
                else
                {
                    _byCode[normalizedCode] = stored;
                    IndexByName(stored);
                }
            }
        }

        /// <summary>
        /// Убрать лобби из кэша (после удаления через CRUD-контроллер).
        /// </summary>
        public void Remove(string? code)
        {
            if (string.IsNullOrWhiteSpace(code)) return;

            lock (_sync)
            {
                RemoveLocked(code.Trim().ToUpperInvariant());
            }
        }

        private void RemoveLocked(string code)
        {
            if (!_byCode.Remove(code, out Lobby? removed))
                return;

            foreach (string key in _codeByName
                         .Where(kv => string.Equals(kv.Value, code, StringComparison.OrdinalIgnoreCase))
                         .Select(kv => kv.Key)
                         .ToList())
            {
                _codeByName.Remove(key);
            }

            foreach (string connectionId in _lobbyByConnection
                         .Where(kv => string.Equals(kv.Value, code, StringComparison.OrdinalIgnoreCase))
                         .Select(kv => kv.Key)
                         .ToList())
            {
                _lobbyByConnection.Remove(connectionId);
            }

            _ = removed;
        }

        private void IndexByName(Lobby lobby)
        {
            foreach (string key in _codeByName
                         .Where(kv => string.Equals(kv.Value, lobby.Code, StringComparison.OrdinalIgnoreCase))
                         .Select(kv => kv.Key)
                         .ToList())
            {
                _codeByName.Remove(key);
            }

            _codeByName[lobby.NameKey] = lobby.Code;
        }

        /// <summary>
        /// Переносит данные из БД в уже закэшированный объект, сохраняя ссылку на него
        /// (её держат тесты и хаб).
        /// </summary>
        private static void SyncFrom(Lobby target, Lobby source)
        {
            target.Name = source.Name;
            target.NameKey = source.NameKey;
            target.PasswordHash = source.PasswordHash;
            target.PasswordSalt = source.PasswordSalt;
            target.HostNickname = source.HostNickname;
            target.Seed = source.Seed;
            target.RoundNumber = source.RoundNumber;
            target.Phase = source.Phase;
            target.CreatedAt = source.CreatedAt;
            target.UpdatedAt = source.UpdatedAt;

            target.Settings.Difficulty = source.Settings.Difficulty;
            target.Settings.BiomeMode = source.Settings.BiomeMode;
            target.Settings.BiomeIndex = source.Settings.BiomeIndex;

            foreach (LobbyPlayer storedPlayer in source.Players)
            {
                LobbyPlayer? existing =
                    (storedPlayer.Id != 0 ? target.Players.FirstOrDefault(p => p.Id == storedPlayer.Id) : null)
                    ?? target.Players.FirstOrDefault(p =>
                        string.Equals(p.Nickname, storedPlayer.Nickname, StringComparison.OrdinalIgnoreCase));

                if (existing is null)
                {
                    target.Players.Add(new LobbyPlayer
                    {
                        Id = storedPlayer.Id,
                        LobbyCode = storedPlayer.LobbyCode,
                        Nickname = storedPlayer.Nickname
                    });
                    continue;
                }

                existing.Id = storedPlayer.Id;
                existing.LobbyCode = storedPlayer.LobbyCode;
            }
        }

        private void TransferHostIfNeeded(Lobby lobby)
        {
            LobbyPlayer? host = lobby.FindPlayer(lobby.HostNickname);
            if (host is { IsConnected: true }) return;

            LobbyPlayer? next = lobby.Players.FirstOrDefault(p => p.IsConnected);
            if (next is not null)
            {
                lobby.HostNickname = next.Nickname;
            }
        }

        /// <summary>
        /// Чистка кэша и БД.
        ///
        /// Удаляем только тех игроков, кто был подключён и покинул игру (у них стоит
        /// ReservationWindow). Игроки, которые никогда не подключались (место, созданное
        /// через CRUD-панель), остаются — иначе лобби из Blazor исчезнет после рестарта.
        /// </summary>
        private void PurgeExpired()
        {
            DateTimeOffset now = DateTimeOffset.UtcNow;
            List<Lobby> toSave = [];
            List<string> emptyCodes = [];

            foreach (Lobby lobby in _byCode.Values)
            {
                string hostBefore = lobby.HostNickname;

                int removed = lobby.Players.RemoveAll(p =>
                    !p.IsConnected
                    && p.ReservedUntil is not null
                    && p.ReservedUntil <= now);

                if (lobby.ConnectedCount == 0 && lobby.Players.Count == 0)
                {
                    emptyCodes.Add(lobby.Code);
                    continue;
                }

                TransferHostIfNeeded(lobby);

                if (removed > 0 || !string.Equals(hostBefore, lobby.HostNickname, StringComparison.Ordinal))
                {
                    toSave.Add(lobby);
                }
            }

            foreach (Lobby lobby in toSave)
            {
                SaveLobby(lobby);
            }

            foreach (string code in emptyCodes)
            {
                if (_byCode.Remove(code, out Lobby? removedLobby))
                {
                    _codeByName.Remove(removedLobby.NameKey);
                }

                DeleteLobby(code);
            }
        }

        private static bool IsNicknameValid(string nickname) =>
            nickname.Length is > 0 and <= LobbyLimits.MaxNicknameLength;

        private static string? ValidatePassword(string? password, bool optional)
        {
            if (string.IsNullOrEmpty(password))
                return optional ? null : LobbyErrors.PasswordTooShort;

            if (password.Length < LobbyLimits.MinPasswordLength)
                return LobbyErrors.PasswordTooShort;

            if (password.Length > LobbyLimits.MaxPasswordLength)
                return LobbyErrors.PasswordTooShort;

            return null;
        }

        private static string NormalizeName(string name) => name.ToLowerInvariant();

        private string GenerateCode()
        {
            const string alphabet = LobbyLimits.RoomCodeAlphabet;
            Span<char> code = stackalloc char[LobbyLimits.RoomCodeLength];

            for (int attempt = 0; attempt < 1000; attempt++)
            {
                for (int i = 0; i < code.Length; i++)
                {
                    code[i] = alphabet[RandomNumberGenerator.GetInt32(alphabet.Length)];
                }

                string candidate = new(code);
                if (!_byCode.ContainsKey(candidate)) return candidate;
            }

            throw new InvalidOperationException("Не удалось сгенерировать уникальный код лобби.");
        }

        /// <summary>
        /// Читает все лобби из SQLite в память при старте приложения.
        /// </summary>
        private void LoadCache()
        {
            try
            {
                using IServiceScope scope = _scopes.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

                List<Lobby> stored = db.Lobbies
                    .Include(l => l.Players)
                    .Include(l => l.Settings)
                    .ToList();

                DateTimeOffset now = DateTimeOffset.UtcNow;

                foreach (Lobby lobby in stored)
                {
                    foreach (LobbyPlayer player in lobby.Players)
                    {
                        if (player.ConnectionId is not null)
                        {
                            // Соединения после рестарта нет: освобождаем,
                            // но держим место окном на переподключение.
                            player.ConnectionId = null;
                            player.ReservedUntil = now + ReservationWindow;
                        }

                        player.IsAlive = false;
                    }

                    if (lobby.Phase == LobbyPhase.Playing)
                    {
                        lobby.Phase = LobbyPhase.Waiting;
                    }

                    _byCode[lobby.Code] = lobby;
                    _codeByName[lobby.NameKey] = lobby.Code;
                }

                if (stored.Count > 0)
                {
                    db.SaveChanges();
                }

                PurgeExpired();
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Не удалось загрузить лобби из базы данных");
            }
        }

        /// <summary>
        /// Запись "насквозь": кэш уже изменён, здесь фиксируем то же самое в SQLite.
        /// </summary>
        private void SaveLobby(Lobby lobby)
        {
            try
            {
                using IServiceScope scope = _scopes.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

                Lobby? stored = db.Lobbies
                    .Include(l => l.Players)
                    .Include(l => l.Settings)
                    .FirstOrDefault(l => l.Code == lobby.Code);

                if (stored is null)
                {
                    // Новая запись: EF сохранит весь граф и проставит Id игрокам.
                    // Это те же объекты, что лежат в кэше, поэтому Id сразу окажутся в памяти.
                    db.Lobbies.Add(lobby);
                    db.SaveChanges();
                    return;
                }

                // 1) Поля самого лобби.
                stored.Name = lobby.Name;
                stored.NameKey = lobby.NameKey;
                stored.PasswordHash = lobby.PasswordHash;
                stored.PasswordSalt = lobby.PasswordSalt;
                stored.HostNickname = lobby.HostNickname;
                stored.Phase = lobby.Phase;
                stored.RoundNumber = lobby.RoundNumber;
                stored.Seed = lobby.Seed;
                stored.CreatedAt = lobby.CreatedAt;
                stored.UpdatedAt = lobby.UpdatedAt;

                // 2) Настройки (связь один-к-одному).
                if (stored.Settings is null)
                {
                    stored.Settings = lobby.Settings.Clone();
                }
                else
                {
                    stored.Settings.Difficulty = lobby.Settings.Difficulty;
                    stored.Settings.BiomeMode = lobby.Settings.BiomeMode;
                    stored.Settings.BiomeIndex = lobby.Settings.BiomeIndex;
                }

                // 3) Игроки, которых в кэше уже нет, удаляем из БД.
                HashSet<int> cachedIds = lobby.Players
                    .Where(p => p.Id != 0)
                    .Select(p => p.Id)
                    .ToHashSet();

                foreach (LobbyPlayer stale in stored.Players
                             .Where(p => p.Id != 0 && !cachedIds.Contains(p.Id))
                             .ToList())
                {
                    db.LobbyPlayers.Remove(stale);
                }

                // 4) Обновляем существующих игроков и добавляем новых.
                foreach (LobbyPlayer player in lobby.Players)
                {
                    LobbyPlayer? row =
                        (player.Id != 0 ? stored.Players.FirstOrDefault(p => p.Id == player.Id) : null)
                        ?? stored.Players.FirstOrDefault(p =>
                            string.Equals(p.Nickname, player.Nickname, StringComparison.OrdinalIgnoreCase));

                    if (row is null)
                    {
                        player.LobbyCode = lobby.Code;
                        stored.Players.Add(player);   // Id проставит EF после SaveChanges
                        continue;
                    }

                    player.Id = row.Id;
                    row.Nickname = player.Nickname;
                    row.ConnectionId = player.ConnectionId;
                    row.IsAlive = player.IsAlive;
                    row.Score = player.Score;
                    row.TotalScore = player.TotalScore;
                    row.X = player.X;
                    row.Y = player.Y;
                    row.ReservedUntil = player.ReservedUntil;
                }

                db.SaveChanges();
            }
            catch (Exception ex)
            {
                // Игровой раунд важнее записи в базу: не роняем его из-за ошибки хранения.
                _logger.LogWarning(ex, "Не удалось сохранить лобби {Code} в базу данных", lobby.Code);
            }
        }

        private void DeleteLobby(string code)
        {
            try
            {
                using IServiceScope scope = _scopes.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

                Lobby? stored = db.Lobbies.FirstOrDefault(l => l.Code == code);
                if (stored is null) return;

                db.Lobbies.Remove(stored);
                db.SaveChanges();
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Не удалось удалить лобби {Code} из базы данных", code);
            }
        }
    }
}
