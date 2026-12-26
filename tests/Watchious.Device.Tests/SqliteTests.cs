using Microsoft.Data.Sqlite;
using Watchious.Essentials;
using Xunit;

namespace Watchious.DeviceTests;

// Microsoft.Data.Sqlite brings SQLite itself as native code, which the watch app has to carry.
public sealed class SqliteTests(IFileSystem files)
{
    public async Task RowsComeBack()
    {
        // Arrange
        await using var connection = await TestDatabase.CreateAsync(files, "tests.db");
        await using var insert = connection.CreateCommand();
        insert.CommandText = "insert into workouts (name, distance) values ($name, 5.25), ('Run', 10)";
        insert.Parameters.AddWithValue("$name", "Žltý kôň");

        // Act
        var inserted = await insert.ExecuteNonQueryAsync();
        var workouts = await TestDatabase.ReadAsync(connection);

        // Assert
        Assert.Equal(2, inserted);
        Assert.Equal([("Žltý kôň", 5.25), ("Run", 10)], workouts);
    }

    public async Task RowsOfARefusedTransactionAreGone()
    {
        // Arrange
        await using var connection = await TestDatabase.CreateAsync(files, "transaction.db");
        await using (var transaction = await connection.BeginTransactionAsync())
        {
            await using var insert = connection.CreateCommand();
            insert.CommandText = "insert into workouts (name, distance) values ('Run', 10)";
            await insert.ExecuteNonQueryAsync();
            insert.CommandText = "insert into workouts (name) values (null)";

            // Act
            var refused = await Assert.ThrowsAsync<SqliteException>(() => insert.ExecuteNonQueryAsync());

            // Assert
            Assert.Contains("NOT NULL", refused.Message);
        }

        Assert.Empty(await TestDatabase.ReadAsync(connection));
    }
}

internal static class TestDatabase
{
    public static async Task<SqliteConnection> CreateAsync(IFileSystem files, string name)
    {
        var connection = await OpenAsync(files, name);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            drop table if exists workouts;
            create table workouts (id integer primary key, name text not null, distance real not null);
            """;
        await command.ExecuteNonQueryAsync();
        return connection;
    }

    public static async Task<SqliteConnection> OpenAsync(IFileSystem files, string name)
    {
        var connection = new SqliteConnection($"Data Source={Path.Combine(files.AppDataDirectory, name)}");
        await connection.OpenAsync();
        return connection;
    }

    public static async Task<List<(string Name, double Distance)>> ReadAsync(SqliteConnection connection)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = "select name, distance from workouts order by id";
        await using var reader = await command.ExecuteReaderAsync();
        var workouts = new List<(string, double)>();
        while (await reader.ReadAsync())
        {
            workouts.Add((reader.GetString(0), reader.GetDouble(1)));
        }

        return workouts;
    }
}
