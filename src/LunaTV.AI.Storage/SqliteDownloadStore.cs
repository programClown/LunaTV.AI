using System.Globalization;
using LunaTV.AI.Storage.Models;
using LunaTV.AI.Storage.Sqlite;
using Microsoft.Data.Sqlite;

namespace LunaTV.AI.Storage;

/// <summary>
/// 下载记录的 SQLite 版实现。与播放历史共用 luna.db，但表结构独立：
/// 建表是幂等的 <c>CREATE TABLE IF NOT EXISTS</c>，不动库级的 user_version，
/// 因此不需要和 history 的 schema 版本耦合。
/// </summary>
public sealed class SqliteDownloadStore : IDownloadStore
{
    private readonly HistoryDatabase _database;

    public SqliteDownloadStore(HistoryDatabase database)
    {
        _database = database;
        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            CREATE TABLE IF NOT EXISTS downloads (
                id               TEXT PRIMARY KEY,
                title            TEXT NOT NULL,
                source           TEXT NOT NULL DEFAULT '',
                play_url         TEXT NOT NULL DEFAULT '',
                output_path      TEXT NOT NULL DEFAULT '',
                status           TEXT NOT NULL,
                progress         REAL NOT NULL DEFAULT 0,
                downloaded_bytes INTEGER NOT NULL DEFAULT 0,
                total_bytes      INTEGER NOT NULL DEFAULT 0,
                speed_text       TEXT NOT NULL DEFAULT '',
                detail_text      TEXT NOT NULL DEFAULT '',
                error            TEXT NOT NULL DEFAULT '',
                created_at       TEXT NOT NULL,
                updated_at       TEXT NOT NULL
            );
            CREATE INDEX IF NOT EXISTS ix_downloads_updated ON downloads (updated_at DESC);
            """;
        command.ExecuteNonQuery();
    }

    public Task<IReadOnlyList<DownloadRecord>> LoadAsync(int limit = 200, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        using var connection = _database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, title, source, play_url, output_path, status, progress,
                   downloaded_bytes, total_bytes, speed_text, detail_text, error,
                   created_at, updated_at
            FROM downloads
            ORDER BY updated_at DESC
            LIMIT $limit;
            """;
        command.Parameters.AddWithValue("$limit", Math.Max(limit, 1));

        var items = new List<DownloadRecord>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            items.Add(Read(reader));
        }

        return Task.FromResult<IReadOnlyList<DownloadRecord>>(items);
    }

    public Task SaveAsync(DownloadRecord record, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(record.Id)) return Task.CompletedTask;

        record.UpdatedAt = DateTime.Now;

        using var connection = _database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO downloads
                (id, title, source, play_url, output_path, status, progress,
                 downloaded_bytes, total_bytes, speed_text, detail_text, error,
                 created_at, updated_at)
            VALUES
                ($id, $title, $source, $url, $out, $status, $progress,
                 $down, $total, $speed, $detail, $error,
                 $created, $updated)
            ON CONFLICT(id) DO UPDATE SET
                title = excluded.title,
                source = excluded.source,
                play_url = excluded.play_url,
                output_path = excluded.output_path,
                status = excluded.status,
                progress = excluded.progress,
                downloaded_bytes = excluded.downloaded_bytes,
                total_bytes = excluded.total_bytes,
                speed_text = excluded.speed_text,
                detail_text = excluded.detail_text,
                error = excluded.error,
                updated_at = excluded.updated_at;
            """;

        command.Parameters.AddWithValue("$id", record.Id);
        command.Parameters.AddWithValue("$title", record.Title ?? string.Empty);
        command.Parameters.AddWithValue("$source", record.Source ?? string.Empty);
        command.Parameters.AddWithValue("$url", record.PlayUrl ?? string.Empty);
        command.Parameters.AddWithValue("$out", record.OutputPath ?? string.Empty);
        command.Parameters.AddWithValue("$status", record.Status.ToString());
        command.Parameters.AddWithValue("$progress", record.Progress);
        command.Parameters.AddWithValue("$down", record.DownloadedBytes);
        command.Parameters.AddWithValue("$total", record.TotalBytes);
        command.Parameters.AddWithValue("$speed", record.SpeedText ?? string.Empty);
        command.Parameters.AddWithValue("$detail", record.DetailText ?? string.Empty);
        command.Parameters.AddWithValue("$error", record.Error ?? string.Empty);
        command.Parameters.AddWithValue("$created", Format(record.CreatedAt));
        command.Parameters.AddWithValue("$updated", Format(record.UpdatedAt));

        command.ExecuteNonQuery();
        return Task.CompletedTask;
    }

    public Task RemoveAsync(string id, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(id)) return Task.CompletedTask;

        using var connection = _database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM downloads WHERE id = $id;";
        command.Parameters.AddWithValue("$id", id);
        command.ExecuteNonQuery();
        return Task.CompletedTask;
    }

    public Task ClearFinishedAsync(CancellationToken ct = default)
    {
        using var connection = _database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            DELETE FROM downloads
            WHERE status IN ('Completed', 'Failed', 'Canceled');
            """;
        command.ExecuteNonQuery();
        return Task.CompletedTask;
    }

    private static DownloadRecord Read(SqliteDataReader reader) => new()
    {
        Id = reader.GetString(0),
        Title = reader.GetString(1),
        Source = reader.GetString(2),
        PlayUrl = reader.GetString(3),
        OutputPath = reader.GetString(4),
        Status = ParseStatus(reader.GetString(5)),
        Progress = reader.GetDouble(6),
        DownloadedBytes = reader.GetInt64(7),
        TotalBytes = reader.GetInt64(8),
        SpeedText = reader.GetString(9),
        DetailText = reader.GetString(10),
        Error = reader.GetString(11),
        CreatedAt = ParseDate(reader.GetString(12)),
        UpdatedAt = ParseDate(reader.GetString(13))
    };

    private static DownloadStatus ParseStatus(string text) =>
        Enum.TryParse<DownloadStatus>(text, out var status) ? status : DownloadStatus.Failed;

    private static string Format(DateTime value) => value.ToString("O", CultureInfo.InvariantCulture);

    private static DateTime ParseDate(string text) =>
        DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var value)
            ? value
            : DateTime.Now;
}
