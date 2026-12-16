using Microsoft.EntityFrameworkCore;
using SQFLUPPY2.Domain.Entities;
using SQFLUPPY2.Domain.Interfaces;
using SQFLUPPY2.Infrastructure.Data;

namespace SQFLUPPY2.Infrastructure.Repositories;

public sealed class LobbyRepository(AppDbContext db) : ILobbyRepository
{
    public async Task<IReadOnlyList<Lobby>> GetAllAsync(CancellationToken ct = default) =>
        await db.Lobbies
            .Include(l => l.Players)
            .Include(l => l.Settings)
            .AsNoTracking()
            .ToListAsync(ct);

    public async Task<Lobby?> GetByCodeAsync(string code, CancellationToken ct = default) =>
        await db.Lobbies
            .Include(l => l.Players)
            .Include(l => l.Settings)
            .FirstOrDefaultAsync(l => l.Code == code, ct);

    public async Task<Lobby?> GetByNameAsync(string nameKey, CancellationToken ct = default) =>
        await db.Lobbies
            .Include(l => l.Players)
            .Include(l => l.Settings)
            .FirstOrDefaultAsync(l => l.NameKey == nameKey, ct);

    public async Task AddAsync(Lobby lobby, CancellationToken ct = default)
    {
        await db.Lobbies.AddAsync(lobby, ct);
        await db.SaveChangesAsync(ct);
    }

    public async Task UpdateAsync(Lobby lobby, CancellationToken ct = default)
    {
        db.Lobbies.Update(lobby);
        await db.SaveChangesAsync(ct);
    }

    public async Task DeleteAsync(string code, CancellationToken ct = default)
    {
        Lobby? existing = await db.Lobbies.FirstOrDefaultAsync(l => l.Code == code, ct);
        if (existing is null) return;

        db.Lobbies.Remove(existing);
        await db.SaveChangesAsync(ct);
    }
}
