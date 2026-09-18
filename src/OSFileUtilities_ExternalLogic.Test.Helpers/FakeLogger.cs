using Microsoft.Extensions.Logging;

namespace OutSystems.OSFileUtilities_ExternalLogic.Test.Helpers;

/// <summary>
/// An <see cref="ILogger"/> that records what was written to it.
/// </summary>
/// <remarks>
/// The ODC platform injects the real logger into the library's constructor, so off-platform there is
/// nothing to inspect: <see cref="Microsoft.Extensions.Logging.Abstractions.NullLogger"/> discards
/// everything and the platform's own implementation is unreachable. Tests that need to assert the
/// library logged something use this instead.
/// </remarks>
public sealed class FakeLogger : ILogger {

    private readonly List<Entry> entries = [];

    /// <summary>Everything logged so far, in the order it was written.</summary>
    public IReadOnlyList<Entry> Entries => entries;

    /// <summary>Scopes are not recorded: nothing in the library opens one.</summary>
    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    /// <summary>
    /// Always enabled, so a test sees what the library chose to write rather than what a level filter
    /// allowed through.
    /// </summary>
    public bool IsEnabled(LogLevel logLevel) => true;

    /// <inheritdoc />
    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter) {
        ArgumentNullException.ThrowIfNull(formatter);

        // Formatting here rather than storing the state keeps assertions on the message a test would
        // actually read, with the structured placeholders already substituted.
        entries.Add(new Entry(logLevel, formatter(state, exception), exception));
    }

    /// <summary>One recorded log entry.</summary>
    /// <param name="Level">Level it was written at.</param>
    /// <param name="Message">Message after the structured placeholders were substituted.</param>
    /// <param name="Exception">Exception passed alongside it, if any.</param>
    public sealed record Entry(LogLevel Level, string Message, Exception? Exception);
}
