using CommissionManager.Domain;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace CommissionManager.Infrastructure;

public sealed class DatabaseLocation(string root)
{
    internal SemaphoreSlim Access { get; } = new(1, 1);
    public string Root { get; } = Path.GetFullPath(root);
    public string FilePath => Path.Combine(Root, "Data", "commission.db");
    public string Backups => Path.Combine(Root, "Backups");
    public string Logs => Path.Combine(Root, "Logs");
    public string Settings => Path.Combine(Root, "Settings");

    internal CommissionDb Open() => new(new DbContextOptionsBuilder<CommissionDb>()
        .UseSqlite(Connection(FilePath))
        .Options);

    internal static string Connection(string path, SqliteOpenMode mode = SqliteOpenMode.ReadWriteCreate) =>
        new SqliteConnectionStringBuilder { DataSource = path, Mode = mode, ForeignKeys = true, Pooling = false, DefaultTimeout = 15 }.ToString();

    internal async Task<T> Run<T>(Func<Task<T>> operation)
    {
        await Access.WaitAsync().ConfigureAwait(false);
        try { return await Task.Run(operation).ConfigureAwait(false); }
        finally { Access.Release(); }
    }
}

internal sealed class DesignFactory : IDesignTimeDbContextFactory<CommissionDb>
{
    public CommissionDb CreateDbContext(string[] args) => new DatabaseLocation(
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), EditionProfile.LocalDataDirectory)).Open();
}
