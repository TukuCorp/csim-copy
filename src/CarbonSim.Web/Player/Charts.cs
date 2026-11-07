using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using CarbonSim.Web.Components.Shared;
using CarbonSim.Web.Resources;
using Microsoft.Extensions.Localization;

namespace CarbonSim.Web.Player;

/// <summary>
/// Builds the ECharts option for each chart the player screens show. Options are plain JSON built
/// from these records, so a chart never reaches into the engine and the option is easy to assert on.
/// </summary>
public static class Charts
{
    private const string Blue = "#3f7fbf";
    private const string Green = "#2f6f4f";
    private const string Red = "#c0392b";
    private const string Amber = "#d68910";

    /// <summary>
    /// One colour per product on the price chart, so a legend swatch identifies its series. The
    /// floor line keeps the amber.
    /// </summary>
    private static readonly string[] ProductColours = ["#2f6fbf", "#2f6f4f", "#6c4bb6", "#c0392b"];

    /// <summary>Distinct line styles for the close of each product, for readers who cannot tell the colours apart.</summary>
    private static readonly string[] CloseStyles = ["solid", "dashed", "dotted"];

    private static readonly JsonSerializerOptions Options = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    /// <summary>
    /// The marginal abatement cost curve: every open project as a bar as wide as the tonnes it
    /// would abate and as tall as it costs per tonne, cheapest first, with the gap the company
    /// still has to cover drawn across the chart. The width is the point of the curve - a project
    /// that abates fifteen times as much is fifteen times as wide - so each project is its own
    /// one-bar series, which is what ECharts needs to give a bar a width of its own.
    /// </summary>
    public static string Macc(
        IReadOnlyList<AbatementOpportunityView> opportunities,
        decimal shortfall,
        IStringLocalizer<SharedStrings> strings)
    {
        ArgumentNullException.ThrowIfNull(opportunities);
        ArgumentNullException.ThrowIfNull(strings);

        string shortfallLabel = strings["Shortfall"];

        List<AbatementOpportunityView> open = [.. opportunities.Where(opportunity => !opportunity.Implemented)];
        List<AbatementOpportunityView> ordered =
        [
            .. (open.Count > 0 ? open : opportunities).OrderBy(opportunity => opportunity.CostPerTonne),
        ];

        decimal widest = ordered.Count == 0 ? 0m : ordered.Max(opportunity => opportunity.AnnualReduction);
        decimal total = ordered.Sum(opportunity => opportunity.AnnualReduction);
        List<object> series = [];
        decimal start = 0m;

        foreach (AbatementOpportunityView option in ordered)
        {
            // The widest project gets 120px and the rest share that scale, so the widths keep their
            // proportion whatever the chart is drawn at.
            int width = widest <= 0m
                ? 8
                : Math.Max(3, (int)Math.Round((double)(option.AnnualReduction / widest) * 120d));
            decimal middle = start + (option.AnnualReduction / 2m);

            series.Add(new
            {
                name = strings["MaccBar_X", option.Code, option.Name, Display.Tonnes(option.AnnualReduction), option.CostPerTonne.ToString("N0", CultureInfo.CurrentCulture)].Value,
                type = "bar",
                barWidth = width,
                data = new object[] { new { value = new[] { middle, option.CostPerTonne } } },
                itemStyle = new { color = option.CostPerTonne <= 0m ? Blue : Green },
            });

            start += option.AnnualReduction;
        }

        // The company's own gap is the line to read the curve against: everything to its left is
        // the cheapest way to close it. It rides on a series of its own with nothing in it, so the
        // projects stay plain one-bar series.
        series.Add(new
        {
            name = shortfallLabel,
            type = "line",
            data = Array.Empty<decimal>(),
            silent = true,
            symbol = "none",
            markLine = new
            {
                symbol = "none",
                silent = true,
                lineStyle = new { type = "dashed", color = Red },
                label = new { formatter = $"{shortfallLabel} {{c}}", position = "insideEndTop" },
                data = new object[] { new { xAxis = shortfall } },
            },
        });

        return JsonSerializer.Serialize(
            new
            {
                // Room at the top for the axis title: on a phone the plot would otherwise start on it.
                grid = new { left = 68, right = 24, top = 44, bottom = 44 },
                // Each project carries what it abates in its own name, so the tooltip has nothing to
                // look up: the axis reads in tonnes and the bar says which project it is.
                tooltip = new { trigger = "item", formatter = "{a}" },
                xAxis = new
                {
                    type = "value",
                    name = strings["Tonnes"].Value,
                    min = 0,
                    max = Math.Max(total, shortfall),
                    axisLabel = new { fontSize = 10 },
                },
                yAxis = new { type = "value", name = strings["PerTonne"].Value, scale = true },
                series,
            },
            Options);
    }

    /// <summary>
    /// The historical average carbon price: one line per channel across the years, a gap where a
    /// year had no trade in that channel rather than a fall to zero.
    /// </summary>
    public static string YearlyAveragePrices(
        IReadOnlyList<string> years,
        IReadOnlyList<(string Name, IReadOnlyList<decimal?> Prices)> series)
    {
        ArgumentNullException.ThrowIfNull(years);
        ArgumentNullException.ThrowIfNull(series);

        return JsonSerializer.Serialize(
            new
            {
                grid = new { left = 56, right = 24, top = 34, bottom = 28 },
                tooltip = new { trigger = "axis" },
                legend = new { data = series.Select(line => line.Name).ToArray(), top = 0, textStyle = new { fontSize = 11 } },
                xAxis = new { type = "category", data = years },
                yAxis = new { type = "value", scale = true },
                series = series.Select((line, index) => (object)new
                {
                    name = line.Name,
                    type = "line",
                    connectNulls = false,
                    data = line.Prices,
                    itemStyle = new { color = ProductColours[index % ProductColours.Length] },
                    lineStyle = new { type = CloseStyles[index % CloseStyles.Length] },
                }).ToArray(),
            },
            Options);
    }

    /// <summary>Operating profit with and without the abatement the company has committed to.</summary>
    public static string NetProfit(decimal normalOperatingProfit, decimal withAbatement, string normalLabel, string abatementLabel)
    {
        return JsonSerializer.Serialize(
            new
            {
                grid = new { left = 168, right = 24, top = 16, bottom = 28 },
                tooltip = new { trigger = "axis", axisPointer = new { type = "shadow" } },
                xAxis = new { type = "value", axisLabel = new { show = false }, splitLine = new { show = false } },
                yAxis = new
                {
                    type = "category",
                    data = new[] { abatementLabel, normalLabel },
                    axisLabel = new { fontSize = 10, width = 150, overflow = "break" },
                },
                series = new object[]
                {
                    new
                    {
                        type = "bar",
                        data = new[] { withAbatement, normalOperatingProfit },
                        itemStyle = new { color = Blue },
                        barMaxWidth = 28,
                    },
                },
            },
            Options);
    }

    /// <summary>The company's cost per tonne to date beside the average of the board.</summary>
    public static string Comparison(decimal mine, decimal average, string mineLabel, string averageLabel)
    {
        return JsonSerializer.Serialize(
            new
            {
                grid = new { left = 168, right = 24, top = 16, bottom = 28 },
                tooltip = new { trigger = "axis", axisPointer = new { type = "shadow" } },
                xAxis = new { type = "value", axisLabel = new { show = false }, splitLine = new { show = false } },
                yAxis = new
                {
                    type = "category",
                    data = new[] { averageLabel, mineLabel },
                    axisLabel = new { fontSize = 10, width = 150, overflow = "break" },
                },
                series = new object[]
                {
                    new
                    {
                        type = "bar",
                        data = new object[]
                        {
                            new { value = average, itemStyle = new { color = Amber } },
                            new { value = mine, itemStyle = new { color = Blue } },
                        },
                        barMaxWidth = 28,
                    },
                },
            },
            Options);
    }

    /// <summary>
    /// The company carbon intensity against its sector benchmark: the needle is what the company
    /// emits per unit of output, and the marked line is the target it must stay under.
    /// </summary>
    public static string IntensityGauge(decimal actual, decimal target, string actualLabel, string targetLabel)
    {
        decimal max = Math.Max(Math.Max(actual, target) * 1.2m, 0.000001m);

        return JsonSerializer.Serialize(
            new
            {
                tooltip = new { formatter = "{a}: {c}" },
                series = new object[]
                {
                    new
                    {
                        name = actualLabel,
                        type = "gauge",
                        min = 0,
                        max,
                        detail = new { formatter = "{value}" },
                        data = new object[] { new { value = actual, name = actualLabel } },
                        markLine = new
                        {
                            symbol = "none",
                            lineStyle = new { type = "dashed", color = Red },
                            label = new { formatter = targetLabel, position = "insideEndTop" },
                            data = new object[] { new { yAxis = target } },
                        },
                    },
                },
            },
            Options);
    }

    /// <summary>What the company holds against the year, and the gap it still has to cover.</summary>
    public static string LongShort(PositionView position, string company, string heldLabel, string shortLabel)
    {
        ArgumentNullException.ThrowIfNull(position);

        decimal shortfall = position.Shortfall > 0m ? position.Shortfall : 0m;

        return JsonSerializer.Serialize(
            new
            {
                grid = new { left = 16, right = 24, top = 34, bottom = 28 },
                tooltip = new { trigger = "axis", axisPointer = new { type = "shadow" } },
                legend = new { data = new[] { heldLabel, shortLabel }, top = 0, textStyle = new { fontSize = 11 } },
                xAxis = new { type = "value", axisLabel = new { show = false }, splitLine = new { show = false } },
                yAxis = new { type = "category", data = new[] { company }, axisLabel = new { show = false } },
                series = new object[]
                {
                    new
                    {
                        name = heldLabel,
                        type = "bar",
                        stack = "position",
                        data = new[] { position.Held },
                        itemStyle = new { color = Blue },
                    },
                    new
                    {
                        name = shortLabel,
                        type = "bar",
                        stack = "position",
                        data = new[] { shortfall },
                        itemStyle = new { color = Red },
                    },
                },
            },
            Options);
    }

    /// <summary>
    /// Per-product price history: one candle per virtual month that saw a trade, drawn from that
    /// month's first, highest, lowest and last traded price, with the month's close as a line, so
    /// the price path inside a year can be read as it is in the original.
    /// </summary>
    public static string Prices(IReadOnlyList<ProductBookView> books, int years, decimal floor, IStringLocalizer<SharedStrings> strings)
    {
        ArgumentNullException.ThrowIfNull(books);
        ArgumentNullException.ThrowIfNull(strings);

        string floorLabel = strings["AuctionFloorPrice"];

        DateTimeFormatInfo calendar = CultureInfo.CurrentCulture.DateTimeFormat;
        (int Year, int Month)[] periods =
        [
            .. Enumerable.Range(1, years).SelectMany(year => Enumerable.Range(1, 12).Select(month => (year, month))),
        ];
        // The year is named at its first month only, so the axis reads "Year 2 Jan, Feb, Mar ...".
        string[] axis =
        [
            .. periods.Select(period => period.Month == 1
                ? $"{strings["Year_X", period.Year]} {calendar.GetAbbreviatedMonthName(1)}"
                : calendar.GetAbbreviatedMonthName(period.Month)),
        ];
        List<object> series = [];
        List<string> legend = [];

        for (int index = 0; index < books.Count; index++)
        {
            ProductBookView book = books[index];
            string colour = ProductColours[index % ProductColours.Length];
            // A bearish candle is the product's own colour at half weight, so the series is still
            // identifiable when the market is falling.
            string faded = colour + "80";
            Dictionary<(int Year, int Month), PeriodPriceView> byPeriod = book.Prices.ToDictionary(price => (price.Year, price.Month));
            // ECharts wants "-" for a month a product did not trade in; a bare null makes its
            // candlestick layout read through a missing point and throw.
            List<object> candles = [];
            List<object> closes = [];

            foreach ((int Year, int Month) period in periods)
            {
                if (byPeriod.TryGetValue(period, out PeriodPriceView? price))
                {
                    candles.Add(new decimal?[] { price.Open, price.Close, price.Low, price.High });
                    closes.Add(price.Close);
                }
                else
                {
                    candles.Add("-");
                    closes.Add("-");
                }
            }

            string label = Display.Product(book.Product, strings);

            legend.Add(label);

            series.Add(new
            {
                name = label,
                type = "candlestick",
                data = candles,
                itemStyle = new
                {
                    color = colour,
                    color0 = faded,
                    borderColor = colour,
                    borderColor0 = faded,
                },
            });

            series.Add(new
            {
                name = strings["ProductClose_X", label].Value,
                type = "line",
                data = closes,
                symbol = "none",
                connectNulls = true,
                lineStyle = new
                {
                    width = 1,
                    type = CloseStyles[index % CloseStyles.Length],
                    color = colour,
                },
            });
        }

        // Every book's volatility band is anchored on the auction floor, so the floor is drawn even
        // while nothing has traded: it is what the first order of the year will be priced against.
        series.Add(new
        {
            name = floorLabel,
            type = "line",
            data = Enumerable.Repeat<decimal?>(floor, periods.Length).ToArray(),
            symbol = "none",
            lineStyle = new { width = 1, type = "dashed", color = Amber },
        });

        return JsonSerializer.Serialize(
            new
            {
                // Room for the legend to sit above the plot: on a phone it wraps onto a second line
                // and would otherwise land on the axis title and the top gridline.
                grid = new { left = 56, right = 16, top = 60, bottom = 40 },
                tooltip = new { trigger = "axis", axisPointer = new { type = "cross" } },
                legend = new { data = legend.ToArray(), top = 0, type = "scroll", textStyle = new { fontSize = 11 } },
                xAxis = new { type = "category", data = axis },
                yAxis = new { type = "value", scale = true, name = strings["PerTonne"].Value },
                series = series,
            },
            Options);
    }

}
