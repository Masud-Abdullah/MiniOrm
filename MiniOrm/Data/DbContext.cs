using System.Reflection;
using Npgsql;

namespace MiniOrm.Data;

public abstract class DbContext : IDisposable
{
    private readonly NpgsqlConnection _connection;

    protected DbContext(string connectionString)
    {
        _connection = new NpgsqlConnection(connectionString);
        _connection.Open();
        InitializeDbSets();
    }

    private void InitializeDbSets()
    {
        // Find all properties in the child class that are DbSet<T>
        var dbSetProperties = GetType()
            .GetProperties()
            .Where(p => p.PropertyType.IsGenericType &&
                        p.PropertyType.GetGenericTypeDefinition() == typeof(DbSet<>));

        foreach (var prop in dbSetProperties)
        {
            // Get the T in DbSet<T>
            var entityType = prop.PropertyType.GetGenericArguments()[0];

            // Create a DbSet<T> instance using reflection
            var dbSetType = typeof(DbSet<>).MakeGenericType(entityType);
            var dbSetInstance = Activator.CreateInstance(dbSetType, _connection);

            // Assign it to the property
            prop.SetValue(this, dbSetInstance);
        }
    }

    public void Dispose()
    {
        _connection.Close();
        _connection.Dispose();
    }
}