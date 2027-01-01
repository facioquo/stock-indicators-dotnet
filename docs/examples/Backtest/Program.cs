using System.Text.Json;
using FacioQuo.Stock.Indicators;
using StockIndicators.Examples.Backtest;

// See ConsoleApp first.  This is more advanced.

/************************************************************

 This is an educational example of a basic 20-year
 Stochastic RSI backtest-style analysis. It buys one share
 when %K is below 20 and crosses over %D, and reverses to
 short when %K is above 80 and crosses below %D.

 It assumes a fill at the same bar close used to calculate
 the signal and ignores fees and slippage. Those assumptions
 are not realistic; this demonstrates indicator usage, not
 a valid performance backtest.

 ************************************************************/

// Fetch historical price bars from data provider.
// We're mocking with a simple JSON file import
string json = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "quotes.data.json"));

IReadOnlyCollection<Bar> importedBars = JsonSerializer
    .Deserialize<IReadOnlyCollection<Bar>>(json)
    ?? throw new InvalidDataException("The price-bar file does not contain a JSON collection.");

IReadOnlyList<Bar> bars = importedBars
    .ToSortedList();

// Calculate Stochastic RSI
List<StochRsiResult> resultsList =
    bars.ToStochRsi(14, 14, 3)
        .ToList();

// initialize
BacktestLedger ledger = new();

Console.WriteLine("   Date         Close  StRSI Signal  Cross    Net Gains");
Console.WriteLine("-------------------------------------------------------");

// roll through source values
for (int i = 1; i < bars.Count; i++)
{
    Bar b = bars[i];

    StochRsiResult e = resultsList[i]; // evaluation period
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
        ledger.SetPosition(1, b.Close);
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
        ledger.SetPosition(-1, b.Close);
        cross = "SHORT";
    }

    if (cross != string.Empty)
    {
        Console.WriteLine(
            $"{b.Timestamp,10:yyyy-MM-dd} " +
            $"{b.Close,10:c2}" +
            $"{e.StochRsi,7:N1}" +
            $"{e.Signal,7:N1}" +
            $"{cross,7}" +
            $"{ledger.NetGain(b.Close),13:c2}");
    }
}
