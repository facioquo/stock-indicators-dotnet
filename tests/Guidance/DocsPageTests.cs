namespace FacioQuo.Stock.Indicators.Guidance.Tests;

[TestClass]
public sealed class DocsPageTests
{
    [TestMethod]
    public void Section_HashLineInsideACodeFence_DoesNotEndTheSection()
    {
        const string page = """
            ## Historical price bars requirements

            Restore first:

            ```bash
            # restore
            dotnet restore
            ```

            You need at least 15 bars.

            ## Response
            """;

        Assert.AreEqual(
            "Restore first:\n\n```bash\n# restore\ndotnet restore\n```\n\nYou need at least 15 bars.",
            DocsPage.Section(page, "Historical price bars requirements"));
    }

    [TestMethod]
    public void Section_HeadingTextInsideACodeFence_IsNotTheSection()
    {
        const string page = """
            ```bash
            # Usage
            ```

            ## Usage

            Call it.
            """;

        Assert.AreEqual("Call it.", DocsPage.Section(page, "Usage"));
    }
}
