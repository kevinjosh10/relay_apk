using Microsoft.Data.Sqlite;

namespace Relay.Engine.Data;

/// <summary>What happened, as observed — never assumed from "the command was sent".</summary>
public enum Outcome
{
    /// Done and confirmed by observation (window appeared, volume read back...).
    Completed,
    /// Sent to the system, but there is no reliable way to observe the result.
    Unverified,
    /// Waiting on the user or the app (e.g. "save changes?" dialog).
    Pending,
    Failed,
    /// Not run: declined by the user, denied by policy, or interrupted.
    Cancelled,
}

public sealed record HistoryEntry(
    long Id,
    DateTimeOffset At,
    string Utterance,
    string Description,
    Outcome Outcome,
    string Detail,
    int DurationMs);

/// <summary>Local, append-only history of what Relay did (the app's home screen). SQLite, per user.</summary>
public sealed class HistoryStore
{
    private const int SchemaVersion = 1;
    private readonly string _connectionString;

    public HistoryStore(string databasePath)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(databasePath))!);
        _connectionString = new SqliteConnectionStringBuilder { DataSource = databasePath, Pooling = false }.ToString();
        Migrate();
    }

    public static string DefaultPath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Relay", "relay.db");

    public long Add(string utterance, string description, Outcome outcome, string detail, int durationMs)
    {
        using SqliteConnection c = Open();
        using SqliteCommand cmd = c.CreateCommand();
        cmd.CommandText = """
            INSERT INTO history (at_utc, utterance, description, outcome, detail, duration_ms)
            VALUES ($at, $utterance, $description, $outcome, $detail, $duration);
            SELECT last_insert_rowid();
            """;
        cmd.Parameters.AddWithValue("$at", DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
        cmd.Parameters.AddWithValue("$utterance", utterance);
        cmd.Parameters.AddWithValue("$description", description);
        cmd.Parameters.AddWithValue("$outcome", outcome.ToString().ToLowerInvariant());
        cmd.Parameters.AddWithValue("$detail", detail);
        cmd.Parameters.AddWithValue("$duration", durationMs);
        return (long)cmd.ExecuteScalar()!;
    }

    /// <summary>Newest first.</summary>
    public IReadOnlyList<HistoryEntry> Recent(int limit = 50)
    {
        using SqliteConnection c = Open();
        using SqliteCommand cmd = c.CreateCommand();
        cmd.CommandText = "SELECT id, at_utc, utterance, description, outcome, detail, duration_ms FROM history ORDER BY id DESC LIMIT $limit";
        cmd.Parameters.AddWithValue("$limit", limit);
        using SqliteDataReader r = cmd.ExecuteReader();
        var list = new List<HistoryEntry>();
        while (r.Read())
        {
            list.Add(new HistoryEntry(
                r.GetInt64(0),
                DateTimeOffset.FromUnixTimeMilliseconds(r.GetInt64(1)).ToLocalTime(),
                r.GetString(2),
                r.GetString(3),
                Enum.Parse<Outcome>(r.GetString(4), ignoreCase: true),
                r.GetString(5),
                r.GetInt32(6)));
        }
        return list;
    }

    /// <summary>Count of verified completions — the big number on the home screen.</summary>
    public long CompletedCount()
    {
        using SqliteConnection c = Open();
        using SqliteCommand cmd = c.CreateCommand();
        cmd.CommandText = "SELECT COUNT(*) FROM history WHERE outcome = 'completed'";
        return (long)cmd.ExecuteScalar()!;
    }

    private SqliteConnection Open()
    {
        var c = new SqliteConnection(_connectionString);
        c.Open();
        return c;
    }

    private void Migrate()
    {
        using SqliteConnection c = Open();
        using SqliteCommand get = c.CreateCommand();
        get.CommandText = "PRAGMA user_version";
        long version = (long)get.ExecuteScalar()!;
        if (version >= SchemaVersion)
        {
            return;
        }
        using SqliteTransaction tx = c.BeginTransaction();
        using SqliteCommand cmd = c.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = $"""
            CREATE TABLE IF NOT EXISTS history (
                id          INTEGER PRIMARY KEY AUTOINCREMENT,
                at_utc      INTEGER NOT NULL,
                utterance   TEXT    NOT NULL,
                description TEXT    NOT NULL,
                outcome     TEXT    NOT NULL CHECK (outcome IN ('completed','unverified','pending','failed','cancelled')),
                detail      TEXT    NOT NULL,
                duration_ms INTEGER NOT NULL
            );
            PRAGMA user_version = {SchemaVersion};
            """;
        cmd.ExecuteNonQuery();
        tx.Commit();
    }
}
