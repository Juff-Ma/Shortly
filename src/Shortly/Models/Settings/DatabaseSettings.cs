namespace Shortly.Models.Settings;

internal sealed class DatabaseSettings
{
    public enum DatabaseType
    {
        Sqlite,
        Postgres,
        MySql
    }

    public DatabaseType Engine { get; set; } = DatabaseType.Sqlite;
    public string? DataSource { get; set; }
}
