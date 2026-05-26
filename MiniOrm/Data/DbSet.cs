using System.Text;
using Npgsql;

namespace MiniOrm.Data;

public class DbSet<T> where T : new()
{
    private readonly NpgsqlConnection _connection;
    private readonly EntityMetadata _metadata;

    public DbSet(NpgsqlConnection connection)
    {
        _connection = connection;
        _metadata = TypeMapper.GetMetadata<T>();
    }

    // Insert
    public int Insert(T entity)
    {
        var columns = _metadata.Columns;
        var colNames = string.Join(", ", columns.Select(c => c.ColumnName));
        var paramNames = string.Join(", ", columns.Select(c => "@" + c.ColumnName));

        var sql = $"INSERT INTO {_metadata.TableName} ({colNames}) " +
                  $"VALUES ({paramNames}) RETURNING id";

        using var cmd = new NpgsqlCommand(sql, _connection);

        foreach (var col in columns)
        {
            var value = col.Property.GetValue(entity);
            cmd.Parameters.AddWithValue("@" + col.ColumnName,
                value ?? DBNull.Value);
        }

        var result = cmd.ExecuteScalar();
        var newId = Convert.ToInt32(result);

        // Set the Id back on the entity
        _metadata.PrimaryKey.Property.SetValue(entity, newId);

        return newId;
    }

    // Find By Id
    public T? FindById(int id)
    {
        var sql = $"SELECT * FROM {_metadata.TableName} " +
                  $"WHERE {_metadata.PrimaryKey.ColumnName} = @id";

        using var cmd = new NpgsqlCommand(sql, _connection);
        cmd.Parameters.AddWithValue("@id", id);

        using var reader = cmd.ExecuteReader();

        if (reader.Read())
            return MapRow(reader);

        return default;
    }

    // Get All
    public IEnumerable<T> GetAll()
    {
        var sql = $"SELECT * FROM {_metadata.TableName}";
        using var cmd = new NpgsqlCommand(sql, _connection);
        using var reader = cmd.ExecuteReader();

        var results = new List<T>();
        while (reader.Read())
            results.Add(MapRow(reader));

        return results;
    }

    // Update
    public void Update(T entity)
    {
        var columns = _metadata.Columns;
        var setClauses = string.Join(", ",
            columns.Select(c => $"{c.ColumnName} = @{c.ColumnName}"));

        var sql = $"UPDATE {_metadata.TableName} SET {setClauses} " +
                  $"WHERE {_metadata.PrimaryKey.ColumnName} = @id";

        using var cmd = new NpgsqlCommand(sql, _connection);

        foreach (var col in columns)
        {
            var value = col.Property.GetValue(entity);
            cmd.Parameters.AddWithValue("@" + col.ColumnName,
                value ?? DBNull.Value);
        }

        var pkValue = _metadata.PrimaryKey.Property.GetValue(entity);
        cmd.Parameters.AddWithValue("@id", pkValue!);

        cmd.ExecuteNonQuery();
    }

    // Delete
    public void Delete(int id)
    {
        var sql = $"DELETE FROM {_metadata.TableName} " +
                  $"WHERE {_metadata.PrimaryKey.ColumnName} = @id";

        using var cmd = new NpgsqlCommand(sql, _connection);
        cmd.Parameters.AddWithValue("@id", id);
        cmd.ExecuteNonQuery();
    }

    // Map Row
    private T MapRow(NpgsqlDataReader reader)
    {
        var entity = new T();

        // Map primary key
        var pkValue = reader[_metadata.PrimaryKey.ColumnName];
        _metadata.PrimaryKey.Property.SetValue(entity, pkValue);

        // Map all other columns
        foreach (var col in _metadata.Columns)
        {
            var value = reader[col.ColumnName];

            if (value == DBNull.Value)
                col.Property.SetValue(entity, null);
            else
                col.Property.SetValue(entity, value);
        }

        return entity;
    }
}