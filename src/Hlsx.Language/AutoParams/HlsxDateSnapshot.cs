namespace Hlsx.Language.AutoParams;

public readonly struct HlsxDateSnapshot
{
    public uint Year { get; }
    public uint Month { get; }
    public uint Day { get; }
    public uint DayOfWeek { get; }
    public uint DayOfYear { get; }
    public uint Hour { get; }
    public uint Minute { get; }
    public uint Second { get; }
    public uint Millisecond { get; }
    public uint DaysInMonth { get; }
    public uint IsLeapYear { get; }
    public float MinuteProgress { get; }
    public float HourProgress { get; }
    public float DayProgress { get; }
    public float WeekProgress { get; }
    public float MonthProgress { get; }
    public float YearProgress { get; }

    HlsxDateSnapshot(uint year, uint month, uint day, uint dayOfWeek, uint dayOfYear, uint hour, uint minute, uint second, uint millisecond, uint daysInMonth, uint isLeapYear, float minuteProgress, float hourProgress, float dayProgress, float weekProgress, float monthProgress, float yearProgress)
    {
        Year = year;
        Month = month;
        Day = day;
        DayOfWeek = dayOfWeek;
        DayOfYear = dayOfYear;
        Hour = hour;
        Minute = minute;
        Second = second;
        Millisecond = millisecond;
        DaysInMonth = daysInMonth;
        IsLeapYear = isLeapYear;
        MinuteProgress = minuteProgress;
        HourProgress = hourProgress;
        DayProgress = dayProgress;
        WeekProgress = weekProgress;
        MonthProgress = monthProgress;
        YearProgress = yearProgress;
    }

    public static HlsxDateSnapshot Now() => FromLocal(DateTime.Now);

    public static HlsxDateSnapshot FromLocal(DateTime localDateTime)
    {
        if(localDateTime.Kind == DateTimeKind.Utc)
            localDateTime = localDateTime.ToLocalTime();

        bool isLeapYear = DateTime.IsLeapYear(localDateTime.Year);
        int daysInMonth = DateTime.DaysInMonth(localDateTime.Year, localDateTime.Month);
        int daysInYear = isLeapYear ? 366 : 365;
        float minuteProgress = (localDateTime.Second + localDateTime.Millisecond / 1000f) / 60f;
        float hourProgress = (localDateTime.Minute + minuteProgress) / 60f;
        float dayProgress = (localDateTime.Hour + hourProgress) / 24f;
        float weekProgress = ((int)localDateTime.DayOfWeek + dayProgress) / 7f;
        float monthProgress = (localDateTime.Day - 1 + dayProgress) / daysInMonth;
        float yearProgress = (localDateTime.DayOfYear - 1 + dayProgress) / daysInYear;

        return new HlsxDateSnapshot(
            (uint)localDateTime.Year,
            (uint)localDateTime.Month,
            (uint)localDateTime.Day,
            (uint)localDateTime.DayOfWeek,
            (uint)localDateTime.DayOfYear,
            (uint)localDateTime.Hour,
            (uint)localDateTime.Minute,
            (uint)localDateTime.Second,
            (uint)localDateTime.Millisecond,
            (uint)daysInMonth,
            isLeapYear ? 1u : 0u,
            minuteProgress,
            hourProgress,
            dayProgress,
            weekProgress,
            monthProgress,
            yearProgress);
    }

    public void ApplyTo(HlsxGlobalValueSet values)
    {
        if(values == null)
            return;

        values.Set(HlsxGlobalKeys.DateYear, Year);
        values.Set(HlsxGlobalKeys.DateMonth, Month);
        values.Set(HlsxGlobalKeys.DateDay, Day);
        values.Set(HlsxGlobalKeys.DateDayOfWeek, DayOfWeek);
        values.Set(HlsxGlobalKeys.DateDayOfYear, DayOfYear);
        values.Set(HlsxGlobalKeys.DateHour, Hour);
        values.Set(HlsxGlobalKeys.DateMinute, Minute);
        values.Set(HlsxGlobalKeys.DateSecond, Second);
        values.Set(HlsxGlobalKeys.DateMillisecond, Millisecond);
        values.Set(HlsxGlobalKeys.DateDaysInMonth, DaysInMonth);
        values.Set(HlsxGlobalKeys.DateIsLeapYear, IsLeapYear);
        values.Set(HlsxGlobalKeys.DateMinuteProgress, MinuteProgress);
        values.Set(HlsxGlobalKeys.DateHourProgress, HourProgress);
        values.Set(HlsxGlobalKeys.DateDayProgress, DayProgress);
        values.Set(HlsxGlobalKeys.DateWeekProgress, WeekProgress);
        values.Set(HlsxGlobalKeys.DateMonthProgress, MonthProgress);
        values.Set(HlsxGlobalKeys.DateYearProgress, YearProgress);
    }

    public object? GetValue(GlobalParamId id) => id switch
    {
        GlobalParamId.DateYear => Year,
        GlobalParamId.DateMonth => Month,
        GlobalParamId.DateDay => Day,
        GlobalParamId.DateDayOfWeek => DayOfWeek,
        GlobalParamId.DateDayOfYear => DayOfYear,
        GlobalParamId.DateHour => Hour,
        GlobalParamId.DateMinute => Minute,
        GlobalParamId.DateSecond => Second,
        GlobalParamId.DateMillisecond => Millisecond,
        GlobalParamId.DateDaysInMonth => DaysInMonth,
        GlobalParamId.DateIsLeapYear => IsLeapYear,
        GlobalParamId.DateMinuteProgress => MinuteProgress,
        GlobalParamId.DateHourProgress => HourProgress,
        GlobalParamId.DateDayProgress => DayProgress,
        GlobalParamId.DateWeekProgress => WeekProgress,
        GlobalParamId.DateMonthProgress => MonthProgress,
        GlobalParamId.DateYearProgress => YearProgress,
        _ => null
    };

    public static bool IsDateParam(GlobalParamId id) => id is
        GlobalParamId.DateYear or
        GlobalParamId.DateMonth or
        GlobalParamId.DateDay or
        GlobalParamId.DateDayOfWeek or
        GlobalParamId.DateDayOfYear or
        GlobalParamId.DateHour or
        GlobalParamId.DateMinute or
        GlobalParamId.DateSecond or
        GlobalParamId.DateMillisecond or
        GlobalParamId.DateDaysInMonth or
        GlobalParamId.DateIsLeapYear or
        GlobalParamId.DateMinuteProgress or
        GlobalParamId.DateHourProgress or
        GlobalParamId.DateDayProgress or
        GlobalParamId.DateWeekProgress or
        GlobalParamId.DateMonthProgress or
        GlobalParamId.DateYearProgress;
}
