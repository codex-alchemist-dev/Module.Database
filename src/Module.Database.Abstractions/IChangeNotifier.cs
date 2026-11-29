namespace Cdax.Database;

/// <summary>Publish and subscribe on named channels. Messages are hints: a subscriber re-reads the data and tolerates duplicates and gaps.</summary>
public interface IChangeNotifier
{
    /// <summary>Publishes <paramref name="payload"/> on <paramref name="channel"/>.</summary>
    Task PublishAsync(string channel, string payload, CancellationToken ct = default);

    /// <summary>Subscribes to <paramref name="channel"/>; dispose the result to stop.</summary>
    Task<IAsyncDisposable> SubscribeAsync(string channel, Func<string, CancellationToken, Task> onMessage, CancellationToken ct = default);
}
