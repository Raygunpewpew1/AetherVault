using Dapper;
using Microsoft.Data.Sqlite;
using System.Data;

namespace AetherVault.Data;

/// <summary>
/// Thread-safe manager for the two SQLite databases: MTG (read-only card data) and Collection (read-write for user data).
/// <see cref="ConnectMtgAsync"/> opens only the MTG catalog. <see cref="ConnectAsync"/> opens both and attaches the collection DB
/// to the MTG connection so queries can join across them (e.g. col.my_collection).
/// MTG reads use a small pool so a slow search does not block collection writes. Never hold connections outside this class.
/// </summary>
public sealed class DatabaseManager : IDisposable
{
    /// <summary>Bump when <see cref="MigrateCollectionSchemaAsync"/> gains new steps; persisted marker skips PRAGMA checks on warm connect.</summary>
    private const int CollectionSchemaVersion = 1;
    private const string CollectionSchemaMarkerFile = "collection_schema_version.txt";
    private const int MtgReadPoolSize = 3;

    private SqliteConnection? _mtgConnection;
    private SqliteConnection? _collectionConnection;
    private readonly MtgReadSlot[] _mtgReadSlots = CreateReadSlots();
    private readonly AsyncLocal<SqliteConnection?> _borrowedMtgConnection = new();
    private readonly SemaphoreSlim _lifecycleLock = new(1, 1);
    private readonly SemaphoreSlim _collectionLock = new(1, 1);
    private volatile bool _isConnected;
    private volatile bool _isMtgConnected;
    private volatile bool _hasCollectionAttached;
    private string? _collectionSchemaMarkerDirectory;
    private bool _disposed;

    private const int MaxConnectionRetries = 3;
    private const int BusyTimeoutMs = 5000;

    private sealed class MtgReadSlot
    {
        public SqliteConnection? Connection;
        public readonly SemaphoreSlim Gate = new(1, 1);
    }

    private static MtgReadSlot[] CreateReadSlots()
    {
        var slots = new MtgReadSlot[MtgReadPoolSize];
        for (int i = 0; i < slots.Length; i++)
            slots[i] = new MtgReadSlot();
        return slots;
    }

    static DatabaseManager()
    {
        SqlMapper.AddTypeHandler(new JsonArrayTypeHandler());
    }

    /// <summary>
    /// Opens the read-only MTG catalog and read pool without creating or attaching a collection DB.
    /// </summary>
    public async Task<bool> ConnectMtgAsync(string mtgDbPath)
    {
        await _lifecycleLock.WaitAsync();
        try
        {
            if (_isMtgConnected && !_hasCollectionAttached) return true;
            if (_isConnected) return true;

            if (!File.Exists(mtgDbPath))
                return false;

            var retryCount = 0;
            while (retryCount < MaxConnectionRetries)
            {
                try
                {
                    if (_mtgConnection is null || _mtgConnection.State != System.Data.ConnectionState.Open)
                    {
                        _mtgConnection?.Dispose();
                        _mtgConnection = await OpenMtgReadConnectionAsync(mtgDbPath, collectionDbPath: null);
                    }

                    await OpenMtgReadPoolAsync(mtgDbPath, collectionDbPath: null);

                    _hasCollectionAttached = false;
                    _isMtgConnected = true;
                    _isConnected = false;
                    return true;
                }
                catch (Exception)
                {
                    retryCount++;
                    if (retryCount >= MaxConnectionRetries) throw;
                    await Task.Delay(100 * retryCount);
                    DisconnectInternal();
                }
            }

            return false;
        }
        finally
        {
            _lifecycleLock.Release();
        }
    }

    /// <summary>
    /// Connects to both the MTG and Collection SQLite databases.
    /// Creates collection tables if they don't exist.
    /// </summary>
    /// <param name="collectionSchemaMarkerDirectory">
    /// Host directory for the collection schema version marker. When null or empty, migrations always run.
    /// </param>
    public async Task<bool> ConnectAsync(string mtgDbPath, string collectionDbPath, string? collectionSchemaMarkerDirectory = null)
    {
        await _lifecycleLock.WaitAsync();
        try
        {
            if (_isConnected) return true;

            // MTG-only connections have no collection attach; close them before opening the dual-DB path.
            if (_isMtgConnected)
                DisconnectInternal();

            _collectionSchemaMarkerDirectory = collectionSchemaMarkerDirectory;

            if (!File.Exists(mtgDbPath))
            {
                // Try to create collection even without MTG db
                await InitializeCollectionAsync(collectionDbPath);
                return false;
            }

            var retryCount = 0;
            while (retryCount < MaxConnectionRetries)
            {
                try
                {
                    // Connect Collection database (read-write)
                    if (_collectionConnection is null || _collectionConnection.State != System.Data.ConnectionState.Open)
                    {
                        _collectionConnection?.Dispose();
                        _collectionConnection = CreateConnection(collectionDbPath, readOnly: false);
                        await _collectionConnection.OpenAsync();
                        await ConfigureConnectionAsync(_collectionConnection, isCollection: true);
                    }

                    // Create collection tables
                    await ExecuteNonQueryAsync(_collectionConnection, SqlQueries.CreateCollectionTable);
                    await ExecuteNonQueryAsync(_collectionConnection, SqlQueries.CreateDecksTable);
                    await ExecuteNonQueryAsync(_collectionConnection, SqlQueries.CreateDeckCardsTable);
                    await MigrateCollectionSchemaAsync(_collectionConnection);

                    // Connect MTG database (read-only) and attach collection so we can JOIN col.my_collection in search/collection queries
                    if (_mtgConnection is null || _mtgConnection.State != System.Data.ConnectionState.Open)
                    {
                        _mtgConnection?.Dispose();
                        _mtgConnection = await OpenMtgReadConnectionAsync(mtgDbPath, collectionDbPath);
                    }

                    await OpenMtgReadPoolAsync(mtgDbPath, collectionDbPath);

                    _hasCollectionAttached = true;
                    _isMtgConnected = true;
                    _isConnected = true;
                    return true;
                }
                catch (Exception)
                {
                    retryCount++;
                    if (retryCount >= MaxConnectionRetries) throw;
                    await Task.Delay(100 * retryCount);
                    DisconnectInternal();
                }
            }

            return false;
        }
        finally
        {
            _lifecycleLock.Release();
        }
    }

    /// <summary>
    /// Gets the MTG database connection for the current read lease, or the primary connection.
    /// Throws if not connected.
    /// </summary>
    public SqliteConnection MtgConnection =>
        _borrowedMtgConnection.Value
        ?? _mtgConnection
        ?? throw new InvalidOperationException("MTG database not connected.");

    /// <summary>
    /// Gets the Collection database connection. Throws if not connected.
    /// </summary>
    public SqliteConnection CollectionConnection =>
        _collectionConnection ?? throw new InvalidOperationException("Collection database not connected.");

    /// <summary>True when both the MTG catalog and collection databases are open.</summary>
    public bool IsConnected => _isConnected &&
        (_mtgConnection?.State == System.Data.ConnectionState.Open) &&
        (_collectionConnection?.State == System.Data.ConnectionState.Open);

    /// <summary>True when the MTG catalog is open, with or without a collection DB.</summary>
    public bool IsMtgConnected => _isMtgConnected &&
        (_mtgConnection?.State == System.Data.ConnectionState.Open);

    /// <summary>True when MTG connections have the collection DB attached as <c>col</c>.</summary>
    public bool HasCollectionAttached => _hasCollectionAttached && IsConnected;

    /// <summary>Disconnect and reconnect.</summary>
    public async Task<bool> ReconnectAsync(string mtgDbPath, string collectionDbPath, string? collectionSchemaMarkerDirectory = null)
    {
        await DisconnectAsync();
        return await ConnectAsync(mtgDbPath, collectionDbPath, collectionSchemaMarkerDirectory);
    }

    /// <summary>Close all connections.</summary>
    public void Disconnect()
    {
        _lifecycleLock.Wait();
        try
        {
            DrainLocksForDisconnect();
            try
            {
                DisconnectInternal();
            }
            finally
            {
                ReleaseDrainLocks();
            }
        }
        finally
        {
            _lifecycleLock.Release();
        }
    }

    /// <summary>
    /// Asynchronously closes all connections. Use from async code paths on the UI thread
    /// to avoid a sync-over-async deadlock that <see cref="Disconnect"/> can cause.
    /// </summary>
    public async Task DisconnectAsync()
    {
        await _lifecycleLock.WaitAsync();
        try
        {
            await DrainLocksForDisconnectAsync();
            try
            {
                DisconnectInternal();
            }
            finally
            {
                ReleaseDrainLocks();
            }
        }
        finally
        {
            _lifecycleLock.Release();
        }
    }

    /// <summary>
    /// Executes a non-query SQL on the collection database with optional parameters.
    /// </summary>
    public async Task ExecuteCollectionSqlAsync(string sql, params (string name, object value)[] parameters)
    {
        if (!IsConnected)
            throw new InvalidOperationException("Database not connected.");

        var dynamicParams = new DynamicParameters();
        foreach (var (name, value) in parameters)
        {
            dynamicParams.Add(name, value);
        }

        await WithCollectionAsync(() => _collectionConnection!.ExecuteAsync(sql, dynamicParams));
    }

    /// <summary>
    /// Collection-connection lock. Prefer <see cref="RunWithCollectionLockAsync{T}"/>.
    /// </summary>
    public SemaphoreSlim ConnectionLock => _collectionLock;

    /// <summary>
    /// Holds the collection lock for the duration of <paramref name="action"/>.
    /// </summary>
    public Task<T> RunWithConnectionLockAsync<T>(Func<Task<T>> action) =>
        RunWithCollectionLockAsync(action);

    /// <inheritdoc cref="RunWithConnectionLockAsync{T}"/>
    public Task RunWithConnectionLockAsync(Func<Task> action) =>
        RunWithCollectionLockAsync(action);

    public async Task<T> RunWithCollectionLockAsync<T>(Func<Task<T>> action)
    {
        await _collectionLock.WaitAsync();
        try
        {
            return await action();
        }
        finally
        {
            _collectionLock.Release();
        }
    }

    public Task RunWithCollectionLockAsync(Func<Task> action) =>
        RunWithCollectionLockAsync(async () =>
        {
            await action();
            return true;
        });

    /// <summary>
    /// Like <see cref="RunWithCollectionLockAsync{T}"/> but throws when the databases are not connected.
    /// </summary>
    public Task<T> WithConnectedAsync<T>(Func<Task<T>> action) =>
        WithCollectionAsync(action);

    /// <inheritdoc cref="WithConnectedAsync{T}"/>
    public Task WithConnectedAsync(Func<Task> action) =>
        WithCollectionAsync(action);

    public Task<T> WithCollectionAsync<T>(Func<Task<T>> action) =>
        RunWithCollectionLockAsync(async () =>
        {
            if (!IsConnected)
                throw new InvalidOperationException("Database not connected.");
            return await action();
        });

    public Task WithCollectionAsync(Func<Task> action) =>
        WithCollectionAsync(async () =>
        {
            await action();
            return true;
        });

    /// <summary>
    /// Borrows a pooled MTG read connection for the duration of <paramref name="action"/>.
    /// Concurrent searches use different connections; disconnect waits until every lease is returned.
    /// </summary>
    public async Task<T> WithMtgReadAsync<T>(Func<Task<T>> action)
    {
        if (!IsMtgConnected)
            throw new InvalidOperationException("Database not connected.");

        var slot = await RentMtgReadSlotAsync();
        var previous = _borrowedMtgConnection.Value;
        _borrowedMtgConnection.Value = slot.Connection;
        try
        {
            if (!IsMtgConnected || slot.Connection is null)
                throw new InvalidOperationException("Database not connected.");
            return await action();
        }
        finally
        {
            _borrowedMtgConnection.Value = previous;
            slot.Gate.Release();
        }
    }

    private async Task<SqliteConnection> OpenMtgReadConnectionAsync(string mtgDbPath, string? collectionDbPath)
    {
        var connection = CreateConnection(mtgDbPath, readOnly: true);
        await connection.OpenAsync();
        await ConfigureConnectionAsync(connection, isCollection: false);
        if (!string.IsNullOrEmpty(collectionDbPath))
        {
            var escapedCollPath = collectionDbPath.Replace("'", "''");
            await AttachCollectionSchemaAsync(connection, escapedCollPath);
        }
        return connection;
    }

    private async Task OpenMtgReadPoolAsync(string mtgDbPath, string? collectionDbPath)
    {
        foreach (var slot in _mtgReadSlots)
        {
            if (slot.Connection is { State: ConnectionState.Open })
                continue;

            slot.Connection?.Dispose();
            slot.Connection = await OpenMtgReadConnectionAsync(mtgDbPath, collectionDbPath);
        }
    }

    private async Task<MtgReadSlot> RentMtgReadSlotAsync()
    {
        // Prefer a free slot; otherwise wait on the next slot in rotation.
        foreach (var slot in _mtgReadSlots)
        {
            if (await slot.Gate.WaitAsync(0))
                return slot;
        }

        var fallback = _mtgReadSlots[Environment.CurrentManagedThreadId % _mtgReadSlots.Length];
        await fallback.Gate.WaitAsync();
        return fallback;
    }

    private void DrainLocksForDisconnect()
    {
        _isConnected = false;
        _isMtgConnected = false;
        _collectionLock.Wait();
        foreach (var slot in _mtgReadSlots)
            slot.Gate.Wait();
    }

    private async Task DrainLocksForDisconnectAsync()
    {
        _isConnected = false;
        _isMtgConnected = false;
        await _collectionLock.WaitAsync();
        foreach (var slot in _mtgReadSlots)
            await slot.Gate.WaitAsync();
    }

    private void ReleaseDrainLocks()
    {
        foreach (var slot in _mtgReadSlots)
            slot.Gate.Release();
        _collectionLock.Release();
    }

    private static SqliteConnection CreateConnection(string dbPath, bool readOnly)
    {
        // Pooling must be off: pooled MTG handles can retain an ATTACH AS col across "dispose",
        // so the next open + ATTACH fails with "database col is already in use" (common after
        // disconnect → download → reconnect). Matches CardPriceDatabase / CardPriceSQLiteSync.
        var builder = new SqliteConnectionStringBuilder
        {
            DataSource = dbPath,
            Mode = readOnly ? SqliteOpenMode.ReadOnly : SqliteOpenMode.ReadWriteCreate,
            Pooling = false
        };
        return new SqliteConnection(builder.ConnectionString);
    }

    private static async Task ConfigureConnectionAsync(SqliteConnection connection, bool isCollection)
    {
        if (isCollection)
        {
            // Collection DB holds user-authored data: favor safer durability.
            await connection.ExecuteAsync(
                $"""
                PRAGMA busy_timeout = {BusyTimeoutMs};
                PRAGMA locking_mode = NORMAL;
                PRAGMA journal_mode = WAL;
                PRAGMA synchronous = NORMAL;
                PRAGMA temp_store = MEMORY;
                """);

            MtgLog.Debug("Configured collection database PRAGMAs: journal_mode=WAL, synchronous=NORMAL.");
        }
        else
        {
            // MTG master DB is a re-downloadable read-only cache: keep aggressive read performance settings.
            await connection.ExecuteAsync(
                $"""
                PRAGMA busy_timeout = {BusyTimeoutMs};
                PRAGMA locking_mode = NORMAL;
                PRAGMA synchronous = OFF;
                PRAGMA temp_store = MEMORY;
                PRAGMA journal_mode = MEMORY;
                PRAGMA cache_size = -32768;
                PRAGMA mmap_size = 268435456;
                """);

            MtgLog.Debug("Configured MTG master database PRAGMAs for read-optimized access.");
        }
    }

    private async Task InitializeCollectionAsync(string collectionDbPath)
    {
        _collectionConnection?.Dispose();
        _collectionConnection = CreateConnection(collectionDbPath, readOnly: false);
        await _collectionConnection.OpenAsync();
        await ConfigureConnectionAsync(_collectionConnection, isCollection: true);
        await ExecuteNonQueryAsync(_collectionConnection, SqlQueries.CreateCollectionTable);
        await ExecuteNonQueryAsync(_collectionConnection, SqlQueries.CreateDecksTable);
        await ExecuteNonQueryAsync(_collectionConnection, SqlQueries.CreateDeckCardsTable);
        await MigrateCollectionSchemaAsync(_collectionConnection);
    }

    private class PragmaTableInfo
    {
        public string Name { get; set; } = "";
    }

    private async Task MigrateCollectionSchemaAsync(SqliteConnection conn)
    {
        if (IsCollectionSchemaMarkerCurrent())
        {
            MtgLog.Debug("Collection schema migration skipped (marker matches).");
            return;
        }

        MtgLog.Info("Starting collection schema migration check.");

        bool hasSortOrder = false;
        bool hasIsFoil = false;
        bool hasIsEtched = false;
        bool hasReferencePriceUsd = false;
        bool hasReferenceCapturedAt = false;

        var columns = await conn.QueryAsync<PragmaTableInfo>(SqlQueries.CollectionTableInfo);
        foreach (var col in columns)
        {
            if (col.Name == "sort_order") hasSortOrder = true;
            if (col.Name == "is_foil") hasIsFoil = true;
            if (col.Name == "is_etched") hasIsEtched = true;
            if (col.Name == "reference_price_usd") hasReferencePriceUsd = true;
            if (col.Name == "reference_captured_at") hasReferenceCapturedAt = true;
        }

        if (!hasSortOrder)
        {
            MtgLog.Info("Migrating collection table: adding sort_order column and seeding values.");
            await ExecuteNonQueryAsync(conn, SqlQueries.CollectionAddSortOrder);
            await ExecuteNonQueryAsync(conn, SqlQueries.CollectionSeedSortOrder);
        }

        if (!hasIsFoil)
        {
            MtgLog.Info("Migrating collection table: adding is_foil column.");
            await ExecuteNonQueryAsync(conn, SqlQueries.CollectionAddIsFoil);
        }

        if (!hasIsEtched)
        {
            MtgLog.Info("Migrating collection table: adding is_etched column.");
            await ExecuteNonQueryAsync(conn, SqlQueries.CollectionAddIsEtched);
        }

        if (!hasReferencePriceUsd)
        {
            MtgLog.Info("Migrating collection table: adding reference_price_usd column.");
            await ExecuteNonQueryAsync(conn, SqlQueries.CollectionAddReferencePriceUsd);
        }

        if (!hasReferenceCapturedAt)
        {
            MtgLog.Info("Migrating collection table: adding reference_captured_at column.");
            await ExecuteNonQueryAsync(conn, SqlQueries.CollectionAddReferenceCapturedAt);
        }

        // Migrate Decks table — add CommanderName / CommanderArchetype if missing (single PRAGMA round trip).
        bool hasCommanderName = false;
        bool hasCommanderArchetype = false;
        var deckColumns = await conn.QueryAsync<PragmaTableInfo>(SqlQueries.DecksTableInfo);
        foreach (var col in deckColumns)
        {
            if (col.Name == "CommanderName")
                hasCommanderName = true;
            if (col.Name == "CommanderArchetype")
                hasCommanderArchetype = true;
        }

        if (!hasCommanderName)
        {
            MtgLog.Info("Migrating decks table: adding CommanderName column.");
            await ExecuteNonQueryAsync(conn, SqlQueries.DecksAddCommanderName);
        }

        if (!hasCommanderArchetype)
        {
            MtgLog.Info("Migrating decks table: adding CommanderArchetype column.");
            await ExecuteNonQueryAsync(conn, SqlQueries.DecksAddCommanderArchetype);
        }

        WriteCollectionSchemaMarker();
        MtgLog.Info("Collection schema migration check completed.");
    }

    private string? GetCollectionSchemaMarkerPath()
    {
        if (string.IsNullOrWhiteSpace(_collectionSchemaMarkerDirectory))
            return null;
        return Path.Combine(_collectionSchemaMarkerDirectory, CollectionSchemaMarkerFile);
    }

    private bool IsCollectionSchemaMarkerCurrent()
    {
        try
        {
            var path = GetCollectionSchemaMarkerPath();
            if (path is null || !File.Exists(path))
                return false;

            var stored = File.ReadAllText(path).Trim();
            return string.Equals(stored, CollectionSchemaVersion.ToString(), StringComparison.Ordinal);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private void WriteCollectionSchemaMarker()
    {
        try
        {
            var path = GetCollectionSchemaMarkerPath();
            if (path is null)
                return;
            File.WriteAllText(path, CollectionSchemaVersion.ToString());
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MtgLog.Warning($"Could not write collection schema marker: {ex.Message}");
        }
    }

    /// <summary>Deletes the collection schema marker in <paramref name="markerDirectory"/> if it exists.</summary>
    public static void ClearCollectionSchemaMarker(string markerDirectory)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(markerDirectory))
                return;
            var path = Path.Combine(markerDirectory, CollectionSchemaMarkerFile);
            if (File.Exists(path))
                File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MtgLog.Warning($"Could not clear collection schema marker: {ex.Message}");
        }
    }

    private static async Task ExecuteNonQueryAsync(SqliteConnection connection, string sql)
    {
        await connection.ExecuteAsync(sql);
    }

    /// <summary>
    /// Ensures the collection file is attached as schema <c>col</c> on the MTG connection.
    /// Detaches first if a stale <c>col</c> is present (e.g. pooled handle) so ATTACH never throws
    /// "database col is already in use".
    /// </summary>
    private static async Task AttachCollectionSchemaAsync(SqliteConnection mtgConnection, string escapedCollectionPath)
    {
        var existing = await mtgConnection.ExecuteScalarAsync<string?>(
            "SELECT name FROM pragma_database_list WHERE name = 'col' LIMIT 1");

        if (string.Equals(existing, "col", StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                await ExecuteNonQueryAsync(mtgConnection, "DETACH DATABASE col");
            }
            catch (Exception ex)
            {
                MtgLog.Warning($"Could not DETACH stale schema col before ATTACH: {ex.Message}");
            }
        }

        await ExecuteNonQueryAsync(mtgConnection, $"ATTACH DATABASE '{escapedCollectionPath}' AS col");
    }

    private void DisconnectInternal()
    {
        _isConnected = false;
        _isMtgConnected = false;
        _hasCollectionAttached = false;

        foreach (var slot in _mtgReadSlots)
            CloseAndDispose(ref slot.Connection, "MTG read pool");

        // Close + dispose so the OS releases file handles before we replace AllPrintings.sqlite
        // (e.g. in-app DB update). A closed-but-not-disposed SqliteConnection can keep Android
        // from deleting/overwriting the DB during extract, causing a long stall or failure.
        CloseAndDispose(ref _mtgConnection, "MTG");

        CloseAndDispose(ref _collectionConnection, "collection");
    }

    private static void CloseAndDispose(ref SqliteConnection? connection, string label)
    {
        if (connection == null) return;

        try
        {
            if (connection.State == ConnectionState.Open)
                connection.Close();
        }
        catch (Exception ex)
        {
            MtgLog.Warning($"Disconnect: error closing {label} connection: {ex.Message}");
        }
        finally
        {
            connection.Dispose();
            connection = null;
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        DisconnectInternal();
        _lifecycleLock.Dispose();
        _collectionLock.Dispose();
        foreach (var slot in _mtgReadSlots)
            slot.Gate.Dispose();
    }
}
