using Microsoft.Data.Sqlite;

namespace LunaTV.AI.Storage.Sqlite;

/// <summary>连接与建表。schema 变更靠 <c>PRAGMA user_version</c> 递进。</summary>
public sealed class HistoryDatabase
{
    private const int SchemaVersion = 1;

    private readonly string _file;

    public HistoryDatabase(string file)
    {
        _file = file;
        StoragePaths.Ensure();
    }

    public string File => _file;

    public SqliteConnection Open()
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = _file,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Cache = SqliteCacheMode.Shared
        }.ToString());

        connection.Open();
        return connection;
    }

    /// <summary>创建表结构；已是最新版本时什么都不做。</summary>
    public void Initialize()
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA user_version;";
        var version = Convert.ToInt32(command.ExecuteScalar());

        if (version >= SchemaVersion) return;

        command.CommandText = """
            CREATE TABLE IF NOT EXISTS history (
                id               TEXT PRIMARY KEY,
                title            TEXT NOT NULL,
                cover_url        TEXT NOT NULL DEFAULT '',
                play_url         TEXT NOT NULL DEFAULT '',
                year             INTEGER NOT NULL DEFAULT 0,
                genre            TEXT NOT NULL DEFAULT '',
                source           TEXT NOT NULL DEFAULT '',
                watched_at       TEXT NOT NULL,
                position_seconds REAL NOT NULL DEFAULT 0,
                duration_seconds REAL NOT NULL DEFAULT 0,
                volume           REAL NOT NULL DEFAULT 100,
                is_muted         INTEGER NOT NULL DEFAULT 0,
                is_adult         INTEGER NOT NULL DEFAULT 0
            );
            CREATE INDEX IF NOT EXISTS ix_history_watched ON history (watched_at DESC);
            PRAGMA user_version = 1;
            """;
        command.ExecuteNonQuery();
    }
}
