namespace Innovayse.Hostpanel.Plugins.Namecheap.Tests.Fixtures;

/// <summary>No-op <see cref="IDisposable"/> returned by <see cref="CapturingLogger{T}.BeginScope{TState}"/>.</summary>
internal sealed class NullScope : IDisposable
{
    /// <summary>Gets the shared singleton instance.</summary>
    public static readonly NullScope Instance = new();

    /// <inheritdoc/>
    public void Dispose()
    {
    }
}
