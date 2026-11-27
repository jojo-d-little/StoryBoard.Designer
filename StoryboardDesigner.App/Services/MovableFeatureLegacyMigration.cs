using System.Text.Json;
using System.Text.Json.Nodes;

namespace StoryboardDesigner.App.Services;

/// <summary>
/// Raw-JSON pre-load migration for the Movable feature storage move
/// (Movable Feature Consistency M3/M6). Legacy files stored the feature as
/// <c>appearance.isMovable</c> / <c>appearance.isMovableDefaultValue</c>; current files store it
/// as top-level <c>isMovable</c> / <c>isMovableDefaultValue</c> like every other feature.
/// </summary>
/// <remarks>
/// The migration runs on the JSON text before DTO deserialization, so it does not depend on the
/// generated appearance DTO properties, which Contracts stage 06 removes. For every JSON object
/// whose <c>appearance</c> object carries either legacy field, the legacy fields are removed from
/// <c>appearance</c>. When the owning object has no top-level <c>isMovable</c>, the legacy values
/// are hoisted with the legacy semantics: a missing <c>appearance.isMovable</c> means
/// <see langword="false"/> and a missing <c>appearance.isMovableDefaultValue</c> means
/// <see langword="true"/>. When the top-level fields are present they win and the legacy copy is
/// dropped. The save path runs the same pass over its output, so the retired copies that the
/// generated appearance DTO still emits until stage 06 are never persisted.
/// </remarks>
internal static class MovableFeatureLegacyMigration
{
    private const string AppearancePropertyName = "appearance";
    private const string IsMovablePropertyName = "isMovable";
    private const string IsMovableDefaultValuePropertyName = "isMovableDefaultValue";

    /// <summary>
    /// Returns <paramref name="json"/> with every legacy appearance Movable value moved to the
    /// owning object's top level. The input is returned unchanged when nothing needs migrating.
    /// </summary>
    public static string Migrate(string json) => Migrate(json, out _);

    /// <summary>
    /// Returns <paramref name="json"/> with every legacy appearance Movable value moved to the
    /// owning object's top level, and reports how many objects were migrated.
    /// </summary>
    public static string Migrate(string json, out int migratedObjectCount) => Migrate(json, writeOptions: null, out migratedObjectCount);

    /// <summary>
    /// Same as <see cref="Migrate(string, out int)"/>, but re-serializes a migrated document with
    /// <paramref name="writeOptions"/> so a writer keeps its own encoder and indentation.
    /// </summary>
    public static string Migrate(string json, JsonSerializerOptions? writeOptions, out int migratedObjectCount)
    {
        migratedObjectCount = 0;
        if (string.IsNullOrWhiteSpace(json)
            || json.IndexOf("\"" + IsMovablePropertyName, StringComparison.OrdinalIgnoreCase) < 0
            || json.IndexOf("\"" + AppearancePropertyName + "\"", StringComparison.OrdinalIgnoreCase) < 0)
        {
            return json;
        }

        JsonNode? root;
        try
        {
            root = JsonNode.Parse(json);
        }
        catch (JsonException)
        {
            // Leave malformed JSON to the deserializer so its file-context error is reported.
            return json;
        }

        if (root is null)
        {
            return json;
        }

        var count = 0;
        Visit(root, ref count);
        migratedObjectCount = count;
        if (count == 0)
        {
            return json;
        }

        return root.ToJsonString(writeOptions ?? new JsonSerializerOptions { WriteIndented = json.Contains('\n') });
    }

    private static void Visit(JsonNode node, ref int count)
    {
        switch (node)
        {
            case JsonObject jsonObject:
                if (TryMigrateObject(jsonObject))
                {
                    count++;
                }

                foreach (var child in jsonObject.Select(static pair => pair.Value).ToList())
                {
                    if (child is not null)
                    {
                        Visit(child, ref count);
                    }
                }

                break;
            case JsonArray jsonArray:
                foreach (var child in jsonArray)
                {
                    if (child is not null)
                    {
                        Visit(child, ref count);
                    }
                }

                break;
        }
    }

    private static bool TryMigrateObject(JsonObject owner)
    {
        if (!TryGetProperty(owner, AppearancePropertyName, out _, out var appearanceNode)
            || appearanceNode is not JsonObject appearance)
        {
            return false;
        }

        var hasLegacyIsMovable = TryGetProperty(appearance, IsMovablePropertyName, out var legacyIsMovableName, out var legacyIsMovable);
        var hasLegacyDefault = TryGetProperty(appearance, IsMovableDefaultValuePropertyName, out var legacyDefaultName, out var legacyDefault);
        if (!hasLegacyIsMovable && !hasLegacyDefault)
        {
            return false;
        }

        var hasTopLevelIsMovable = TryGetProperty(owner, IsMovablePropertyName, out _, out _);
        var hasTopLevelDefault = TryGetProperty(owner, IsMovableDefaultValuePropertyName, out _, out _);
        if (!hasTopLevelIsMovable && !hasTopLevelDefault)
        {
            owner[IsMovablePropertyName] = ReadLegacyBoolean(legacyIsMovable, fallback: false);
            owner[IsMovableDefaultValuePropertyName] = ReadLegacyBoolean(legacyDefault, fallback: true);
        }

        if (hasLegacyIsMovable)
        {
            appearance.Remove(legacyIsMovableName);
        }

        if (hasLegacyDefault)
        {
            appearance.Remove(legacyDefaultName);
        }

        return true;
    }

    private static bool ReadLegacyBoolean(JsonNode? value, bool fallback)
    {
        if (value is JsonValue jsonValue)
        {
            if (jsonValue.TryGetValue<bool>(out var boolean))
            {
                return boolean;
            }

            if (jsonValue.TryGetValue<string>(out var text) && bool.TryParse(text, out var parsed))
            {
                return parsed;
            }
        }

        return fallback;
    }

    private static bool TryGetProperty(JsonObject jsonObject, string propertyName, out string actualName, out JsonNode? value)
    {
        foreach (var pair in jsonObject)
        {
            if (string.Equals(pair.Key, propertyName, StringComparison.OrdinalIgnoreCase))
            {
                actualName = pair.Key;
                value = pair.Value;
                return true;
            }
        }

        actualName = string.Empty;
        value = null;
        return false;
    }
}
