using Microsoft.Extensions.Logging;

namespace FacioQuo.Stock.Indicators.Guidance;

// Writes the MCP SDK's log lines to stderr, since stdout carries only JSON-RPC messages. It stands in for
// Microsoft.Extensions.Logging.Console, whose configuration and options stack the server has no use for and would
// make up most of its size.
internal sealed class StderrLoggerFactory(TextWriter writer, LogLevel minimum) : ILoggerFactory
{
    public ILogger CreateLogger(string categoryName) => new StderrLogger(writer, categoryName, minimum);

    // The server creates its loggers only through this factory, so it has no providers to add.
    public void AddProvider(ILoggerProvider provider) => throw new NotSupportedException("This factory writes only to stderr.");

    public void Dispose()
    {
        // Nothing to release: the writer belongs to the caller.
    }
}

internal sealed class StderrLogger(TextWriter writer, string category, LogLevel minimum) : ILogger
{
    public IDisposable? BeginScope<TState>(TState state)
        where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => logLevel != LogLevel.None && logLevel >= minimum;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        ArgumentNullException.ThrowIfNull(formatter);

        if (!IsEnabled(logLevel))
        {
            return;
        }

        // The same level labels as the console logger, one line per entry, then the exception if there is one.
        string line = $"{Label(logLevel)}: {category}[{eventId.Id}] {formatter(state, exception)}";
        writer.WriteLine(exception is null ? line : $"{line}{Environment.NewLine}{exception}");
    }

    private static string Label(LogLevel logLevel) => logLevel switch {
        LogLevel.Trace => "trce",
        LogLevel.Debug => "dbug",
        LogLevel.Information => "info",
        LogLevel.Warning => "warn",
        LogLevel.Error => "fail",
        LogLevel.Critical or LogLevel.None => "crit",
        _ => "crit",
    };
}
