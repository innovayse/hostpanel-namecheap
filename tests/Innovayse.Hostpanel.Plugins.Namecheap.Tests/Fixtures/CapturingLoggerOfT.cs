using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Namecheap.Tests.Fixtures;

/// <summary>
/// A logger for the category the plugin asks for that records every formatted message, exception and scope it receives,
/// without asserting on them itself. Tests use it to prove that sensitive values (the key, the code, the contact,
/// Namecheap's own sentences) never reach the logger, no matter which log call or overload writes them.
/// </summary>
/// <typeparam name="T">The category the logger stands in for.</typeparam>
public sealed class CapturingLogger<T> : ILogger<T>
{
    /// <summary>Gets every message formatted through <see cref="Log{TState}"/>, in order.</summary>
    public List<string> Messages { get; } = [];

    /// <summary>Gets every scope state's string form passed to <see cref="BeginScope{TState}"/>, in order.</summary>
    public List<string> Scopes { get; } = [];

    /// <inheritdoc/>
    public IDisposable? BeginScope<TState>(TState state)
        where TState : notnull
    {
        Scopes.Add(state.ToString() ?? string.Empty);
        return NullScope.Instance;
    }

    /// <inheritdoc/>
    public bool IsEnabled(LogLevel logLevel)
    {
        return true;
    }

    /// <inheritdoc/>
    public void Log<TState>(
        LogLevel logLevel,
        EventId eventId,
        TState state,
        Exception? exception,
        Func<TState, Exception?, string> formatter)
    {
        Messages.Add(formatter(state, exception));
        if (exception is not null)
        {
            // The exception's own message and ToString are a distinct channel a credential could leak through, for
            // example an HTTP client that embeds the request body in its message.
            Messages.Add(exception.ToString());
        }
    }
}
