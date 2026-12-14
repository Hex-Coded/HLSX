using Hlsx.Language.AutoParams;
using Xunit;

namespace Hlsx.Language.Tests.AutoParams;

public sealed class HlsxDateContractTests
{
    [Theory]
    [InlineData("Date.Year", GlobalParamId.DateYear, "uint")]
    [InlineData("Date.Month", GlobalParamId.DateMonth, "uint")]
    [InlineData("Date.Day", GlobalParamId.DateDay, "uint")]
    [InlineData("Date.DayOfWeek", GlobalParamId.DateDayOfWeek, "uint")]
    [InlineData("Date.DayOfYear", GlobalParamId.DateDayOfYear, "uint")]
    [InlineData("Date.Hour", GlobalParamId.DateHour, "uint")]
    [InlineData("Date.Minute", GlobalParamId.DateMinute, "uint")]
    [InlineData("Date.Second", GlobalParamId.DateSecond, "uint")]
    [InlineData("Date.Millisecond", GlobalParamId.DateMillisecond, "uint")]
    [InlineData("Date.DaysInMonth", GlobalParamId.DateDaysInMonth, "uint")]
    [InlineData("Date.IsLeapYear", GlobalParamId.DateIsLeapYear, "uint")]
    [InlineData("Date.MinuteProgress", GlobalParamId.DateMinuteProgress, "float")]
    [InlineData("Date.HourProgress", GlobalParamId.DateHourProgress, "float")]
    [InlineData("Date.DayProgress", GlobalParamId.DateDayProgress, "float")]
    [InlineData("Date.WeekProgress", GlobalParamId.DateWeekProgress, "float")]
    [InlineData("Date.MonthProgress", GlobalParamId.DateMonthProgress, "float")]
    [InlineData("Date.YearProgress", GlobalParamId.DateYearProgress, "float")]
    public void Registry_ExposesCanonicalDatePath(string path, GlobalParamId expectedId, string expectedType)
    {
        Assert.True(ShaderGlobalParamRegistry.TryGetShaderSpec(path, out GlobalParamSpec spec));
        Assert.Equal(expectedId, spec.Id);
        Assert.Equal(expectedType, spec.HlslType);
        Assert.True(spec.IsLive);
        Assert.Equal(GlobalParamId.None, ShaderGlobalParamRegistry.ResolveShaderPath(path.ToLowerInvariant()));
    }

    [Fact]
    public void DateFields_AreAppendedAfterLegacyGlobalLayout()
    {
        int oldTailOffset = ShaderGlobalParamRegistry.Layout.OffsetOf(ShaderGlobalParamRegistry.StorageName(GlobalParamId.GpuHeat));
        int firstDateOffset = ShaderGlobalParamRegistry.Layout.OffsetOf(ShaderGlobalParamRegistry.StorageName(GlobalParamId.DateYear));

        Assert.True(firstDateOffset > oldTailOffset);
    }

    [Fact]
    public void BackendTransform_RewritesDatePathsToStorageNames()
    {
        const string source = "float x = Date.DayProgress + Date.MonthProgress + Date.Year;";

        HlsxBackendSource result = HlsxBackendSourceTransform.ForFlatStorageBackend(source);

        Assert.Contains("_dateDayProgress", result.Source, StringComparison.Ordinal);
        Assert.Contains("_dateMonthProgress", result.Source, StringComparison.Ordinal);
        Assert.Contains("_dateYear", result.Source, StringComparison.Ordinal);
        Assert.True(result.Usage.ReferencesGlobal(GlobalParamId.DateDayProgress));
        Assert.True(result.Usage.ReferencesGlobal(GlobalParamId.DateMonthProgress));
        Assert.True(result.Usage.ReferencesGlobal(GlobalParamId.DateYear));
        Assert.True(result.RequiresContinuousRendering);
    }

    [Fact]
    public void DatePathPrefix_IsRecognizedAsEngineRoot()
    {
        Assert.True(HlsxEngineValuePaths.IsEngineValuePathPrefix("Date"));
        Assert.True(HlsxEngineValuePaths.IsEngineValuePath("Date.WeekProgress"));
    }
}
