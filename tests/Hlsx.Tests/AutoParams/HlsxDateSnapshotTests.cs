using Hlsx.Language.AutoParams;
using Xunit;

namespace Hlsx.Language.Tests.AutoParams;

public sealed class HlsxDateSnapshotTests
{
    static readonly DateTime LeapDate = new(2024, 2, 29, 12, 30, 15, 500, DateTimeKind.Local);

    [Fact]
    public void FromLocal_CalculatesCalendarComponents()
    {
        HlsxDateSnapshot snapshot = HlsxDateSnapshot.FromLocal(LeapDate);

        Assert.Equal(2024u, snapshot.Year);
        Assert.Equal(2u, snapshot.Month);
        Assert.Equal(29u, snapshot.Day);
        Assert.Equal(4u, snapshot.DayOfWeek);
        Assert.Equal(60u, snapshot.DayOfYear);
        Assert.Equal(12u, snapshot.Hour);
        Assert.Equal(30u, snapshot.Minute);
        Assert.Equal(15u, snapshot.Second);
        Assert.Equal(500u, snapshot.Millisecond);
        Assert.Equal(29u, snapshot.DaysInMonth);
        Assert.Equal(1u, snapshot.IsLeapYear);
    }

    [Fact]
    public void FromLocal_CalculatesNormalizedProgressValues()
    {
        HlsxDateSnapshot snapshot = HlsxDateSnapshot.FromLocal(LeapDate);

        AssertClose(0.25833333f, snapshot.MinuteProgress);
        AssertClose(0.50430556f, snapshot.HourProgress);
        AssertClose(0.52101273f, snapshot.DayProgress);
        AssertClose(0.64585894f, snapshot.WeekProgress);
        AssertClose(0.98348320f, snapshot.MonthProgress);
        AssertClose(0.16262572f, snapshot.YearProgress);
    }

    [Fact]
    public void FrameSnapshot_UsesSuppliedLocalDateForDeterministicUpload()
    {
        HlsxFrameGlobalSnapshot frame = new() { LocalDateTime = LeapDate };
        HlsxGlobalValueSet values = new();

        frame.ApplyTo(values);

        AssertUInt(values, HlsxGlobalKeys.DateYear, 2024u);
        AssertUInt(values, HlsxGlobalKeys.DateMonth, 2u);
        AssertUInt(values, HlsxGlobalKeys.DateDay, 29u);
        AssertUInt(values, HlsxGlobalKeys.DateDaysInMonth, 29u);
        AssertUInt(values, HlsxGlobalKeys.DateIsLeapYear, 1u);
        AssertFloat(values, HlsxGlobalKeys.DateMinuteProgress, 0.25833333f);
        AssertFloat(values, HlsxGlobalKeys.DateHourProgress, 0.50430556f);
        AssertFloat(values, HlsxGlobalKeys.DateDayProgress, 0.52101273f);
        AssertFloat(values, HlsxGlobalKeys.DateWeekProgress, 0.64585894f);
        AssertFloat(values, HlsxGlobalKeys.DateMonthProgress, 0.98348320f);
        AssertFloat(values, HlsxGlobalKeys.DateYearProgress, 0.16262572f);
    }

    [Fact]
    public void NonLeapFebruary_ReportsTwentyEightDays()
    {
        HlsxDateSnapshot snapshot = HlsxDateSnapshot.FromLocal(new DateTime(2025, 2, 1, 0, 0, 0, DateTimeKind.Local));

        Assert.Equal(28u, snapshot.DaysInMonth);
        Assert.Equal(0u, snapshot.IsLeapYear);
        Assert.Equal(0f, snapshot.MonthProgress);
    }

    static void AssertClose(float expected, float actual) => Assert.InRange(actual, expected - 0.000001f, expected + 0.000001f);

    static void AssertFloat(HlsxGlobalValueSet values, HlsxGlobalKey<float> key, float expected)
    {
        Assert.True(values.TryGet(key, out float actual), $"Missing float '{key.StorageName}'.");
        AssertClose(expected, actual);
    }

    static void AssertUInt(HlsxGlobalValueSet values, HlsxGlobalKey<uint> key, uint expected)
    {
        Assert.True(values.TryGet(key, out uint actual), $"Missing uint '{key.StorageName}'.");
        Assert.Equal(expected, actual);
    }
}
