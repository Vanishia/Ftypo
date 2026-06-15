namespace SpellingDrill.Services;

public enum QueueOrderPreference
{
    ReviewFirst,
    NewFirst,
}

public class UserSettingsService
{
    private const string QueueOrderPreferenceKey = "queue_order_preference";
    private const string ReviewFirstValue = "review_first";
    private const string NewFirstValue = "new_first";

    private readonly DatabaseService _db;

    public UserSettingsService(DatabaseService db)
    {
        _db = db;
    }

    public QueueOrderPreference QueueOrderPreference
    {
        get => ParseQueueOrderPreference(_db.GetMetaValue(QueueOrderPreferenceKey));
        set => _db.SetMetaValue(QueueOrderPreferenceKey, SerializeQueueOrderPreference(value));
    }

    public static QueueOrderPreference ParseQueueOrderPreference(string? value)
    {
        return string.Equals(value, NewFirstValue, StringComparison.Ordinal)
            ? QueueOrderPreference.NewFirst
            : QueueOrderPreference.ReviewFirst;
    }

    public static string SerializeQueueOrderPreference(QueueOrderPreference preference)
    {
        return preference == QueueOrderPreference.NewFirst ? NewFirstValue : ReviewFirstValue;
    }
}
