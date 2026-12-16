using SQFLUPPY2.Domain.Entities;

namespace SQFLUPPY2.Domain.Interfaces;

public interface ILobbyRepository
{
    Task<IReadOnlyList<Lobby>> GetAllAsync(CancellationToken ct = default);
    Task<Lobby?> GetByCodeAsync(string code, CancellationToken ct = default);
    Task<Lobby?> GetByNameAsync(string nameKey, CancellationToken ct = default);
    Task AddAsync(Lobby lobby, CancellationToken ct = default);
    Task UpdateAsync(Lobby lobby, CancellationToken ct = default);
    Task DeleteAsync(string code, CancellationToken ct = default);
}
