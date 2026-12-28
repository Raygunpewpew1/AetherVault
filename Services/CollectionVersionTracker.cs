namespace AetherVault.Services;

/// <summary>
/// Shared collection version so price caches can observe mutations without depending on <see cref="ICollectionService"/>.
/// </summary>
public sealed class CollectionVersionTracker
{
    private int _version;

    public int Version => Volatile.Read(ref _version);

    public event Action? Changed;

    public void Bump()
    {
        Interlocked.Increment(ref _version);
        Changed?.Invoke();
    }
}
