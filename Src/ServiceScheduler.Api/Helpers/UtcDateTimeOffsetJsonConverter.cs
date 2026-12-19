using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ServiceScheduler.Api.Helpers;

/// <summary>Reads a time only when it says which offset it is in, and always writes UTC with a <c>Z</c>.
/// Without this, a time sent with no offset would silently be read in the server's own time zone.</summary>
public sealed class UtcDateTimeOffsetJsonConverter : JsonConverter<DateTimeOffset>
{
    private const string WriteFormat = "yyyy-MM-dd'T'HH:mm:ss.FFFFFFF'Z'";

    public override DateTimeOffset Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.String
            && reader.GetString() is { } text
            && HasOffset(text)
            && reader.TryGetDateTimeOffset(out var value))
        {
            return value;
        }

        throw new JsonException(
            "The time must be ISO 8601 with a UTC offset, for example 2027-01-11T09:00:00Z or 2027-01-11T16:00:00+07:00.");
    }

    public override void Write(Utf8JsonWriter writer, DateTimeOffset value, JsonSerializerOptions options)
        => writer.WriteStringValue(value.UtcDateTime.ToString(WriteFormat, CultureInfo.InvariantCulture));

    /// <summary>True when the text ends in <c>Z</c> or in <c>+hh:mm</c> / <c>-hh:mm</c> after the time part.</summary>
    private static bool HasOffset(string text)
    {
        if (text.EndsWith('Z') || text.EndsWith('z'))
            return true;

        var timeStart = text.IndexOf('T');
        if (timeStart < 0 || text.Length < 6)
            return false;

        var sign = text[^6];

        return text.Length - 6 > timeStart && sign is '+' or '-' && text[^3] == ':';
    }
}
