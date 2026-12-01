using System.Globalization;
using LunaTV.AI.Storage.Models;
using LunaTV.AI.Storage.Sqlite;

namespace LunaTV.AI.Storage;

/// <summary>
/// SQLite 版播放记录。写入走 upsert，读取走索引；
/// 数据库是本地同步 IO，这里用返回 Task 的签名保持接口统一。
/// </summary>
public sealed class SqliteHistoryStore : IHistoryStore
{
    private readonly HistoryDatabase _database;

    public SqliteHistoryStore(HistoryDatabase database)
    {
        _database = database;
        _database.Initialize();
    }

    public Task<IReadOnlyList<HistoryItem>> LoadAsync(int limit = 300, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        using var connection = _database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, title, cover_url, play_url, year, genre, source, watched_at,
                   position_seconds, duration_seconds, volume, is_muted, is_adult
            FROM history
            ORDER BY watched_at DESC
            LIMIT $limit;
            """;
        command.Parameters.AddWithValue("$limit", Math.Max(limit, 1));

        var items = new List<HistoryItem>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            items.Add(ReadItem(reader));
        }

        return Task.FromResult<IReadOnlyList<HistoryItem>>(items);
    }

    public Task<HistoryItem?> GetAsync(string id, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(id)) return Task.FromResult<HistoryItem?>(null);

        using var connection = _database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, title, cover_url, play_url, year, genre, source, watched_at,
                   position_seconds, duration_seconds, volume, is_muted, is_adult
            FROM history
            WHERE id = $id
            LIMIT 1;
            """;
        command.Parameters.AddWithValue("$id", id);

        using var reader = command.ExecuteReader();
        if (!reader.Read()) return Task.FromResult<HistoryItem?>(null);
        return Task.FromResult<HistoryItem?>(ReadItem(reader));
    }

    public Task SaveAsync(HistoryItem item, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(item.Id)) return Task.CompletedTask;

        using var connection = _database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO history
                (id, title, cover_url, play_url, year, genre, source, watched_at,
                 position_seconds, duration_seconds, volume, is_muted, is_adult)
            VALUES
                ($id, $title, $cover, $play, $year, $genre, $source, $watched,
                 $pos, $duration, $volume, $muted, $adult)
            ON CONFLICT(id) DO UPDATE SET
                title = excluded.title,
                cover_url = excluded.cover_url,
                play_url = excluded.play_url,
                year = excluded.year,
                genre = excluded.genre,
                source = excluded.source,
                watched_at = excluded.watched_at,
                position_seconds = excluded.position_seconds,
                duration_seconds = excluded.duration_seconds,
                volume = excluded.volume,
                is_muted = excluded.is_muted,
                is_adult = excluded.is_adult;
            """;

        command.Parameters.AddWithValue("$id", item.Id);
        command.Parameters.AddWithValue("$title", item.Title ?? string.Empty);
        command.Parameters.AddWithValue("$cover", item.CoverUrl ?? string.Empty);
        command.Parameters.AddWithValue("$play", item.PlayUrl ?? string.Empty);
        command.Parameters.AddWithValue("$year", item.Year);
        command.Parameters.AddWithValue("$genre", item.Genre ?? string.Empty);
        command.Parameters.AddWithValue("$source", item.Source ?? string.Empty);
        command.Parameters.AddWithValue("$watched", item.WatchedAt.ToString("O", CultureInfo.InvariantCulture));
        command.Parameters.AddWithValue("$pos", item.PositionSeconds);
        command.Parameters.AddWithValue("$duration", item.DurationSeconds);
        command.Parameters.AddWithValue("$volume", item.Volume);
        command.Parameters.AddWithValue("$muted", item.IsMuted ? 1 : 0);
        command.Parameters.AddWithValue("$adult", item.IsAdult ? 1 : 0);

        command.ExecuteNonQuery();
        return Task.CompletedTask;
    }

    public Task RemoveAsync(string id, CancellationToken ct = default)
    {
        using var connection = _database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM history WHERE id = $id;";
        command.Parameters.AddWithValue("$id", id);
        command.ExecuteNonQuery();
        return Task.CompletedTask;
    }

    public Task ClearAsync(CancellationToken ct = default)
    {
        using var connection = _database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM history;";
        command.ExecuteNonQuery();
        return Task.CompletedTask;
    }

    private static HistoryItem ReadItem(Microsoft.Data.Sqlite.SqliteDataReader reader)
    {
        var item = new HistoryItem
        {
            Id = reader.GetString(0),
            Title = reader.GetString(1),
            CoverUrl = reader.GetString(2),
            PlayUrl = reader.GetString(3),
            Year = reader.GetInt32(4),
            Genre = reader.GetString(5),
            Source = reader.GetString(6),
            WatchedAt = ParseDate(reader.GetString(7)),
            PositionSeconds = reader.GetDouble(8),
            DurationSeconds = reader.GetDouble(9),
            Volume = reader.GetDouble(10),
            IsMuted = reader.GetInt64(11) != 0,
            IsAdult = reader.GetInt64(12) != 0
        };

        item.Progress = item.DurationSeconds > 0
            ? Math.Clamp(item.PositionSeconds / item.DurationSeconds, 0, 1)
            : 0;

        return item;
    }

    private static DateTime ParseDate(string text) =>
        DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var value)
            ? value
            : DateTime.Now;
}
