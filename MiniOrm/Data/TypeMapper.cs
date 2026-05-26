using System.Reflection;
using MiniOrm.Attributes;

namespace MiniOrm.Data;

public static class TypeMapper
{
    public static EntityMetadata GetMetadata<T>()
    {
        var type = typeof(T);

        // Get table name from [Table] attribute
        var tableAttr = type.GetCustomAttribute<TableAttribute>()
            ?? throw new Exception($"Class {type.Name} is missing [Table] attribute.");

        var metadata = new EntityMetadata
        {
            TableName = tableAttr.Name
        };

        // Loop through all properties of the class
        foreach (var prop in type.GetProperties())
        {
            // Check if property has [PrimaryKey]
            var pkAttr = prop.GetCustomAttribute<PrimaryKeyAttribute>();
            if (pkAttr != null)
            {
                metadata.PrimaryKey = new ColumnMetadata
                {
                    ColumnName   = "id",
                    PostgresType = "SERIAL",
                    IsNullable   = false,
                    Property     = prop
                };
                continue;
            }

            // Check if property has [Column]
            var colAttr = prop.GetCustomAttribute<ColumnAttribute>();
            if (colAttr == null) continue; // no attribute → skip

            var (pgType, isNullable) = ResolveType(prop.PropertyType);

            metadata.Columns.Add(new ColumnMetadata
            {
                ColumnName   = colAttr.Name,
                PostgresType = pgType,
                IsNullable   = isNullable,
                Property     = prop
            });
        }

        return metadata;
    }

    private static (string pgType, bool isNullable) ResolveType(Type type)
    {
        // Check if it's a nullable value type e.g. int?, decimal?, bool?
        var underlying = Nullable.GetUnderlyingType(type);
        bool isNullable = underlying != null || 
                          !type.IsValueType; // reference types (string) are nullable

        // Use underlying type if nullable, otherwise use the type itself
        var baseType = underlying ?? type;

        string pgType = baseType switch
        {
            _ when baseType == typeof(int)      => "INTEGER",
            _ when baseType == typeof(long)     => "BIGINT",
            _ when baseType == typeof(float)    => "REAL",
            _ when baseType == typeof(double)   => "DOUBLE PRECISION",
            _ when baseType == typeof(decimal)  => "NUMERIC",
            _ when baseType == typeof(bool)     => "BOOLEAN",
            _ when baseType == typeof(DateTime) => "TIMESTAMP",
            _ when baseType == typeof(Guid)     => "UUID",
            _ when baseType == typeof(string)   => "TEXT",
            _ => throw new Exception($"Unsupported type: {baseType.Name}")
        };

        return (pgType, isNullable);
    }
}