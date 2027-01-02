using Alpaca.Markets;
using FacioQuo.Stock.Indicators;

string symbol = "AAPL";

/************************************************************

 We're using Alpaca SDK for .NET to access their public APIs.

 This approach will vary widely depending on where you are
 getting your aggregate price bars (quote history).

 See https://github.com/facioquo/stock-indicators-dotnet/discussions/579
 for free or inexpensive market data providers and examples.

 The return type of IEnumerable<Bar> can also be List<Bar>
 or ICollection<Bar> or other IEnumerable compatible types.

 ************************************************************/

// get and validate keys, see README.md
string? configuredKey = Environment.GetEnvironmentVariable("ALPACA_KEY");
string? configuredSecret = Environment.GetEnvironmentVariable("ALPACA_SECRET");

if (string.IsNullOrWhiteSpace(configuredKey))
{
    throw new InvalidOperationException(
        "API key missing; set the ALPACA_KEY environment variable.");
}

if (string.IsNullOrWhiteSpace(configuredSecret))
{
    throw new InvalidOperationException(
        "API secret missing; set the ALPACA_SECRET environment variable.");
}

// connect to Alpaca REST API
SecretKey secretKey = new(configuredKey, configuredSecret);

IAlpacaDataClient client = Environments.Paper.GetAlpacaDataClient(secretKey);

// compose request
// (excludes last 15 minutes for free delayed quotes)
DateTime into = DateTime.UtcNow.Subtract(TimeSpan.FromMinutes(16));
DateTime from = into.Subtract(TimeSpan.FromDays(1000));

HistoricalBarsRequest request = new(symbol, from, into, BarTimeFrame.Day);

// fetch every page; wider ranges or minute bars can exceed Alpaca's page limit
List<Bar> bars = [];
string? pageToken = null;
do
{
    HistoricalBarsRequest pageRequest = pageToken is null
        ? request
        : request.WithPageToken(pageToken);
    IPage<Alpaca.Markets.IBar> page = await client.ListHistoricalBarsAsync(pageRequest);

    bars.AddRange(page.Items.Select(static bar => new Bar(
        Timestamp: bar.TimeUtc,
        Open: bar.Open,
        High: bar.High,
        Low: bar.Low,
        Close: bar.Close,
        Volume: bar.Volume)));
    pageToken = page.NextPageToken;
}
while (pageToken is not null);

bars = bars
    .OrderBy(static bar => bar.Timestamp)
    .ToList();

// calculate 10-period SMA
List<SmaResult> results = bars.ToSma(10).ToList();

if (results.Count == 0)
{
    throw new InvalidOperationException("No indicator results were returned.");
}

// show results
Console.WriteLine($"{symbol} Results ------- (last 10 of {results.Count}) --");

foreach (SmaResult r in results.TakeLast(10))
{
    // only showing last 10 records for brevity
    Console.WriteLine($"SMA on {r.Timestamp:u} was ${r.Sma:N3}");
}

// analyze results (compare to bar values)
Console.WriteLine();
Console.WriteLine($"{symbol} Analysis --------------------------");

/************************************************************
  Results are usually returned with the same number of
  elements as the provided bar; see individual indicator
  docs for more information.

  As such, converting to List means they can be indexed
  with the same ordinal position.
 ************************************************************/

for (int i = Math.Max(0, bars.Count - 25); i < bars.Count; i++)
{
    // only showing ~25 records for brevity

    Bar q = bars[i];
    SmaResult r = results[i];

    bool isBullish = (double)q.Close > r.Sma;

    Console.WriteLine($"SMA on {r.Timestamp:u} was ${r.Sma:N3}"
                    + $" and Bullishness is {isBullish}");
}
