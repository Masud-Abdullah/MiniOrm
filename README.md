# MiniOrm — Scratch ORM with ADO.NET

A simplified ORM built from scratch using ADO.NET and Npgsql.

## Projects
- **MiniOrm** — ORM library and demo
- **MiniOrm.Migrations** — Migration CLI

## PostgreSQL Setup
1. Install PostgreSQL
2. Create database:
```sql
CREATE DATABASE miniorm_db;
```

## Environment Variable
Set the connection string:
```bash
export MINIORM_CONN="Host=localhost;Port=5432;Username=postgres;Password=postgres;Database=miniorm_db"
```

## Run Migrations
```bash
cd MiniOrm.Migrations
dotnet run -- migrations add "InitialCreate"
dotnet run -- migrations apply
dotnet run -- migrations list
dotnet run -- migrations rollback
```

## Run Demo
```bash
cd MiniOrm
dotnet run
```

## Type Mapping
| C# Type | PostgreSQL Type | Nullable |
|---------|----------------|----------|
| int (PK) | SERIAL | PRIMARY KEY |
| int | INTEGER | NOT NULL |
| decimal | NUMERIC | NOT NULL |
| decimal? | NUMERIC | NULL |
| string | TEXT | NOT NULL |
| string? | TEXT | NULL |
| bool | BOOLEAN | NOT NULL |
| DateTime | TIMESTAMP | NOT NULL |
| Guid | UUID | NOT NULL |

## Attribute Filtering
Only properties marked with `[Column]` or `[PrimaryKey]` are mapped.
Properties without these attributes are ignored — this prevents
navigation properties from being mapped to columns.