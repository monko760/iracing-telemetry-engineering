using System.Security.Cryptography;
using IRacingStudio.Core.Ibt;
using IRacingStudio.Core.Session;
using Microsoft.Data.Sqlite;

namespace IRacingStudio.Core.Storage;

public sealed class StoredSession
{
    public required string Id { get; init; }
    public required string DisplayName { get; init; }
    public required string SourcePath { get; init; }
    public required string StoredPath { get; init; }
    public required string ImportedAtUtc { get; init; }
    public string TrackDisplayName { get; init; } = "";
    public string CarScreenName { get; init; } = "";
    public string DriverName { get; init; } = "";
    public string SetupName { get; init; } = "";
    public int TickRate { get; init; }
    public int RecordCount { get; init; }
    public string FileHash { get; init; } = "";
}

public sealed class SessionStore
{
    private readonly string _root;
    private readonly string _dbPath;

    public SessionStore(string rootDirectory)
    {
        _root = rootDirectory;
        Directory.CreateDirectory(_root);
        Directory.CreateDirectory(SessionsDirectory);
        _dbPath = Path.Combine(_root, "studio.db");
        Initialize();
    }

    public string RootDirectory => _root;
    public string SessionsDirectory => Path.Combine(_root, "sessions");

    public static string DefaultRoot()
    {
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (string.IsNullOrWhiteSpace(local))
        {
            local = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".local", "share");
        }

        return Path.Combine(local, "IRacingStudio");
    }

    public static string DefaultTelemetryFolder()
    {
        var documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        return Path.Combine(documents, "iRacing", "telemetry");
    }

    public StoredSession Import(string sourcePath)
    {
        if (!File.Exists(sourcePath))
        {
            throw new FileNotFoundException("Telemetry file not found.", sourcePath);
        }

        var parsed = IbtParser.Parse(sourcePath);
        var session = SessionInfo.FromFile(parsed);
        var hash = HashFile(sourcePath);
        var existing = FindByHash(hash);
        if (existing != null)
        {
            return existing;
        }

        var id = Guid.NewGuid().ToString("N");
        var storedName = $"{id}.ibt";
        var storedPath = Path.Combine(SessionsDirectory, storedName);
        File.Copy(sourcePath, storedPath, overwrite: false);

        var record = new StoredSession
        {
            Id = id,
            DisplayName = BuildDisplayName(session, sourcePath),
            SourcePath = Path.GetFullPath(sourcePath),
            StoredPath = storedPath,
            ImportedAtUtc = DateTimeOffset.UtcNow.ToString("O"),
            TrackDisplayName = session.TrackDisplayName,
            CarScreenName = session.CarScreenName,
            DriverName = session.DriverName,
            SetupName = session.SetupName,
            TickRate = parsed.Header.TickRate,
            RecordCount = parsed.RecordCount,
            FileHash = hash
        };

        Insert(record);
        return record;
    }

    public StoredSession ImportBytes(byte[] data, string displayFileName)
    {
        var temp = Path.Combine(SessionsDirectory, $"import-{Guid.NewGuid():N}.ibt");
        File.WriteAllBytes(temp, data);
        try
        {
            var imported = Import(temp);
            using var connection = Open();
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "UPDATE sessions SET source_path = $source, display_name = $name WHERE id = $id";
            cmd.Parameters.AddWithValue("$source", displayFileName);
            cmd.Parameters.AddWithValue("$name", imported.DisplayName);
            cmd.Parameters.AddWithValue("$id", imported.Id);
            cmd.ExecuteNonQuery();
            return Get(imported.Id)!;
        }
        finally
        {
            if (File.Exists(temp))
            {
                File.Delete(temp);
            }
        }
    }

    public IReadOnlyList<StoredSession> List()
    {
        using var connection = Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT * FROM sessions ORDER BY imported_at DESC";
        using var reader = cmd.ExecuteReader();
        var list = new List<StoredSession>();
        while (reader.Read())
        {
            list.Add(Read(reader));
        }

        return list;
    }

    public StoredSession? Get(string id)
    {
        using var connection = Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT * FROM sessions WHERE id = $id";
        cmd.Parameters.AddWithValue("$id", id);
        using var reader = cmd.ExecuteReader();
        return reader.Read() ? Read(reader) : null;
    }

    public void Delete(string id)
    {
        var existing = Get(id);
        if (existing == null)
        {
            return;
        }

        using var connection = Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "DELETE FROM sessions WHERE id = $id";
        cmd.Parameters.AddWithValue("$id", id);
        cmd.ExecuteNonQuery();
        if (File.Exists(existing.StoredPath))
        {
            File.Delete(existing.StoredPath);
        }
    }

    public IReadOnlyList<string> ListTelemetryFiles(string? folder = null)
    {
        folder ??= DefaultTelemetryFolder();
        if (!Directory.Exists(folder))
        {
            return [];
        }

        return Directory.GetFiles(folder, "*.ibt")
            .OrderByDescending(File.GetLastWriteTimeUtc)
            .ToList();
    }

    private StoredSession? FindByHash(string hash)
    {
        using var connection = Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT * FROM sessions WHERE file_hash = $hash";
        cmd.Parameters.AddWithValue("$hash", hash);
        using var reader = cmd.ExecuteReader();
        return reader.Read() ? Read(reader) : null;
    }

    private void Insert(StoredSession session)
    {
        using var connection = Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            INSERT INTO sessions (
                id, display_name, source_path, stored_path, imported_at, track, car, driver, setup, tick_rate, record_count, file_hash
            ) VALUES (
                $id, $display, $source, $stored, $imported, $track, $car, $driver, $setup, $tick, $records, $hash
            )
            """;
        cmd.Parameters.AddWithValue("$id", session.Id);
        cmd.Parameters.AddWithValue("$display", session.DisplayName);
        cmd.Parameters.AddWithValue("$source", session.SourcePath);
        cmd.Parameters.AddWithValue("$stored", session.StoredPath);
        cmd.Parameters.AddWithValue("$imported", session.ImportedAtUtc);
        cmd.Parameters.AddWithValue("$track", session.TrackDisplayName);
        cmd.Parameters.AddWithValue("$car", session.CarScreenName);
        cmd.Parameters.AddWithValue("$driver", session.DriverName);
        cmd.Parameters.AddWithValue("$setup", session.SetupName);
        cmd.Parameters.AddWithValue("$tick", session.TickRate);
        cmd.Parameters.AddWithValue("$records", session.RecordCount);
        cmd.Parameters.AddWithValue("$hash", session.FileHash);
        cmd.ExecuteNonQuery();
    }

    private void Initialize()
    {
        using var connection = Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE IF NOT EXISTS sessions (
                id TEXT PRIMARY KEY,
                display_name TEXT NOT NULL,
                source_path TEXT NOT NULL,
                stored_path TEXT NOT NULL,
                imported_at TEXT NOT NULL,
                track TEXT,
                car TEXT,
                driver TEXT,
                setup TEXT,
                tick_rate INTEGER,
                record_count INTEGER,
                file_hash TEXT NOT NULL
            );
            """;
        cmd.ExecuteNonQuery();
    }

    private SqliteConnection Open()
    {
        var connection = new SqliteConnection($"Data Source={_dbPath}");
        connection.Open();
        return connection;
    }

    private static StoredSession Read(SqliteDataReader reader) => new()
    {
        Id = reader.GetString(0),
        DisplayName = reader.GetString(1),
        SourcePath = reader.GetString(2),
        StoredPath = reader.GetString(3),
        ImportedAtUtc = reader.GetString(4),
        TrackDisplayName = reader.IsDBNull(5) ? "" : reader.GetString(5),
        CarScreenName = reader.IsDBNull(6) ? "" : reader.GetString(6),
        DriverName = reader.IsDBNull(7) ? "" : reader.GetString(7),
        SetupName = reader.IsDBNull(8) ? "" : reader.GetString(8),
        TickRate = reader.IsDBNull(9) ? 0 : reader.GetInt32(9),
        RecordCount = reader.IsDBNull(10) ? 0 : reader.GetInt32(10),
        FileHash = reader.GetString(11)
    };

    private static string HashFile(string path)
    {
        using var stream = File.OpenRead(path);
        var hash = SHA256.HashData(stream);
        return Convert.ToHexString(hash);
    }

    private static string BuildDisplayName(SessionInfo session, string path)
    {
        var track = string.IsNullOrWhiteSpace(session.TrackDisplayName) ? "Unknown track" : session.TrackDisplayName;
        var car = string.IsNullOrWhiteSpace(session.CarScreenName) ? "Unknown car" : session.CarScreenName;
        return $"{track} · {car} · {Path.GetFileName(path)}";
    }
}
