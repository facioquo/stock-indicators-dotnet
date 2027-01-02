---
title: Example usage code
description: The Stock Indicators for .NET library is a simple yet flexible tool to help you build your financial market systems.  Here's a few complete working examples that you can download and try yourself.
---

# Example usage code

To help you get started, here are a few minimalist [.NET](https://dotnet.microsoft.com/download) C# projects that you can review.  They are complete working examples.

- `ConsoleApp` is a minimalist example of how to use the library (start here)
- `Backtest` is a slightly more complicated example of how to analyze results; it is educational, assumes fills at the signal bar's close, and ignores fees and slippage
- `CustomIndicatorsLibrary` shows how to [create custom indicators](/guide/customization), including an ATR-weighted average and alternative Pivot Points with custom fourth- and fifth-level bars added
- `CustomIndicatorsUsage` calls both custom indicators just like indicators from the main library
- `UseQuoteApi` fetches daily bars from Alpaca and follows page tokens when more history is returned
- `LiveSignals` is a live market desk: real crypto or US stock feeds, daily regimes and rotation across a basket, explained one-minute signals, and narrated insights in a browser or headless console (no key needed for crypto)

For more information on how to use this library overall, see the [Guide](/guide/).

## Getting started with our sample projects

`LiveSignals` streams crypto from Kraken's public feed by default, with no key. Its US stock mode and the `UseQuoteApi` example use Alpaca market data instead; to run those, [get a free Alpaca API key and secret](https://docs.alpaca.markets/), then set your local environment variables.

Run the following command line items to set, after replacing the `MY-ALPACA-KEY` and `MY-ALPACA-SECRET` values; then restart your IDE.

```bash
# use your own keys
setx ALPACA_KEY "MY-ALPACA-KEY"
setx ALPACA_SECRET "MY-ALPACA-SECRET"
```

## Get and run the sample projects

1. [Download the ZIP file](/FacioQuo.Stock.Indicators-Examples.zip) and extract contents
2. Open `Examples.slnx` in [Visual Studio](https://visualstudio.microsoft.com)
3. Review the code in the `Program.cs` file(s)
4. Run the `ConsoleApp` or any other project with one of the following methods:
   - select (will be bold in Solution Explorer) and press the `CTRL+F5` key
   - execute `dotnet run` CLI command in the `ConsoleApp` project folder
   - clicking the play button

     ![how to execute the code](run.png)

All example projects use `3.*`, which restores the latest compatible v3 release.

The ZIP also includes an `.mcp.json` that connects coding agents to the [guidance MCP server](/guide/guidance-server) in Visual Studio, Claude Code, GitHub Copilot in VS Code, and the Copilot CLI. Build the solution once before you start your agent, so the server answers from the library version these projects restore.

## Backtest example

This example illustrates how to align indicator results with input bars and update a simple position ledger. It assumes execution at the same close used to calculate each signal and excludes fees and slippage, so its output is not a realistic performance result.

``` csharp
/* This is an educational example of a basic 20-year
 * Stochastic RSI backtest-style analysis. It buys one share
 * when %K is below 20 and crosses over %D, and reverses to
 * short when %K is above 80 and crosses below %D.
 *
 * It assumes a fill at the same bar close used to calculate
 * the signal and ignores fees and slippage. Those assumptions
 * are not realistic; this demonstrates indicator usage, not
 * a valid performance backtest.
 */

// fetch historical price bars from data provider
IReadOnlyList<Bar> bars = GetBarsFromFeed();

// calculate Stochastic RSI
IReadOnlyList<StochRsiResult> resultsList =
  bars.ToStochRsi(14, 14, 3);

// BacktestLedger.cs in the Backtest sample project tracks the position and gains
BacktestLedger ledger = new();

Console.WriteLine("   Date   Close  StRSI Signal  Cross  Net Gains");
Console.WriteLine("-------------------------------------------------------");

// roll through source values
for (int i = 1; i < bars.Count; i++)
{
  Bar q = bars[i];
  StochRsiResult e = resultsList[i];   // evaluation period
  StochRsiResult l = resultsList[i - 1]; // last (prior) period
  string cross = string.Empty;

  // check for LONG event
  // condition: Stoch RSI was <= 20 and Stoch RSI crosses over Signal
  if (l.StochRsi <= 20
   && l.StochRsi < l.Signal
   && e.StochRsi >= e.Signal
   && ledger.PositionQuantity != 1)
  {
    // emulates BTC + BTO
    ledger.SetPosition(1, q.Close);
    cross = "LONG";
  }

  // check for SHORT event
  // condition: Stoch RSI was >= 80 and Stoch RSI crosses under Signal
  else if (l.StochRsi >= 80
   && l.StochRsi > l.Signal
   && e.StochRsi <= e.Signal
   && ledger.PositionQuantity != -1)
  {
    // emulates STC + STO
    ledger.SetPosition(-1, q.Close);
    cross = "SHORT";
  }

  if (cross != string.Empty)
  {
    Console.WriteLine(
    $"{q.Timestamp,10:yyyy-MM-dd} " +
    $"{q.Close,10:c2}" +
    $"{e.StochRsi,7:N1}" +
    $"{e.Signal,7:N1}" +
    $"{cross,7}" +
    $"{ledger.NetGain(q.Close),13:c2}");
  }
}
```

### Console output

```console
   Date         Close  StRSI Signal  Cross    Net Gains
-------------------------------------------------------
1990-02-16    $332.72   89.4   96.0  SHORT        $0.00
1990-02-26    $328.67   70.2   27.2   LONG        $4.05
1990-03-02    $335.54  100.0  100.0  SHORT       $10.92
[...]
2022-02-03  $4,477.44   69.3   85.2  SHORT      $620.28
2022-02-22  $4,304.76    0.0    0.0   LONG      $792.96
2022-03-04  $4,328.87   75.8   88.7  SHORT      $817.07
```

## More info

- Tutorial: [Create a simple C# console app](https://docs.microsoft.com/en-us/visualstudio/get-started/csharp/tutorial-console)
- These files can also be found in the [/docs/examples](https://github.com/facioquo/stock-indicators-dotnet/tree/main/docs/examples) GitHub repo folder
