namespace BasementKeeper.Core;

public enum WorkshopSort { Popular, Best, Trending, Newest }

public sealed record WorkshopItem(string Id, string Title, string? PreviewUrl, bool Subscribed, long Likes);
public sealed record WorkshopPage(IReadOnlyList<WorkshopItem> Items, int Total);

/// <summary>Steam can't be used right now. The message says why.</summary>
public sealed class WorkshopException(string message) : Exception(message);

/// <summary>Isaac's Workshop, through the Steam app on this PC.</summary>
public interface IWorkshop
{
    /// <param name="page">Counted from 1.</param>
    Task<WorkshopPage> Search(string text, WorkshopSort sort, int page);
    Task SetSubscribed(string id, bool on);
    Task<IReadOnlyDictionary<string, IReadOnlyList<RequiredItem>>> Requirements(IReadOnlyList<string> ids);
    /// <summary>Steam shows Isaac as running until this is called.</summary>
    void Close();
}
