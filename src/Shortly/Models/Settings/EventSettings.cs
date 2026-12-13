namespace Shortly.Models.Settings;

internal sealed class EventSettings
{
    public enum EventStoreType
    {
        Local,
        FastDb,
        Db
    }

    public EventStoreType Type { get; set; } = EventStoreType.Local;
}
