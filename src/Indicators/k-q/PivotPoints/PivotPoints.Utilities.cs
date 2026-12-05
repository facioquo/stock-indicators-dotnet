using System.Globalization;

namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Provides utility methods for pivot points calculations.
/// </summary>
public static partial class PivotPoints
{
    private static readonly CultureInfo invariantCulture
        = CultureInfo.InvariantCulture;

    private static readonly Calendar calendar
        = invariantCulture.Calendar;

    private static readonly CalendarWeekRule calendarWeekRule
        = invariantCulture.DateTimeFormat.CalendarWeekRule;

    private static readonly DayOfWeek firstDayOfWeek
        = invariantCulture.DateTimeFormat.FirstDayOfWeek;

    /// <summary>
    /// Builds a result from a window's levels.
    /// </summary>
    /// <param name="timestamp">Timestamp of the result.</param>
    /// <param name="wp">Pivot levels, or null when none apply yet.</param>
    /// <returns>The pivot points result.</returns>
    internal static PivotPointsResult ToResult(DateTime timestamp, WindowPoint? wp)
        => wp is null
        ? new PivotPointsResult { Timestamp = timestamp }
        : new PivotPointsResult {
            Timestamp = timestamp,
            PP = wp.PP,
            S1 = wp.S1,
            S2 = wp.S2,
            S3 = wp.S3,
            S4 = wp.S4,
            R1 = wp.R1,
            R2 = wp.R2,
            R3 = wp.R3,
            R4 = wp.R4
        };
}
