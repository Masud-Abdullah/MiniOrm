using System.Reflection;
using MiniOrm.Attributes;
using MiniOrm.Data;
using Npgsql;
using NpgsqlTypes;

namespace MiniOrm.Migrations.Commands;

public class MigrationRunner
{
    private readonly string _connectionString;
    private readonly string _migrationsFolder;

    public MigrationRunner(string connectionString)
    {
        _connectionString = connectionString;
        _migrationsFolder = Path.Combine(AppContext.BaseDirectory, "Migrations");
        Directory.CreateDirectory(_migrationsFolder);
    }

    // Add migration with full diff support
    public void Add(string name)
    {
        var timestamp = DateTime.UtcNow.ToString("yyyyMMddHHmmss");
        var fileName = $"{timestamp}_{name}.sql";
        var filePath = Path.Combine(_migrationsFolder, fileName);

        using var conn = new NpgsqlConnection(_connectionString);
        conn.Open();

        var entityTypes = GetEntityTypes();
        var existingTables = GetExistingTables(conn, entityTypes.Select(t => GetTableName(t)).ToList());

        var upBuilder = new System.Text.StringBuilder();
        var downBuilder = new System.Text.StringBuilder();

        upBuilder.AppendLine("-- up");
        downBuilder.AppendLine("-- down");

        foreach (var type in entityTypes)
        {
            var metadata = GetMetadata(type);
            var tableName = metadata.TableName;

            if (!existingTables.ContainsKey(tableName))
            {
                // New table – generate CREATE TABLE
                upBuilder.AppendLine(GenerateCreateTable(metadata));
                downBuilder.AppendLine($"DROP TABLE IF EXISTS {tableName};");
            }
            else
            {
                // Existing table – diff columns
                var existingCols = existingTables[tableName];
                var (added, removed) = DiffColumns(metadata, existingCols);

                foreach (var col in added)
                {
                    var nullable = col.IsNullable ? "NULL" : "NOT NULL";
                    upBuilder.AppendLine(
                        $"ALTER TABLE {tableName} ADD COLUMN {col.ColumnName} {col.PostgresType} {nullable};");
                    // down: remove the added column
                    downBuilder.AppendLine($"ALTER TABLE {tableName} DROP COLUMN {col.ColumnName};");
                }

                foreach (var col in removed)
                {
                    // down: re-add the column (if you want full rollback)
                    // However, restoring data is complex – for this assignment, we'll just drop in up and re-add in down
                    // But typical migrations would only support forward ADD, and rollback would DROP.
                    // We'll handle symmetrical ADD/DROP.
                    // For removal, up does nothing (keep column), down adds it back.
                    // Actually, if a column is removed from the entity, the migration should DROP it in UP, and ADD it in DOWN.
                    // Let's implement that:
                    upBuilder.AppendLine($"ALTER TABLE {tableName} DROP COLUMN {col.ColumnName};");
                    var nullable = col.IsNullable ? "NULL" : "NOT NULL";
                    downBuilder.AppendLine(
                        $"ALTER TABLE {tableName} ADD COLUMN {col.ColumnName} {col.PostgresType} {nullable};");
                }
            }
        }

        // Write the file
        var finalSql = upBuilder.ToString() + "\n" + downBuilder.ToString();
        File.WriteAllText(filePath, finalSql);
        Console.WriteLine($"Migration created: {fileName}");
    }

    // Apply (unchanged logic, but will now execute incremental ALTERs)
    public void Apply()
    {
        using var conn = new NpgsqlConnection(_connectionString);
        conn.Open();

        EnsureMigrationsTable(conn);

        var applied = GetAppliedMigrations(conn);
        var files = Directory.GetFiles(_migrationsFolder, "*.sql")
            .OrderBy(f => f)
            .ToList();

        foreach (var file in files)
        {
            var migrationName = Path.GetFileNameWithoutExtension(file);
            if (applied.Contains(migrationName))
            {
                Console.WriteLine($"[already applied] {migrationName}");
                continue;
            }

            var content = File.ReadAllText(file);
            var upSql = ExtractSection(content, "-- up", "-- down");

            using var cmd = new NpgsqlCommand(upSql, conn);
            cmd.ExecuteNonQuery();

            var recordCmd = new NpgsqlCommand(
                "INSERT INTO __migrations (name, applied_at) VALUES (@name, @at)", conn);
            recordCmd.Parameters.AddWithValue("@name", migrationName);
            recordCmd.Parameters.AddWithValue("@at", DateTime.UtcNow);
            recordCmd.ExecuteNonQuery();

            Console.WriteLine($"[applied] {migrationName}");
        }
    }

    // List (unchanged)
    public void List()
    {
        using var conn = new NpgsqlConnection(_connectionString);
        conn.Open();

        EnsureMigrationsTable(conn);

        var applied = GetAppliedMigrations(conn);
        var files = Directory.GetFiles(_migrationsFolder, "*.sql")
            .OrderBy(f => f)
            .ToList();

        if (!files.Any())
        {
            Console.WriteLine("No migrations found.");
            return;
        }

        foreach (var file in files)
        {
            var migrationName = Path.GetFileNameWithoutExtension(file);
            var status = applied.Contains(migrationName) ? "applied" : "pending";
            Console.WriteLine($"[{status}] {migrationName}");
        }
    }

    // Rollback (unchanged, uses down section)
    public void Rollback()
    {
        using var conn = new NpgsqlConnection(_connectionString);
        conn.Open();

        EnsureMigrationsTable(conn);

        var applied = GetAppliedMigrations(conn);
        if (!applied.Any())
        {
            Console.WriteLine("No migrations to rollback.");
            return;
        }

        var lastMigration = applied.Last();
        var file = Directory.GetFiles(_migrationsFolder, $"{lastMigration}.sql")
            .FirstOrDefault();

        if (file == null)
        {
            Console.WriteLine($"Migration file not found: {lastMigration}");
            return;
        }

        var content = File.ReadAllText(file);
        var downSql = ExtractSection(content, "-- down", null);

        using var cmd = new NpgsqlCommand(downSql, conn);
        cmd.ExecuteNonQuery();

        var deleteCmd = new NpgsqlCommand(
            "DELETE FROM __migrations WHERE name = @name", conn);
        deleteCmd.Parameters.AddWithValue("@name", lastMigration);
        deleteCmd.ExecuteNonQuery();

        Console.WriteLine($"[rolled back] {lastMigration}");
    }

    // ---------- Helper methods ----------

    private void EnsureMigrationsTable(NpgsqlConnection conn)
    {
        var sql = @"CREATE TABLE IF NOT EXISTS __migrations (
            id SERIAL PRIMARY KEY,
            name TEXT NOT NULL,
            applied_at TIMESTAMP NOT NULL
        )";
        using var cmd = new NpgsqlCommand(sql, conn);
        cmd.ExecuteNonQuery();
    }

    private List<string> GetAppliedMigrations(NpgsqlConnection conn)
    {
        var result = new List<string>();
        using var cmd = new NpgsqlCommand(
            "SELECT name FROM __migrations ORDER BY applied_at", conn);
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
            result.Add(reader.GetString(0));
        return result;
    }

    private string ExtractSection(string content, string startMarker, string? endMarker)
    {
        var lines = content.Split('\n');
        var capture = false;
        var sb = new System.Text.StringBuilder();

        foreach (var line in lines)
        {
            if (line.Trim() == startMarker)
            {
                capture = true;
                continue;
            }
            if (endMarker != null && line.Trim() == endMarker)
                break;
            if (capture)
                sb.AppendLine(line);
        }

        return sb.ToString().Trim();
    }

    private List<Type> GetEntityTypes()
    {
        var miniOrmAssembly = AppDomain.CurrentDomain.GetAssemblies()
            .FirstOrDefault(a => a.GetName().Name == "MiniOrm");

        if (miniOrmAssembly == null)
            throw new Exception("MiniOrm assembly not found.");

        return miniOrmAssembly.GetTypes()
            .Where(t => t.GetCustomAttribute<TableAttribute>() != null)
            .ToList();
    }

    private EntityMetadata GetMetadata(Type type)
    {
        var method = typeof(TypeMapper)
            .GetMethod("GetMetadata")!
            .MakeGenericMethod(type);
        return (EntityMetadata)method.Invoke(null, null)!;
    }

    private string GetTableName(Type type)
    {
        var attr = type.GetCustomAttribute<TableAttribute>();
        return attr?.Name ?? type.Name.ToLower();
    }

    // Fetch existing columns from database for given tables
    private Dictionary<string, Dictionary<string, ColumnInfo>> GetExistingTables(NpgsqlConnection conn, List<string> tableNames)
    {
        var result = new Dictionary<string, Dictionary<string, ColumnInfo>>();
        if (!tableNames.Any()) return result;

        var sql = @"
            SELECT table_name, column_name, data_type, is_nullable
            FROM information_schema.columns
            WHERE table_name = ANY(@tableNames)
            ORDER BY table_name, ordinal_position";

        using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("@tableNames", tableNames.ToArray());

        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            var table = reader.GetString(0);
            var colName = reader.GetString(1);
            var dataType = reader.GetString(2);
            var isNullable = reader.GetString(3) == "YES";

            if (!result.ContainsKey(table))
                result[table] = new Dictionary<string, ColumnInfo>();

            result[table][colName] = new ColumnInfo(colName, dataType, isNullable);
        }

        return result;
    }

    // Diff: returns (added columns, removed columns) based on entity metadata vs existing schema
    private (List<ColumnMetadata> added, List<ColumnMetadata> removed) DiffColumns(
        EntityMetadata metadata,
        Dictionary<string, ColumnInfo> existingCols)
    {
        var added = new List<ColumnMetadata>();
        var removed = new List<ColumnMetadata>();

        // All columns from entity (including PK? No, PK is separate and already exists)
        var entityColumns = metadata.Columns.ToDictionary(c => c.ColumnName);

        // Find added: in entity but not in existing
        foreach (var col in metadata.Columns)
        {
            if (!existingCols.ContainsKey(col.ColumnName))
                added.Add(col);
        }

        // Find removed: in existing but not in entity (excluding primary key which is always 'id')
        foreach (var existing in existingCols.Keys)
        {
            if (existing == "id") continue; // primary key stays
            if (!entityColumns.ContainsKey(existing))
            {
                // Create a dummy ColumnMetadata to represent the removed column
                var removedCol = new ColumnMetadata
                {
                    ColumnName = existing,
                    PostgresType = existingCols[existing].DataType.ToUpper(), // best guess
                    IsNullable = existingCols[existing].IsNullable
                };
                removed.Add(removedCol);
            }
        }

        return (added, removed);
    }

    private string GenerateCreateTable(EntityMetadata metadata)
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"CREATE TABLE IF NOT EXISTS {metadata.TableName} (");
        sb.AppendLine($"  {metadata.PrimaryKey.ColumnName} SERIAL PRIMARY KEY,");

        for (int i = 0; i < metadata.Columns.Count; i++)
        {
            var col = metadata.Columns[i];
            var nullable = col.IsNullable ? "NULL" : "NOT NULL";
            var comma = i < metadata.Columns.Count - 1 ? "," : "";
            sb.AppendLine($"  {col.ColumnName} {col.PostgresType} {nullable}{comma}");
        }

        sb.AppendLine(");");
        return sb.ToString();
    }

    private class ColumnInfo
    {
        public string Name { get; }
        public string DataType { get; }
        public bool IsNullable { get; }

        public ColumnInfo(string name, string dataType, bool isNullable)
        {
            Name = name;
            DataType = dataType;
            IsNullable = isNullable;
        }
    }
}