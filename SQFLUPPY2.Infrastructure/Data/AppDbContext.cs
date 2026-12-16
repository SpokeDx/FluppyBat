using Microsoft.EntityFrameworkCore;
using SQFLUPPY2.Domain.Entities;

namespace SQFLUPPY2.Infrastructure.Data;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Lobby> Lobbies => Set<Lobby>();
    public DbSet<LobbyPlayer> LobbyPlayers => Set<LobbyPlayer>();
    public DbSet<LobbySettings> LobbySettings => Set<LobbySettings>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Lobby>(entity =>
        {
            entity.ToTable("Lobbies");
            entity.HasKey(l => l.Code);
            entity.Property(l => l.Code).HasMaxLength(6);
            entity.Property(l => l.Name).IsRequired().HasMaxLength(32);
            entity.Property(l => l.NameKey).IsRequired().HasMaxLength(32);
            entity.HasIndex(l => l.NameKey).IsUnique();
            entity.Property(l => l.HostNickname).IsRequired().HasMaxLength(16);

            entity.HasMany(l => l.Players)
                  .WithOne()
                  .HasForeignKey(p => p.LobbyCode)
                  .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(l => l.Settings)
                  .WithOne()
                  .HasForeignKey<LobbySettings>("LobbyCode")
                  .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<LobbyPlayer>(entity =>
        {
            entity.ToTable("LobbyPlayers");
            entity.HasKey(p => p.Id);
            entity.Property(p => p.LobbyCode).IsRequired().HasMaxLength(6);
            entity.Property(p => p.Nickname).IsRequired().HasMaxLength(16);
        });

        modelBuilder.Entity<LobbySettings>(entity =>
        {
            entity.ToTable("LobbySettings");
            entity.HasKey(s => s.Id);
            entity.Property(s => s.Difficulty).IsRequired().HasMaxLength(16);
            entity.Property(s => s.BiomeMode).IsRequired().HasMaxLength(16);
        });
    }
}
