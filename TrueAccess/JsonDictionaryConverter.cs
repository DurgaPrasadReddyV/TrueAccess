using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace TrueAccess;

/// <summary>
/// Serializes the schema-on-read Properties bag to/from a single JSON column.
/// This works with any relational provider out of the box. On Postgres, pair
/// it with HasColumnType("jsonb") in the entity configuration to get native
/// JSON indexing/operators instead of an opaque text blob.
/// </summary>
public class JsonDictionaryConverter : ValueConverter<Dictionary<string, object?>, string>
{
    private static readonly JsonSerializerOptions Options = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public JsonDictionaryConverter() : base(
        dict => Serialize(dict),
        json => Deserialize(json))
    {
    }

    private static string Serialize(Dictionary<string, object?> dict) =>
        JsonSerializer.Serialize(dict, Options);

    private static Dictionary<string, object?> Deserialize(string json) =>
        string.IsNullOrWhiteSpace(json)
            ? new Dictionary<string, object?>()
            : JsonSerializer.Deserialize<Dictionary<string, object?>>(json, Options) ?? new();
}
