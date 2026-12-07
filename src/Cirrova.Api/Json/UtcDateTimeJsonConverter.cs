using System.Text.Json;
using System.Text.Json.Serialization;

namespace Cirrova.Api.Json;

/// <summary>
/// Ensures all DateTime values are serialised with a UTC 'Z' suffix.
/// EF Core returns DateTime columns from SQL Server with Kind = Unspecified,
/// which System.Text.Json serialises without any timezone designator, causing
/// JavaScript to misinterpret the value as local time.
/// </summary>
public sealed class UtcDateTimeJsonConverter : JsonConverter<DateTime>
{
    public override DateTime Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        => DateTime.SpecifyKind(reader.GetDateTime(), DateTimeKind.Utc);

    public override void Write(Utf8JsonWriter writer, DateTime value, JsonSerializerOptions options)
        => writer.WriteStringValue(DateTime.SpecifyKind(value, DateTimeKind.Utc));
}
