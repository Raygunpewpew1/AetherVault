namespace AetherVault.Core;

/// <summary>
/// Runs <c>async void</c> event-handler work without letting exceptions tear down the process.
/// </summary>
public static class SafeAsync
{
    public static async void Run(Func<Task> work, string context)
    {
        try
        {
            await work().ConfigureAwait(true);
        }
        catch (OperationCanceledException)
        {
            // Expected when navigation or debounce cancels in-flight work.
        }
        catch (Exception ex)
        {
            Services.Logger.LogStuff($"{context}: {ex.GetType().Name}: {ex.Message}", LogLevel.Error);
            Services.Logger.LogStuff(ex.StackTrace ?? "", LogLevel.Error);
        }
    }
}
