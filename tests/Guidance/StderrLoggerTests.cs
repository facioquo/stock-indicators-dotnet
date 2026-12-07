using Microsoft.Extensions.Logging;

namespace FacioQuo.Stock.Indicators.Guidance.Tests;

[TestClass]
public sealed class StderrLoggerTests
{
    [TestMethod]
    public void Log_BelowTheMinimum_WritesNothing()
    {
        using StringWriter writer = new();
        using StderrLoggerFactory factory = new(writer, LogLevel.Information);
        ILogger logger = factory.CreateLogger("Category");

        logger.Log(LogLevel.Debug, new EventId(7), "quiet", null, static (s, _) => s);
        logger.Log(LogLevel.None, new EventId(7), "none", null, static (s, _) => s);

        Assert.IsEmpty(writer.ToString());
        Assert.IsFalse(logger.IsEnabled(LogLevel.None));
    }

    [TestMethod]
    public void Log_AtOrAboveTheMinimum_WritesLabelCategoryEventAndMessage()
    {
        using StringWriter writer = new();
        using StderrLoggerFactory factory = new(writer, LogLevel.Information);
        ILogger logger = factory.CreateLogger("Category");

        logger.Log(LogLevel.Information, new EventId(7), "hello", null, static (s, _) => s);
        logger.Log(LogLevel.Error, new EventId(8), "broke", new InvalidOperationException("why"), static (s, _) => s);

        string[] lines = writer.ToString().Split(Environment.NewLine);
        Assert.AreEqual("info: Category[7] hello", lines[0]);
        Assert.AreEqual("fail: Category[8] broke", lines[1]);
        Assert.AreEqual("System.InvalidOperationException: why", lines[2]);
    }
}
