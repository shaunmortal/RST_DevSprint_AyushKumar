using System.Text.Json;
using System.Text.Json.Serialization;

namespace ExamSphere.Api.Configuration;

/// <summary>
/// Enums travel as their names ("TabHidden"), and a request may only use a name the enum defines. A value
/// without a name, such as 999, would otherwise be stored and break every page that reads it back.
/// </summary>
public static class EnumSetup
{
    /// <summary>JSON enums as single names.</summary>
    public static IMvcBuilder AddEnumsAsNames(this IMvcBuilder mvc) =>
        mvc.AddJsonOptions(options => ConfigureJson(options.JsonSerializerOptions));

    /// <summary>Enums are written and read as names; a number such as "eventType": 999 or a list is refused.</summary>
    public static void ConfigureJson(JsonSerializerOptions options) =>
        options.Converters.Add(new SingleEnumNameConverter());
}

/// <summary>
/// JsonStringEnumConverter without numbers and without lists. On its own it reads a list as its values OR-ed together:
/// "Cut, Paste" becomes Paste and "Cut, PaperTampered" becomes PhoneDetected, another event, so a list is refused
/// before it is read. Everything else, writing included, is left to the built-in converter.
/// </summary>
public sealed class SingleEnumNameConverter : JsonConverterFactory
{
    private readonly JsonStringEnumConverter names = new(allowIntegerValues: false);

    public override bool CanConvert(Type typeToConvert) => typeToConvert.IsEnum;

    public override JsonConverter CreateConverter(Type typeToConvert, JsonSerializerOptions options) =>
        (JsonConverter)
            Activator.CreateInstance(
                typeof(SingleName<>).MakeGenericType(typeToConvert),
                names.CreateConverter(typeToConvert, options)
            )!;

    private sealed class SingleName<T>(JsonConverter<T> inner) : JsonConverter<T>
        where T : struct, Enum
    {
        public override T Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            RefuseList(ref reader);
            return inner.Read(ref reader, typeToConvert, options);
        }

        public override T ReadAsPropertyName(
            ref Utf8JsonReader reader,
            Type typeToConvert,
            JsonSerializerOptions options
        )
        {
            RefuseList(ref reader);
            return inner.ReadAsPropertyName(ref reader, typeToConvert, options);
        }

        public override void Write(Utf8JsonWriter writer, T value, JsonSerializerOptions options) =>
            inner.Write(writer, value, options);

        public override void WriteAsPropertyName(Utf8JsonWriter writer, T value, JsonSerializerOptions options) =>
            inner.WriteAsPropertyName(writer, value, options);

        private static void RefuseList(ref Utf8JsonReader reader)
        {
            var isText = reader.TokenType is JsonTokenType.String or JsonTokenType.PropertyName;
            if (isText && reader.GetString()!.Contains(','))
            {
                throw new JsonException($"Send one {typeof(T).Name} name, not a list.");
            }
        }
    }
}
