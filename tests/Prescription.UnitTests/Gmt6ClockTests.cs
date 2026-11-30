using Prescription.Domain.Common;
using Xunit;

namespace Prescription.UnitTests;

public sealed class Gmt6ClockTests
{
    [Theory]
    [InlineData("2026-11-22T10:00:00-06:00", 16)]
    [InlineData("2026-11-22T23:30:00-06:00", 5)]
    public void TryParseStrictGmt6_AcceptsValidOffset_AndNormalizesToUtc(string input, int expectedUtcHour)
    {
        var ok = Gmt6Clock.TryParseStrictGmt6(input, out var utc);

        Assert.True(ok);
        Assert.Equal(TimeSpan.Zero, utc.Offset);
        Assert.Equal(expectedUtcHour, utc.Hour);
    }

    [Theory]
    [InlineData("2026-11-22T10:00:00Z")]
    [InlineData("2026-11-22T10:00:00-05:00")]
    [InlineData("2026-11-22")]
    [InlineData("")]
    public void TryParseStrictGmt6_RejectsNonGmt6(string input)
    {
        Assert.False(Gmt6Clock.TryParseStrictGmt6(input, out _));
    }

    [Fact]
    public void ToUtcDayBounds_MapsFullGmt6DayToUtcHalfOpenRange()
    {
        var day = new DateOnly(2026, 11, 14);
        var (startUtc, endExclusiveUtc) = Gmt6Clock.ToUtcDayBounds(day, day);

        Assert.Equal(DateTimeOffset.Parse("2026-11-14T06:00:00Z"), startUtc);
        Assert.Equal(DateTimeOffset.Parse("2026-11-15T06:00:00Z"), endExclusiveUtc);
        Assert.Equal("2026-11-14T00:00:00-06:00", Gmt6Clock.FormatIsoGmt6(startUtc));
    }
}
