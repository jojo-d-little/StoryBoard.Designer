using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using StoryboardDesigner.App.Models;
using StoryboardDesigner.App.Services;
using StoryboardDesigner.App.Validation.Rules.Objects;
using StoryboardDesigner.App.ViewModels;
using StoryboardDesigner.App.Views;

namespace StoryboardDesigner.App.Tests;

/// <summary>
/// Movable Feature Consistency stage 04: top-level storage with legacy load (M3/M6), one
/// Movable control (M4), the player warning (M5) and the batch re-save tool (M7).
/// </summary>
public sealed class MovableFeatureConsistencyTests
{
    // ---- M6 raw-JSON migration -------------------------------------------------------------

    [Theory]
    [InlineData("""{"appearance":{"spatialType":"SolidObject"}}""", false, true)]                                          // unticked (legacy writer omitted false)
    [InlineData("""{"appearance":{"isMovable":true,"isMovableDefaultValue":true}}""", true, true)]                           // ticked, default true
    [InlineData("""{"appearance":{"isMovable":true,"isMovableDefaultValue":false}}""", true, false)]                         // ticked, default false
    [InlineData("""{"appearance":{"isMovable":true}}""", true, true)]                                                        // ticked, default absent
    [InlineData("""{"appearance":{"isMovableDefaultValue":true}}""", false, true)]                                           // unticked, default written
    public void Migrate_HoistsLegacyAppearanceValuesWithLegacySemantics(string json, bool expectedMovable, bool expectedDefault)
    {
        var migrated = JsonNode.Parse(MovableFeatureLegacyMigration.Migrate(json))!.AsObject();
        var appearance = migrated["appearance"]!.AsObject();

        Assert.False(appearance.ContainsKey("isMovable"));
        Assert.False(appearance.ContainsKey("isMovableDefaultValue"));
        if (json.Contains("\"isMovable", StringComparison.Ordinal))
        {
            Assert.Equal(expectedMovable, migrated["isMovable"]!.GetValue<bool>());
            Assert.Equal(expectedDefault, migrated["isMovableDefaultValue"]!.GetValue<bool>());
        }
        else
        {
            // No legacy value at all: nothing to migrate, the new fields stay absent (= false).
            Assert.False(migrated.ContainsKey("isMovable"));
        }
    }

    [Fact]
    public void Migrate_TopLevelFieldsWinAndLegacyCopyIsDropped()
    {
        const string json = """{"isMovable":false,"isMovableDefaultValue":false,"appearance":{"isMovable":true,"isMovableDefaultValue":true}}""";
        var migrated = JsonNode.Parse(MovableFeatureLegacyMigration.Migrate(json, out var count))!.AsObject();

        Assert.Equal(1, count);
        Assert.False(migrated["isMovable"]!.GetValue<bool>());
        Assert.False(migrated["isMovableDefaultValue"]!.GetValue<bool>());
        Assert.False(migrated["appearance"]!.AsObject().ContainsKey("isMovable"));
    }

    [Fact]
    public void Migrate_VisitsNestedObjectsAndLeavesUnrelatedJsonUntouched()
    {
        const string nested = """{"gameObjects":[{"name":"A","appearance":{"isMovable":true},"containedObjects":[{"name":"B","appearance":{"isMovable":true,"isMovableDefaultValue":false}}]}]}""";
        var migrated = JsonNode.Parse(MovableFeatureLegacyMigration.Migrate(nested, out var count))!;
        Assert.Equal(2, count);
        Assert.True(migrated["gameObjects"]![0]!["isMovable"]!.GetValue<bool>());
        Assert.False(migrated["gameObjects"]![0]!["containedObjects"]![0]!["isMovableDefaultValue"]!.GetValue<bool>());

        const string unrelated = """{"gameProperties":[{"name":"isMovable","defaultValue":"true"}],"appearance":{"spatialType":"SolidObject"}}""";
        Assert.Same(unrelated, MovableFeatureLegacyMigration.Migrate(unrelated));
    }

    // ---- M3 storage round trip -------------------------------------------------------------

    [Fact]
    public void SaveReopenExport_WritesOnlyTopLevelFieldsAndRuntimeGamePropertyFollowsTheTick()
    {
        using var temp = new TempFolder();
        var service = new JsonExportService();
        var tickedTrue = new GameObject { Name = "TickedTrue", IsMovable = true, IsMovableDefaultValue = true, StackGroup = 2 };
        var tickedFalse = new GameObject { Name = "TickedFalse", IsMovable = true, IsMovableDefaultValue = false };
        var unticked = new GameObject { Name = "Unticked" };
        var project = new ProjectModel { Name = "MovableStorage", GameObjects = [tickedTrue, tickedFalse, unticked] };
        var projectPath = Path.Combine(temp.Path, "MovableStorage.sbe.json");

        service.SaveProjectModel(projectPath, project);
        AssertNoLegacyAppearanceFields(temp.Path);
        var tickedFalseJson = ReadObjectFile(temp.Path, tickedFalse.ObjectId);
        Assert.True(tickedFalseJson["isMovable"]!.GetValue<bool>());
        Assert.False(tickedFalseJson.TryGetPropertyValue("isMovableDefaultValue", out var storedDefault) && storedDefault!.GetValue<bool>());

        var reopened = service.TryLoadProjectModel(projectPath)!;
        var byName = reopened.GameObjects.ToDictionary(static obj => obj.Name);
        Assert.True(byName["TickedTrue"].IsMovable);
        Assert.True(byName["TickedTrue"].IsMovableDefaultValue);
        Assert.True(byName["TickedFalse"].IsMovable);
        Assert.False(byName["TickedFalse"].IsMovableDefaultValue);
        Assert.False(byName["Unticked"].IsMovable);
        Assert.False(byName["Unticked"].IsMovableDefaultValue);

        service.ExportCleanProjectV1(projectPath, reopened);
        Assert.Equal("true", ReadRuntimeIsMovable(temp.Path, tickedTrue.ObjectId));
        Assert.Equal("false", ReadRuntimeIsMovable(temp.Path, tickedFalse.ObjectId));
        Assert.Null(ReadRuntimeIsMovable(temp.Path, unticked.ObjectId));
        AssertNoLegacyAppearanceFields(Path.Combine(temp.Path, "GameRuntimeJson"));
    }

    [Theory]
    [InlineData(null, null, false, false)]       // unticked: no legacy fields written
    [InlineData(true, true, true, true)]         // ticked, default true
    [InlineData(true, false, true, false)]       // ticked, default false
    [InlineData(true, null, true, true)]         // ticked, default absent -> legacy true
    public void LegacyAppearanceOnlyFile_OpensWithSameStateAndSavesTopLevelFields(
        bool? legacyMovable, bool? legacyDefault, bool expectedMovable, bool expectedDefault)
    {
        using var temp = new TempFolder();
        var service = new JsonExportService();
        var obj = new GameObject { Name = "Legacy", IsMovable = expectedMovable, IsMovableDefaultValue = expectedDefault, StackGroup = 1 };
        var project = new ProjectModel { Name = "LegacyMovable", GameObjects = [obj] };
        var projectPath = Path.Combine(temp.Path, "LegacyMovable.sbe.json");
        service.SaveProjectModel(projectPath, project);

        // Rewrite the object file into the pre-stage-04 shape: appearance-only Movable values.
        var objectPath = FindObjectFile(temp.Path, obj.ObjectId);
        var json = JsonNode.Parse(File.ReadAllText(objectPath))!.AsObject();
        json.Remove("isMovable");
        json.Remove("isMovableDefaultValue");
        var appearance = json["appearance"]!.AsObject();
        if (legacyMovable.HasValue) appearance["isMovable"] = legacyMovable.Value;
        if (legacyDefault.HasValue) appearance["isMovableDefaultValue"] = legacyDefault.Value;
        File.WriteAllText(objectPath, json.ToJsonString());

        var reopened = service.TryLoadProjectModel(projectPath)!;
        var loaded = reopened.GameObjects.Single();
        Assert.Equal(expectedMovable, loaded.IsMovable);
        if (expectedMovable)
        {
            Assert.Equal(expectedDefault, loaded.IsMovableDefaultValue);
        }

        service.SaveProjectModel(projectPath, reopened);
        AssertNoLegacyAppearanceFields(temp.Path);
        var saved = JsonNode.Parse(File.ReadAllText(FindObjectFile(temp.Path, obj.ObjectId)))!.AsObject();
        Assert.Equal(expectedMovable, saved["isMovable"]?.GetValue<bool>() ?? false);
        if (expectedMovable)
        {
            Assert.Equal(expectedDefault, saved["isMovableDefaultValue"]?.GetValue<bool>() ?? false);
        }
    }

    [Fact]
    public void DesignerSource_DoesNotReferenceGeneratedAppearanceMovableProperties()
    {
        var appFolder = Path.Combine(FindRepositoryRoot(), "StoryboardDesigner.App");
        var offenders = Directory.EnumerateFiles(appFolder, "*.cs", SearchOption.AllDirectories)
            .Where(static path => !path.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase)
                && !path.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase))
            .Where(static path => System.Text.RegularExpressions.Regex.IsMatch(File.ReadAllText(path), @"[Aa]ppearance\??\.IsMovable"))
            .ToList();
        Assert.Empty(offenders);
    }

    // ---- M4 UI ------------------------------------------------------------------------------

    [Fact]
    public void SettingsDialog_TickSaveReopenExport_AndUntickRemovesRuntimeProperty() => OnSta(() =>
    {
        using var temp = new TempFolder();
        var service = new JsonExportService();
        var obj = new GameObject { Name = "Crate" };
        var project = new ProjectModel { Name = "MovableDialog", GameObjects = [obj] };
        var projectPath = Path.Combine(temp.Path, "MovableDialog.sbe.json");

        EditSettings(obj, project, settings =>
        {
            var defaultCombo = (ComboBox)settings.FindName("MovableDefaultValueComboBox");
            ((CheckBox)settings.FindName("MovableCheckBox")).IsChecked = true;
            Assert.Equal(1, defaultCombo.SelectedIndex); // a fresh tick starts movable
            defaultCombo.SelectedIndex = 0;              // author picks Default Value false
        });
        Assert.True(obj.IsMovable);
        Assert.False(obj.IsMovableDefaultValue);

        service.SaveProjectModel(projectPath, project);
        var reopened = service.TryLoadProjectModel(projectPath)!;
        var reopenedObj = reopened.GameObjects.Single();
        Assert.True(reopenedObj.IsMovable);
        Assert.False(reopenedObj.IsMovableDefaultValue);
        service.ExportCleanProjectV1(projectPath, reopened);
        Assert.Equal("false", ReadRuntimeIsMovable(temp.Path, obj.ObjectId));

        EditSettings(reopenedObj, reopened, settings => ((CheckBox)settings.FindName("MovableCheckBox")).IsChecked = false);
        Assert.False(reopenedObj.IsMovable);
        service.SaveProjectModel(projectPath, reopened);
        service.ExportCleanProjectV1(projectPath, service.TryLoadProjectModel(projectPath)!);
        Assert.Null(ReadRuntimeIsMovable(temp.Path, obj.ObjectId));
    });

    [Fact]
    public void AppearanceDialog_HasNoMovableControls_AndSettingsValueSurvivesItsRoundTrip() => OnSta(() =>
    {
        var obj = new GameObject { Name = "Crate", IsMovable = true, IsMovableDefaultValue = false };
        var project = new ProjectModel { Name = "MovableAppearance", GameObjects = [obj] };

        EditSettings(obj, project, settings =>
        {
            Exception? nestedFailure = null;
            settings.Dispatcher.BeginInvoke(new Action(() =>
            {
                var appearance = settings.OwnedWindows.OfType<ObjectImageVariantsDialog>().Single();
                try
                {
                    Assert.Null(appearance.FindName("IsMovableCheckBox"));
                    Assert.Null(appearance.FindName("MovableDefaultValueComboBox"));
                    Assert.DoesNotContain(Descendants(appearance).OfType<CheckBox>(), static box => Equals(box.Content, "Movable"));
                    Click(appearance, "Save");
                }
                catch (Exception ex) { nestedFailure = ex; appearance.Close(); }
            }));
            ((Button)settings.FindName("ManageImageVariantsButton")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            if (nestedFailure is not null) ExceptionDispatchInfo.Capture(nestedFailure).Throw();
            Assert.True(((CheckBox)settings.FindName("MovableCheckBox")).IsChecked);
            Assert.Equal(0, ((ComboBox)settings.FindName("MovableDefaultValueComboBox")).SelectedIndex);
            var tooltip = (string)((CheckBox)settings.FindName("MovableCheckBox")).ToolTip;
            Assert.StartsWith("Unticked objects are fixed: they cannot be moved, pushed, rotated or stacked.", tooltip, StringComparison.Ordinal);
        });

        Assert.True(obj.IsMovable);
        Assert.False(obj.IsMovableDefaultValue);
    });

    // ---- M5 warning -------------------------------------------------------------------------

    [Fact]
    public void GameLevelObjectNotMovableRule_WarnsForUntickedPlayerOnly()
    {
        var rule = new GameLevelObjectNotMovableRule();
        var player = new GameObject { Name = "Player" };
        var project = new ProjectModel { Name = "M5", GameObjects = [player] };
        ScopeHierarchy.AttachParents(project);

        var issue = Assert.Single(rule.Evaluate(ValidationRuleTestContext.Create(project)));
        Assert.Equal("OBJ-023", issue.RuleId);
        Assert.Equal("This character is not Movable and cannot walk.", issue.Description);

        player.IsMovable = true;
        Assert.Empty(rule.Evaluate(ValidationRuleTestContext.Create(project)));
    }

    // ---- M7 batch re-save -------------------------------------------------------------------

    [Fact]
    public void ResaveService_OutputEqualsUiPathSaveExport_AndMigratesLegacyProject()
    {
        using var temp = new TempFolder();
        var source = Path.Combine(temp.Path, "source", "Resave");
        var projectPath = CreateLegacyProject(source, "Resave");

        var toolCopy = Path.Combine(temp.Path, "tool", "Resave");
        var uiCopy = Path.Combine(temp.Path, "ui", "Resave");
        CopyDirectory(source, toolCopy);
        CopyDirectory(source, uiCopy);

        var report = new ProjectResaveService().Resave(Path.Combine(toolCopy, "Resave.sbe.json"));
        Assert.True(report.Succeeded, string.Join(Environment.NewLine, report.Errors));
        Assert.Contains(report.LoadDiagnostics, static line => line.Contains("legacy appearance.isMovable", StringComparison.Ordinal));
        Assert.Contains(report.ChangedFiles, static change => change.StartsWith("M ", StringComparison.Ordinal) && change.EndsWith(".object.json", StringComparison.OrdinalIgnoreCase));

        // The UI path: MainWindowViewModel.OpenProject -> SaveProject (save + clean export).
        var service = new JsonExportService();
        var uiProjectPath = Path.Combine(uiCopy, "Resave.sbe.json");
        var uiProject = service.TryLoadProjectModel(uiProjectPath)!;
        MainWindowViewModel.SnapNonCardinalRoomObjectRotationsToQuarterTurns(uiProject);
        ScopeHierarchy.AttachParents(uiProject);
        service.SaveProjectModel(uiProjectPath, uiProject);
        service.ExportCleanProjectV1(uiProjectPath, uiProject);

        AssertFoldersEquivalent(uiCopy, toolCopy);
        AssertNoLegacyAppearanceFields(toolCopy);
        Assert.True(service.TryLoadProjectModel(Path.Combine(toolCopy, "Resave.sbe.json"))!.GameObjects.Single().IsMovable);
    }

    [Fact]
    public void ResaveService_WhatIfWritesNothingButReportsChanges()
    {
        using var temp = new TempFolder();
        var projectPath = CreateLegacyProject(Path.Combine(temp.Path, "WhatIf"), "WhatIf");
        var before = Directory.EnumerateFiles(temp.Path, "*", SearchOption.AllDirectories)
            .ToDictionary(static path => path, static path => File.ReadAllBytes(path));

        var report = new ProjectResaveService().Resave(projectPath, new ProjectResaveOptions(WhatIf: true));

        Assert.True(report.Succeeded, string.Join(Environment.NewLine, report.Errors));
        Assert.True(report.WhatIf);
        Assert.NotEmpty(report.ChangedFiles);
        Assert.All(report.ChangedFiles, change => Assert.StartsWith(temp.Path, change[2..], StringComparison.OrdinalIgnoreCase));
        var after = Directory.EnumerateFiles(temp.Path, "*", SearchOption.AllDirectories).ToList();
        Assert.Equal(before.Keys.OrderBy(static p => p), after.OrderBy(static p => p));
        Assert.All(after, path => Assert.Equal(before[path], File.ReadAllBytes(path)));
    }

    [Fact]
    public void ResaveService_FailsClearlyOnUndefinedEnvironmentVariable()
    {
        using var temp = new TempFolder();
        var projectPath = CreateLegacyProject(Path.Combine(temp.Path, "EnvVar"), "EnvVar");
        var variable = "STORYBOARD_RESAVE_TEST_UNDEFINED_" + Guid.NewGuid().ToString("N");
        var objectPath = Directory.EnumerateFiles(Path.GetDirectoryName(projectPath)!, "*.object.json", SearchOption.AllDirectories).First();
        var json = JsonNode.Parse(File.ReadAllText(objectPath))!.AsObject();
        json["imageVariants"] = new JsonArray(new JsonObject { ["variantName"] = "default", ["fullImagePath"] = $"%{variable}%/x.png", ["isDefault"] = true });
        File.WriteAllText(objectPath, json.ToJsonString());
        var before = File.ReadAllText(objectPath);

        var report = new ProjectResaveService().Resave(projectPath);

        Assert.False(report.Succeeded);
        Assert.Contains(report.Errors, error => error.Contains($"%{variable}% is not defined", StringComparison.Ordinal));
        Assert.Equal(before, File.ReadAllText(objectPath));
    }

    // ---- helpers ----------------------------------------------------------------------------

    private static string CreateLegacyProject(string folder, string name)
    {
        Directory.CreateDirectory(folder);
        var service = new JsonExportService();
        var player = new GameObject { Name = "Player", IsMovable = true, IsMovableDefaultValue = true, StackGroup = 1 };
        var room = new Room { Name = "Room", GameObjects = [new GameObject { Name = "Rock", ImageRotationDegrees = 47 }] };
        var project = new ProjectModel
        {
            Name = name,
            GameObjects = [player],
            Planets = [new Planet { Name = "Planet", Countries = [new Country { Name = "Country", Areas = [new Area { Name = "Area", Rooms = [room] }] }] }]
        };
        var projectPath = Path.Combine(folder, $"{name}.sbe.json");
        service.SaveProjectModel(projectPath, project);
        service.ExportCleanProjectV1(projectPath, project);

        var objectPath = FindObjectFile(folder, player.ObjectId);
        var json = JsonNode.Parse(File.ReadAllText(objectPath))!.AsObject();
        json.Remove("isMovable");
        json.Remove("isMovableDefaultValue");
        json["appearance"]!.AsObject()["isMovable"] = true;
        json["appearance"]!.AsObject()["isMovableDefaultValue"] = true;
        File.WriteAllText(objectPath, json.ToJsonString());
        return projectPath;
    }

    private static void EditSettings(GameObject obj, ProjectModel project, Action<GameObjectSettingsDialog> edit)
    {
        var vm = MainWindowViewModelTestHarness.CreateViewModel(project, new TreeContextInteractionServiceStub(), new ProjectUiServiceStub());
        var request = (ObjectBasicPropertiesEditRequest)typeof(MainWindowViewModel)
            .GetMethod("CreateObjectBasicPropertiesEditRequest", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(vm, [obj, obj.Name, obj.NameInGame, obj.Description, Array.Empty<GameObject>(), "objects", true, false])!;
        var settings = new GameObjectSettingsDialog(request);
        Show(settings, () =>
        {
            edit(settings);
            Click(settings, "Save");
        });
        typeof(MainWindowViewModel).GetMethod("ApplyObjectBasicProperties", BindingFlags.Static | BindingFlags.NonPublic)!
            .Invoke(null, [obj, obj.Name, settings.Values]);
    }

    private static string? ReadRuntimeIsMovable(string projectFolder, Guid objectId)
    {
        var path = Path.Combine(projectFolder, "GameRuntimeJson", "GameObject", $"{objectId.ToString("D").ToUpperInvariant()}.runtime.json");
        Assert.True(File.Exists(path), $"Runtime object file missing: {path}");
        return FindGameProperty(JsonNode.Parse(File.ReadAllText(path)), "isMovable");
    }

    private static string? FindGameProperty(JsonNode? node, string name)
    {
        switch (node)
        {
            case JsonObject obj:
                if (obj["name"] is JsonValue nameValue && nameValue.TryGetValue<string>(out var text) && text == name && obj.ContainsKey("defaultValue"))
                {
                    return obj["defaultValue"]!.GetValue<string>();
                }

                foreach (var child in obj.Where(static pair => pair.Key != "containedObjects").Select(static pair => pair.Value))
                {
                    var found = FindGameProperty(child, name);
                    if (found is not null) return found;
                }

                return null;
            case JsonArray array:
                return array.Select(item => FindGameProperty(item, name)).FirstOrDefault(static found => found is not null);
            default:
                return null;
        }
    }

    private static string FindObjectFile(string projectFolder, Guid objectId) =>
        Directory.EnumerateFiles(projectFolder, $"{objectId:N}.object.json", SearchOption.AllDirectories)
            .Single(static path => !path.Contains("GameRuntimeJson", StringComparison.OrdinalIgnoreCase));

    private static JsonObject ReadObjectFile(string projectFolder, Guid objectId) =>
        JsonNode.Parse(File.ReadAllText(FindObjectFile(projectFolder, objectId)))!.AsObject();

    private static void AssertNoLegacyAppearanceFields(string folder)
    {
        foreach (var path in Directory.EnumerateFiles(folder, "*.json", SearchOption.AllDirectories))
        {
            AssertNoLegacy(JsonNode.Parse(File.ReadAllText(path)), path);
        }

        static void AssertNoLegacy(JsonNode? node, string path)
        {
            switch (node)
            {
                case JsonObject obj:
                    if (obj["appearance"] is JsonObject appearance)
                    {
                        Assert.False(appearance.ContainsKey("isMovable"), $"appearance.isMovable left in {path}");
                        Assert.False(appearance.ContainsKey("isMovableDefaultValue"), $"appearance.isMovableDefaultValue left in {path}");
                    }

                    foreach (var child in obj.Select(static pair => pair.Value)) AssertNoLegacy(child, path);
                    break;
                case JsonArray array:
                    foreach (var child in array) AssertNoLegacy(child, path);
                    break;
            }
        }
    }

    private static void AssertFoldersEquivalent(string expectedFolder, string actualFolder)
    {
        static Dictionary<string, string> Read(string folder) => Directory
            .EnumerateFiles(folder, "*", SearchOption.AllDirectories)
            .Where(static path => !path.EndsWith(".html", StringComparison.OrdinalIgnoreCase))
            .ToDictionary(path => Path.GetRelativePath(folder, path), path => File.ReadAllText(path), StringComparer.OrdinalIgnoreCase);

        var expected = Read(expectedFolder);
        var actual = Read(actualFolder);
        Assert.Equal(expected.Keys.OrderBy(static key => key), actual.Keys.OrderBy(static key => key));
        foreach (var (relative, content) in expected)
        {
            Assert.True(string.Equals(content, actual[relative], StringComparison.Ordinal), $"Tool output differs from the UI path for {relative}.");
        }
    }

    private static void CopyDirectory(string source, string destination)
    {
        Directory.CreateDirectory(destination);
        foreach (var file in Directory.EnumerateFiles(source)) File.Copy(file, Path.Combine(destination, Path.GetFileName(file)));
        foreach (var child in Directory.EnumerateDirectories(source)) CopyDirectory(child, Path.Combine(destination, Path.GetFileName(child)));
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "StoryboardDesigner.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("Repository root not found.");
    }

    private static void Show(Window dialog, Action edit)
    {
        Exception? failure = null;
        dialog.Loaded += (_, _) =>
        {
            try { edit(); }
            catch (Exception ex) { failure = ex; }
            finally { if (dialog.IsVisible) dialog.Close(); }
        };
        var result = dialog.ShowDialog();
        if (failure is not null) ExceptionDispatchInfo.Capture(failure).Throw();
        Assert.True(result);
    }

    private static void Click(Window dialog, string text) => Descendants(dialog).OfType<Button>()
        .Single(b => b.Content as string == text).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

    private static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            yield return child;
            foreach (var descendant in Descendants(child)) yield return descendant;
        }
    }

    private static void OnSta(Action action)
    {
        Exception? failure = null;
        var thread = new Thread(() => { try { action(); } catch (Exception ex) { failure = ex; } }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(60)), "Movable dialog test did not complete.");
        if (failure is not null) ExceptionDispatchInfo.Capture(failure).Throw();
    }

    private sealed class TempFolder : IDisposable
    {
        public TempFolder()
        {
            Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "StoryboardDesigner.Tests", "Movable", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path);
        }

        public string Path { get; }

        public void Dispose()
        {
            try { Directory.Delete(Path, recursive: true); } catch (IOException) { }
        }
    }
}
