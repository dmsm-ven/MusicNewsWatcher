using Microsoft.Extensions.Configuration;

namespace MusicNewsWatcher.DatabaseMigration;

internal static class Program
{
    private static void Main(string[] args)
    {
        IConfiguration configuration = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: true, reloadOnChange: false)
            .AddEnvironmentVariables()
            .AddUserSecrets<Program>(optional: true)
            .Build();

        Console.WriteLine("MusicNewsWatcher database migration utility");
        Console.WriteLine("PostgreSQL -> SQLite");
        Console.WriteLine();
        Console.WriteLine("Configuration loaded. Migration execution will be added in the next step.");
    }
}
