using Cirrova.Infrastructure.Data;

namespace Cirrova.Infrastructure.Tests;

public class UtcDateTimeConverterTests
{
    private static readonly UtcDateTimeConverter Converter = new();

    [Fact]
    public void Unspecified_is_treated_as_utc()
    {
        var value = new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Unspecified);

        var stored = (DateTime)Converter.ConvertToProvider(value)!;

        Assert.Equal(DateTimeKind.Utc, stored.Kind);
        Assert.Equal(value.Ticks, stored.Ticks);
    }

    [Fact]
    public void Local_is_converted_to_utc()
    {
        var local = new DateTime(2026, 6, 1, 12, 0, 0, DateTimeKind.Local);

        var stored = (DateTime)Converter.ConvertToProvider(local)!;

        Assert.Equal(DateTimeKind.Utc, stored.Kind);
        Assert.Equal(local.ToUniversalTime(), stored);
    }

    [Fact]
    public void Values_read_back_are_utc()
    {
        var read = (DateTime)Converter.ConvertFromProvider(new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Unspecified))!;

        Assert.Equal(DateTimeKind.Utc, read.Kind);
    }
}
