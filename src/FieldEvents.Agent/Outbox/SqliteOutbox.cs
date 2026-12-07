using Microsoft.Data.Sqlite;

namespace FieldEvents.Agent.Outbox;

/// <summary>
/// The outbox as a local SQLite file, so events survive a restart of the Agent.
/// Times are stored as UTC ticks. See docs/architecture.md, section 4.
/// </summary>
public sealed class SqliteOutbox(string connectionString) : IOutbox
{
    private enum Status { Pending = 0, Sent = 1, DeadLetter = 2 }

    public async Task InitializeAsync()
    {
        await ExecuteAsync("""
            PRAGMA journal_mode = WAL;
            CREATE TABLE IF NOT EXISTS OutboxMessages (
                Id            TEXT    PRIMARY KEY,
                SourceId      TEXT    NOT NULL,
                SourceEventId TEXT    NOT NULL,
                Payload       TEXT    NOT NULL,
                ReceivedAt    INTEGER NOT NULL,
                Status        INTEGER NOT NULL,
                Attempts      INTEGER NOT NULL,
                NextAttemptAt INTEGER NOT NULL,
                LastError     TEXT    NULL,
                UNIQUE (SourceId, SourceEventId)
            );
            """);
    }

    public async Task<bool> TryAddAsync(OutboxMessage m)
    {
        var rows = await ExecuteAsync("""
            INSERT INTO OutboxMessages (Id, SourceId, SourceEventId, Payload, ReceivedAt, Status, Attempts, NextAttemptAt)
            VALUES ($id, $source, $sourceEvent, $payload, $received, 0, 0, $received)
            ON CONFLICT (SourceId, SourceEventId) DO NOTHING;
            """,
            ("$id", m.Id.ToString()), ("$source", m.SourceId), ("$sourceEvent", m.SourceEventId),
            ("$payload", m.Payload), ("$received", m.ReceivedAt.UtcTicks));
        return rows == 1;
    }

    public async Task<IReadOnlyList<OutboxMessage>> GetDueAsync(DateTimeOffset now, int max)
    {
        await using var connection = await OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT Id, SourceId, SourceEventId, Payload, ReceivedAt, Attempts, NextAttemptAt
            FROM OutboxMessages WHERE Status = 0 ORDER BY ReceivedAt LIMIT $max;
            """;
        command.Parameters.AddWithValue("$max", max);

        var due = new List<OutboxMessage>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            // Keep the order of arrival: stop at the first message that must still wait.
            if (reader.GetInt64(6) > now.UtcTicks) break;
            due.Add(new OutboxMessage(
                Guid.Parse(reader.GetString(0)), reader.GetString(1), reader.GetString(2), reader.GetString(3),
                new DateTimeOffset(reader.GetInt64(4), TimeSpan.Zero), reader.GetInt32(5)));
        }
        return due;
    }

    public Task MarkSentAsync(Guid id) =>
        ExecuteAsync("UPDATE OutboxMessages SET Status = 1 WHERE Id = $id;", ("$id", id.ToString()));

    public Task ScheduleRetryAsync(Guid id, int attempts, DateTimeOffset nextAttemptAt, string error) =>
        ExecuteAsync("UPDATE OutboxMessages SET Attempts = $attempts, NextAttemptAt = $next, LastError = $error WHERE Id = $id;",
            ("$id", id.ToString()), ("$attempts", attempts), ("$next", nextAttemptAt.UtcTicks), ("$error", error));

    public Task MarkDeadLetterAsync(Guid id, string error) =>
        ExecuteAsync("UPDATE OutboxMessages SET Status = 2, LastError = $error WHERE Id = $id;",
            ("$id", id.ToString()), ("$error", error));

    private async Task<SqliteConnection> OpenAsync()
    {
        var connection = new SqliteConnection(connectionString);
        await connection.OpenAsync();
        return connection;
    }

    private async Task<int> ExecuteAsync(string sql, params (string Name, object Value)[] parameters)
    {
        await using var connection = await OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        foreach (var (name, value) in parameters) command.Parameters.AddWithValue(name, value);
        return await command.ExecuteNonQueryAsync();
    }
}
