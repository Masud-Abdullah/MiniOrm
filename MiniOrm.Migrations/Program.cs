using MiniOrm.Migrations.Commands;

var connStr = Environment.GetEnvironmentVariable("MINIORM_CONN")
    ?? "Host=localhost;Port=5432;Username=postgres;Password=postgres;Database=miniorm_db";

var runner = new MigrationRunner(connStr);

if (args.Length < 2 || args[0] != "migrations")
{
    Console.WriteLine("Usage:");
    Console.WriteLine("  dotnet run -- migrations add <Name>");
    Console.WriteLine("  dotnet run -- migrations apply");
    Console.WriteLine("  dotnet run -- migrations list");
    Console.WriteLine("  dotnet run -- migrations rollback");
    return;
}

switch (args[1])
{
    case "add":
        if (args.Length < 3)
        {
            Console.WriteLine("Please provide a migration name.");
            return;
        }
        runner.Add(args[2]);
        break;

    case "apply":
        runner.Apply();
        break;

    case "list":
        runner.List();
        break;

    case "rollback":
        runner.Rollback();
        break;

    default:
        Console.WriteLine($"Unknown command: {args[1]}");
        break;
}