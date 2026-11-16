using System.Text.Json;
using System.Text.Json.Nodes;
using StoryboardDesigner.App.Models;
using StoryboardDesigner.App.Services;

namespace StoryboardDesigner.App.Tests;

public sealed class HeightInRoomConsolidationTests
{
    [Theory]
    [InlineData(true, 0, 0)]
    [InlineData(true, 6, 0)]
    [InlineData(false, 6, 6)]
    public void LegacyHeight_MigratesByPresenceAndIsRemovedFromSavedAndCleanExports(
        bool includeCanonical,
        int legacyHeight,
        int expectedHeight)
    {
        var tempRoot = Path.Combine(Path.GetTempPath(), "StoryboardDesigner.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempRoot);

        try
        {
            var service = new JsonExportService();
            var gameObject = new GameObject { Name = "Vent", ObjectHeightUnits = 1 };
            var room = new Room { Name = "Room", GameObjects = [gameObject] };
            var project = new ProjectModel
            {
                Name = "HeightMigration",
                Planets =
                [
                    new Planet
                    {
                        Name = "Planet",
                        Countries = [new Country { Name = "Country", Areas = [new Area { Name = "Area", Rooms = [room] }] }]
                    }
                ]
            };
            var projectPath = Path.Combine(tempRoot, "HeightMigration.sbe.json");
            service.SaveProjectModel(projectPath, project);

            var objectPath = Path.Combine(tempRoot, "GameObject", $"{gameObject.ObjectId:N}.object.json");
            var objectJson = JsonNode.Parse(File.ReadAllText(objectPath))!.AsObject();
            var appearance = objectJson["appearance"] as JsonObject ?? new JsonObject();
            if (includeCanonical)
            {
                appearance["heightInRoom"] = 0;
            }
            else
            {
                appearance.Remove("heightInRoom");
            }

            appearance["authoredBaseHeightInRoom"] = legacyHeight;
            objectJson["appearance"] = appearance;
            File.WriteAllText(objectPath, objectJson.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));

            var reopened = Assert.IsType<ProjectModel>(service.TryLoadProjectModel(projectPath));
            var loaded = reopened.Planets.Single().Countries.Single().Areas.Single().Rooms.Single().GameObjects.Single();
            Assert.Equal(expectedHeight, loaded.HeightInRoom);
            Assert.Equal(1, loaded.ObjectHeightUnits);

            service.SaveProjectModel(projectPath, reopened);
            using (var saved = JsonDocument.Parse(File.ReadAllText(objectPath)))
            {
                var savedAppearance = saved.RootElement.GetProperty("appearance");
                Assert.False(savedAppearance.TryGetProperty("authoredBaseHeightInRoom", out _));
                if (expectedHeight == 0)
                {
                    Assert.False(savedAppearance.TryGetProperty("heightInRoom", out _));
                }
                else
                {
                    Assert.Equal(expectedHeight, savedAppearance.GetProperty("heightInRoom").GetInt32());
                }
            }

            service.ExportCleanProjectV1(projectPath, reopened);
            var runtimeObjectPath = Path.Combine(tempRoot, "GameRuntimeJson", "GameObject", $"{gameObject.ObjectId:D}".ToUpperInvariant() + ".runtime.json");
            using var runtimeObject = JsonDocument.Parse(File.ReadAllText(runtimeObjectPath));
            Assert.DoesNotContain("authoredBaseHeightInRoom", runtimeObject.RootElement.GetRawText(), StringComparison.OrdinalIgnoreCase);
            if (expectedHeight == 0)
            {
                if (runtimeObject.RootElement.TryGetProperty("appearance", out var omittedAppearance)
                    && omittedAppearance.ValueKind == JsonValueKind.Object)
                {
                    Assert.Equal(0, omittedAppearance.TryGetProperty("heightInRoom", out var zeroHeight)
                        ? zeroHeight.GetInt32()
                        : 0);
                }
            }
            else
            {
                var runtimeAppearance = runtimeObject.RootElement.GetProperty("appearance");
                Assert.Equal(expectedHeight, runtimeAppearance.GetProperty("heightInRoom").GetInt32());
                Assert.Equal(1, runtimeAppearance.GetProperty("objectHeightUnits").GetInt32());
            }
        }
        finally
        {
            if (Directory.Exists(tempRoot))
            {
                Directory.Delete(tempRoot, recursive: true);
            }
        }
    }
}
