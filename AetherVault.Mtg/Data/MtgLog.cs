using AetherVault.Services;

namespace AetherVault.Data;

/// <summary>
/// Optional host log sink for library diagnostics. The library never writes log files;
/// a host such as the MAUI app can assign <see cref="Write"/> to its existing logger.
/// </summary>
public static class MtgLog
{
    /// <summary>Receives (message, level). Null means diagnostics are dropped.</summary>
    public static Action<string, LogLevel>? Write { get; set; }

    public static void Debug(string message) => Write?.Invoke(message, LogLevel.Debug);

    public static void Info(string message) => Write?.Invoke(message, LogLevel.Info);

    public static void Warning(string message) => Write?.Invoke(message, LogLevel.Warning);

    public static void Error(string message) => Write?.Invoke(message, LogLevel.Error);
}
