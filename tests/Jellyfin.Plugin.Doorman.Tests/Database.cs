using System;
using Jellyfin.Database.Implementations;
using Jellyfin.Database.Implementations.Locking;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Jellyfin.Plugin.Doorman.Tests;

// The real model, on SQLite.
internal sealed class Database : IDbContextFactory<JellyfinDbContext>, IDisposable
{
    // Rows are inserted without the items they belong to.
    private readonly SqliteConnection _connection = new("Data Source=:memory:;Foreign Keys=False");

    public Database()
    {
        _connection.Open();
        using var context = CreateDbContext();
        context.Database.EnsureCreated();
    }

    public int Contexts { get; private set; }

    public JellyfinDbContext CreateDbContext()
    {
        Contexts++;
        return new(
            new DbContextOptionsBuilder<JellyfinDbContext>().UseSqlite(_connection).Options,
            NullLogger<JellyfinDbContext>.Instance,
            Substitute.For<IJellyfinDatabaseProvider>(),
            new NoLockBehavior(NullLogger<NoLockBehavior>.Instance));
    }

    public void Add(Action<JellyfinDbContext> rows)
    {
        using var context = CreateDbContext();
        rows(context);
        context.SaveChanges();
    }

    public void Dispose() => _connection.Dispose();
}
