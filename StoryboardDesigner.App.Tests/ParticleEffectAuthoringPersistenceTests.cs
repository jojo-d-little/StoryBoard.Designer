using StoryboardDesigner.App.Models;
using StoryboardDesigner.App.Models.Enums;
using StoryboardDesigner.App.Services;
using StoryboardDesigner.App.Validation.Rules.Objects;
using StoryboardDesigner.App.Views;
using StoryboardDesigner.App.ViewModels;
using Storyboard.Shared.DesignerContracts;
using Storyboard.Shared.RuntimeContracts.Dtos;
using Storyboard.Shared.RuntimeContracts.Enums;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace StoryboardDesigner.App.Tests;

[Collection("WPF STA")]
public sealed class ParticleEffectAuthoringPersistenceTests
{
    private const string TinyPngBase64 = "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO2F3iUAAAAASUVORK5CYII=";

    [Fact]
    public void ColorPairControl_RendersTwoIndependentlyBindableColorRoles()
    {
        Exception? failure = null;
        StaTestThreadRunner.StartAndWait(new Thread(() =>
        {
            try
            {
                var catalog = new ParticleEffectAuthoringCatalogService();
                var recipe = catalog.GetRecipes(ParticleEffectAuthoringContext.ObjectAttachment)
                    .First(option => catalog.GetControls(option.EffectKey).Any(control =>
                        string.Equals(control.Kind, "colorPair", StringComparison.OrdinalIgnoreCase)));
                var dialog = new ParticleEffectObjectAuthoringDialog(new ParticleEffectAttachment { EffectKey = recipe.EffectKey });
                var panel = (StackPanel)typeof(ParticleEffectObjectAuthoringDialog)
                    .GetField("ControlsPanel", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(dialog)!;
                var rows = panel.Children.OfType<Grid>().ToList();
                var labels = rows.Select(row => row.Children.OfType<TextBlock>().Single().Text).ToList();
                var buttons = rows.SelectMany(row => row.Children.OfType<Button>()).ToList();
                var inputs = rows.SelectMany(row => row.Children.OfType<TextBox>()).ToList();

                var colorControl = catalog.GetControls(recipe.EffectKey).First(control =>
                    string.Equals(control.Kind, "colorPair", StringComparison.OrdinalIgnoreCase));
                Assert.Contains(colorControl.PrimaryRoleLabel!, labels);
                Assert.Contains(colorControl.SecondaryRoleLabel!, labels);
                Assert.All(inputs, input => Assert.Empty(input.Text));
                Assert.Contains(buttons, button => button.Tag?.ToString() == "Colors.Primary" && button.Content?.ToString() == "Choose variable…");
                Assert.Contains(buttons, button => button.Tag?.ToString() == "Colors.Secondary" && button.Content?.ToString() == "Choose variable…");
                Assert.Contains(buttons, button => button.Tag?.ToString() == "Colors.Primary" && button.Content?.ToString() == "Pick...");
                Assert.Contains(buttons, button => button.Tag?.ToString() == "Colors.Secondary" && button.Content?.ToString() == "Pick...");
                Assert.Contains(buttons, button => button.Content?.ToString() == "New computed variable");
                Assert.All(rows.Select(row => row.Children.OfType<TextBlock>().Single()), label => Assert.Equal(TextWrapping.Wrap, label.TextWrapping));
                var colorInputs = rows
                    .Where(row => row.Children.OfType<TextBlock>().Single().Text == colorControl.PrimaryRoleLabel
                        || row.Children.OfType<TextBlock>().Single().Text == colorControl.SecondaryRoleLabel)
                    .Select(row => row.Children.OfType<TextBox>().Single())
                    .ToList();
                Assert.Equal(2, colorInputs.Count);
                Assert.All(colorInputs, input =>
                {
                    var help = input.ToolTip?.ToString() ?? string.Empty;
                    Assert.Contains(colorControl.Description, help, StringComparison.Ordinal);
                    Assert.Contains("#AABBCC", help, StringComparison.Ordinal);
                    Assert.Contains("independent", help, StringComparison.OrdinalIgnoreCase);
                    Assert.Contains("literal or fallback", help, StringComparison.OrdinalIgnoreCase);
                    Assert.Contains("does not unbind", help, StringComparison.OrdinalIgnoreCase);
                });
                var naming = typeof(ParticleEffectObjectAuthoringDialog).GetMethod("BuildSuggestedVariableName", BindingFlags.Static | BindingFlags.NonPublic)!;
                Assert.Equal("particleEffectEmissionRateMultiplier", naming.Invoke(null, ["EmissionRateMultiplier"]));
                Assert.Equal("particleEffectColorsPrimary", naming.Invoke(null, ["Colors.Primary"]));
                dialog.Close();
            }
            catch (Exception ex)
            {
                failure = ex;
            }
        }), nameof(ColorPairControl_RendersTwoIndependentlyBindableColorRoles));

        if (failure is not null) throw failure;
    }

    [Fact]
    public void MissingMetadataLabels_FallBackToControlAndRoleNames()
    {
        var control = new ParticleEffectControlMetadata(
            "Tint", "number", "degrees", "  ", "", null, null, "apply", "  ", null);

        Assert.Equal("Tint (degrees)", ParticleEffectAuthoringHelpText.GetDisplayLabel(control));
        Assert.Equal("Primary color", ParticleEffectAuthoringHelpText.GetColorRoleDisplayLabel(control, primary: true));
        Assert.Equal("Secondary color", ParticleEffectAuthoringHelpText.GetColorRoleDisplayLabel(control, primary: false));

        var tooltip = ParticleEffectAuthoringHelpText.GetControlTooltip(control, "Primary color", isColor: true);
        Assert.Contains("Tint control", tooltip, StringComparison.Ordinal);
        Assert.Contains("Primary color is an independent role", tooltip, StringComparison.Ordinal);
        Assert.Contains("#AABBCC", tooltip, StringComparison.Ordinal);
    }

    [Fact]
    public void EnvironmentalRain_ExposesDistinctWindControlsAndEnabledFallbackHelp()
    {
        Exception? failure = null;
        StaTestThreadRunner.StartAndWait(new Thread(() =>
        {
            try
            {
                var catalog = new ParticleEffectAuthoringCatalogService();
                var rain = catalog.GetRecipes(ParticleEffectAuthoringContext.Environmental)
                    .First(option => string.Equals(option.Family, "rain", StringComparison.OrdinalIgnoreCase));
                var windControls = catalog.GetControls(rain.EffectKey)
                    .Where(control => control.Name.StartsWith("Wind", StringComparison.OrdinalIgnoreCase))
                    .ToList();
                Assert.Equal(4, windControls.Count);
                Assert.Equal(
                    new[] { "WindSpeedPxPerSecond", "WindDirectionDegrees", "WindSpeedMultiplier", "WindDirectionOffsetDegrees" }.OrderBy(name => name, StringComparer.Ordinal),
                    windControls.Select(control => control.Name).OrderBy(name => name, StringComparer.Ordinal).ToArray());

                var effect = new EnvironmentalEffectDefinition { Name = "Rain", EffectKey = rain.EffectKey };
                var dialog = new EnvironmentalEffectsAuthoringDialog([effect], selectedEffectId: effect.Id);
                var panel = (StackPanel)typeof(EnvironmentalEffectsAuthoringDialog)
                    .GetField("ControlsPanel", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(dialog)!;
                var rows = panel.Children.OfType<Grid>().ToList();
                var visibleLabels = rows.Select(row => row.Children.OfType<TextBlock>().Single().Text).ToList();

                Assert.All(windControls, control => Assert.Contains(ParticleEffectAuthoringHelpText.GetDisplayLabel(control), visibleLabels));
                Assert.Equal(4, visibleLabels.Where(label => label.Contains("Wind", StringComparison.OrdinalIgnoreCase)).Count());
                Assert.Contains("fallback when no usable binding resolves", ((FrameworkElement)typeof(EnvironmentalEffectsAuthoringDialog)
                    .GetField("EnabledCheckBox", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(dialog)!).ToolTip?.ToString() ?? string.Empty, StringComparison.OrdinalIgnoreCase);
                Assert.All(rows, row =>
                {
                    var buttons = row.Children.OfType<Button>().ToList();
                    Assert.Contains(buttons, button => button.Content?.ToString() == "Unbind"
                        && (button.ToolTip?.ToString() ?? string.Empty).Contains("keep the literal", StringComparison.OrdinalIgnoreCase));
                    Assert.Contains(buttons, button => button.Content?.ToString() == "Default"
                        && (button.ToolTip?.ToString() ?? string.Empty).Contains("literal and binding", StringComparison.OrdinalIgnoreCase));
                });
                dialog.Close();
            }
            catch (Exception ex)
            {
                failure = ex;
            }
        }), nameof(EnvironmentalRain_ExposesDistinctWindControlsAndEnabledFallbackHelp));

        if (failure is not null) throw failure;
    }

    [Fact]
    public void InstalledMetadata_ProvidesCorrectedTintAndStainLabels()
    {
        var catalog = new ParticleEffectAuthoringCatalogService();
        var fog = catalog.GetRecipes().First(recipe => string.Equals(recipe.Family, "fog", StringComparison.OrdinalIgnoreCase));
        var cloud = catalog.GetRecipes().First(recipe => string.Equals(recipe.Family, "cloud", StringComparison.OrdinalIgnoreCase));
        var stain = catalog.GetRecipes().First(recipe => string.Equals(recipe.Family, "surface-mark", StringComparison.OrdinalIgnoreCase));

        Assert.Contains(catalog.GetControls(fog.EffectKey), control => control.Name == "Tint" && control.Label == "Fog tint");
        Assert.Contains(catalog.GetControls(cloud.EffectKey), control => control.Name == "Tint" && control.Label == "Cloud tint");
        Assert.Contains(catalog.GetControls(stain.EffectKey), control => control.Name == "DirectionDegrees"
            && (control.Label == "Mark direction" || control.Label == "Stain direction"));

        var palette = catalog.GetControls(stain.EffectKey).First(control => control.Name == "Colors");
        Assert.Equal("Primary stain color", palette.PrimaryRoleLabel);
        Assert.Equal("Secondary stain color", palette.SecondaryRoleLabel);

        var categories = catalog.GetRecipes().GroupBy(static recipe => recipe.Category)
            .ToDictionary(static group => group.Key, static group => group.Count(), StringComparer.Ordinal);
        Assert.Equal(19, categories["PointParticleEffect"]);
        Assert.Equal(11, categories["AtmosphericParticleEffect"]);
        Assert.Equal(2, categories["AtmosphericOverlayEffect"]);
        Assert.Equal(4, categories["StainEffect"]);
        Assert.Equal(23, catalog.GetRecipes(ParticleEffectAuthoringContext.ObjectAttachment).Count);
        Assert.Equal(13, catalog.GetRecipes(ParticleEffectAuthoringContext.Environmental).Count);
        Assert.All(catalog.GetRecipes(ParticleEffectAuthoringContext.ObjectAttachment), recipe =>
            Assert.Contains(recipe.RenderingMode, new[] { "point", "stain" }));
        Assert.All(catalog.GetRecipes(ParticleEffectAuthoringContext.Environmental), recipe =>
            Assert.Contains(recipe.RenderingMode, new[] { "room", "overlay" }));
        Assert.All(catalog.GetRecipes(), recipe => Assert.Equal(
            recipe.Category switch
            {
                "PointParticleEffect" => "point",
                "AtmosphericParticleEffect" => "room",
                "AtmosphericOverlayEffect" => "overlay",
                "StainEffect" => "stain",
                _ => "unexpected"
            },
            recipe.RenderingMode));
        Assert.Contains(catalog.GetRecipes(), recipe => recipe.EffectKey == "particle.campfire" && recipe.Category == "PointParticleEffect");
        Assert.Contains(catalog.GetRecipes(), recipe => recipe.EffectKey == "particle.rain" && recipe.Category == "AtmosphericParticleEffect");
        Assert.Contains(catalog.GetRecipes(ParticleEffectAuthoringContext.ObjectAttachment), recipe => recipe.EffectKey == "particle.water-fountain");
        Assert.Contains(catalog.GetRecipes(ParticleEffectAuthoringContext.ObjectAttachment), recipe => recipe.EffectKey == "particle.electrical-arcing");
        Assert.DoesNotContain(catalog.GetRecipes(ParticleEffectAuthoringContext.Environmental), recipe => recipe.EffectKey is "particle.water-fountain" or "particle.electrical-arcing");
        var sharedDirectionalControls = new[]
        {
            "EmissionRateMultiplier", "LifetimeMultiplier", "SizeMultiplier", "SpawnRadiusMultiplier",
            "Colors", "DirectionDegrees", "EmissionTimingJitterPercent"
        };
        var expectedControlsByEffect = new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            ["particle.water-fountain"] = [.. sharedDirectionalControls, "AccelerationXPxPerSecond2", "AccelerationYPxPerSecond2"],
            ["particle.electrical-arcing"] = [.. sharedDirectionalControls, "AccelerationXPxPerSecond2", "AccelerationYPxPerSecond2"]
        };
        foreach (var (key, expectedControls) in expectedControlsByEffect)
        {
            var controls = catalog.GetControls(key);
            Assert.Equal(expectedControls.OrderBy(name => name, StringComparer.Ordinal),
                controls.Select(control => control.Name).OrderBy(name => name, StringComparer.Ordinal));
            Assert.Equal(9, controls.Count);
            Assert.Contains(controls, control => control.Name == "DirectionDegrees" && control.Kind == "number");
            Assert.Contains(controls, control => control.Name == "EmissionTimingJitterPercent" && control.Kind == "number");
            Assert.Contains(controls, control => control.Name == "Colors" && control.Kind == "colorPair");
            foreach (var axis in new[] { "AccelerationXPxPerSecond2", "AccelerationYPxPerSecond2" })
            {
                var acceleration = Assert.Single(controls, control => control.Name == axis);
                Assert.Equal("number", acceleration.Kind);
                Assert.Equal(-90d, acceleration.Minimum);
                Assert.Equal(90d, acceleration.Maximum);
                Assert.Equal("apply", acceleration.ZeroBehavior);
            }
        }
        foreach (var key in new[] { "particle.water-spatter", "particle.electrical-sparks" })
        {
            Assert.Equal(new[] { "Colors", "EmissionRateMultiplier", "LifetimeMultiplier", "SizeMultiplier", "SpawnRadiusMultiplier" },
                catalog.GetControls(key).Select(control => control.Name).OrderBy(name => name, StringComparer.Ordinal));
        }

        var effectsCatalog = new PresentationEffectsCatalogService();
        Assert.Equal("appearance.selection.outline.cyan", effectsCatalog.GetDefaultSelectionOutlineEffectKey());
        Assert.Equal("appearance.selection.outline.amber", effectsCatalog.GetDefaultSecondarySelectionOutlineEffectKey());
        Assert.DoesNotContain("particle.campfire", effectsCatalog.GetObjectCueEligibleEffectKeys());
        Assert.DoesNotContain("particle.rain", effectsCatalog.GetObjectCueEligibleEffectKeys());
    }

    [Theory]
    [InlineData("particle.water-fountain")]
    [InlineData("particle.electrical-arcing")]
    public void DirectionalParticleRecipes_AuthorPersistExportAndReimportGenericSettings(string effectKey)
    {
        Exception? failure = null;
        StaTestThreadRunner.StartAndWait(new Thread(() =>
        {
            try
            {
                var catalog = new ParticleEffectAuthoringCatalogService();
                foreach (var key in new[] { "particle.water-fountain", "particle.electrical-arcing" })
                {
                    var preview = new ParticleEffectObjectAuthoringDialog(new ParticleEffectAttachment { EffectKey = key });
                    var previewPanel = (StackPanel)typeof(ParticleEffectObjectAuthoringDialog)
                        .GetField("ControlsPanel", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(preview)!;
                    var labels = previewPanel.Children.OfType<Grid>().Select(row => row.Children.OfType<TextBlock>().Single().Text).ToList();
                    Assert.Equal(9, catalog.GetControls(key).Count);
                    Assert.Equal(10, labels.Count); // Colors has two independently editable roles.
                    foreach (var control in catalog.GetControls(key))
                    {
                        if (control.Kind == "colorPair")
                        {
                            Assert.Contains(ParticleEffectAuthoringHelpText.GetColorRoleDisplayLabel(control, primary: true), labels);
                            Assert.Contains(ParticleEffectAuthoringHelpText.GetColorRoleDisplayLabel(control, primary: false), labels);
                        }
                        else
                        {
                            Assert.Contains(ParticleEffectAuthoringHelpText.GetDisplayLabel(control), labels);
                        }
                    }
                    var previewRecipes = (ComboBox)typeof(ParticleEffectObjectAuthoringDialog)
                        .GetField("RecipeComboBox", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(preview)!;
                    Assert.Contains(((IEnumerable<ParticleEffectRecipeOption>)previewRecipes.ItemsSource), recipe => recipe.EffectKey == key);
                    preview.Close();
                }

                var bindingId = Guid.Parse("b2000000-0000-4000-8000-000000000001");
                var attachmentDialog = new ParticleEffectObjectAuthoringDialog(new ParticleEffectAttachment { EffectKey = effectKey });
                attachmentDialog.Loaded += (_, _) =>
                {
                    var inputs = (Dictionary<string, TextBox>)typeof(ParticleEffectObjectAuthoringDialog)
                        .GetField("_controlInputs", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(attachmentDialog)!;
                    inputs["DirectionDegrees"].Text = "90";
                    inputs["AccelerationXPxPerSecond2"].Text = "18.5";
                    inputs["AccelerationYPxPerSecond2"].Text = "-6.25";
                    inputs["EmissionRateMultiplier"].Text = "0.85";
                    inputs["SizeMultiplier"].Text = "1.2";
                    inputs["SpawnRadiusMultiplier"].Text = "0.5";
                    inputs["Colors.Primary"].Text = "#1599CC";
                    inputs["Colors.Secondary"].Text = "#DDAA33";
                    var bindings = (Dictionary<string, ProjectGamePropertySourceReferenceDto?>)typeof(ParticleEffectObjectAuthoringDialog)
                        .GetField("_bindings", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(attachmentDialog)!;
                    bindings["LifetimeMultiplier"] = new ProjectGamePropertySourceReferenceDto { OwnerId = bindingId, PropertyName = "FountainLifetime" };
                    bindings["SpawnRadiusMultiplier"] = new ProjectGamePropertySourceReferenceDto { OwnerId = bindingId, PropertyName = "FountainRadius" };
                    bindings["EmissionTimingJitterPercent"] = new ProjectGamePropertySourceReferenceDto
                    {
                        OwnerId = bindingId,
                        PropertyName = "FountainJitter"
                    };
                    bindings["Colors.Primary"] = new ProjectGamePropertySourceReferenceDto { OwnerId = bindingId, PropertyName = "FountainPrimary" };
                    bindings["Colors.Secondary"] = new ProjectGamePropertySourceReferenceDto { OwnerId = bindingId, PropertyName = "FountainSecondary" };
                    Assert.True(inputs["AccelerationXPxPerSecond2"].IsEnabled);
                    Assert.True(inputs["AccelerationYPxPerSecond2"].IsEnabled);
                    CaptureParticleDialog(attachmentDialog, effectKey);
                    typeof(ParticleEffectObjectAuthoringDialog).GetMethod("Save_OnClick", BindingFlags.Instance | BindingFlags.NonPublic)!
                        .Invoke(attachmentDialog, [attachmentDialog, new RoutedEventArgs()]);
                };
                Assert.True(attachmentDialog.ShowDialog());
                var authored = CloneThroughAuthoringDialog(Assert.IsType<ParticleEffectAttachment>(attachmentDialog.ParticleEffect));
                Assert.Equal(effectKey, authored.EffectKey);
                Assert.Equal(90d, ReadNumber(authored.Settings.Single(setting => setting.ControlKey == "DirectionDegrees").Value));
                Assert.Null(authored.Settings.Single(setting => setting.ControlKey == "DirectionDegrees").Binding);
                var authoredJitter = authored.Settings.Single(setting => setting.ControlKey == "EmissionTimingJitterPercent");
                Assert.Null(authoredJitter.Value);
                Assert.Equal(bindingId, authoredJitter.Binding!.OwnerId);
                Assert.Equal("FountainJitter", authoredJitter.Binding.PropertyName);
                Assert.Equal(0.85d, ReadNumber(authored.Settings.Single(setting => setting.ControlKey == "EmissionRateMultiplier").Value));
                Assert.Equal(bindingId, authored.Settings.Single(setting => setting.ControlKey == "LifetimeMultiplier").Binding!.OwnerId);
                Assert.Equal("FountainLifetime", authored.Settings.Single(setting => setting.ControlKey == "LifetimeMultiplier").Binding!.PropertyName);
                Assert.Equal(1.2d, ReadNumber(authored.Settings.Single(setting => setting.ControlKey == "SizeMultiplier").Value));
                Assert.Equal(0.5d, ReadNumber(authored.Settings.Single(setting => setting.ControlKey == "SpawnRadiusMultiplier").Value));
                Assert.Equal("FountainRadius", authored.Settings.Single(setting => setting.ControlKey == "SpawnRadiusMultiplier").Binding!.PropertyName);
                Assert.Equal("#1599CC", ReadText(authored.Settings.Single(setting => setting.ControlKey == "Colors.Primary").Value));
                Assert.Equal("FountainPrimary", authored.Settings.Single(setting => setting.ControlKey == "Colors.Primary").Binding!.PropertyName);
                Assert.Equal("#DDAA33", ReadText(authored.Settings.Single(setting => setting.ControlKey == "Colors.Secondary").Value));
                Assert.Equal("FountainSecondary", authored.Settings.Single(setting => setting.ControlKey == "Colors.Secondary").Binding!.PropertyName);

                ParticleEffectAttachment AuthorAcceleration(string xValue, string? yValue,
                    ProjectGamePropertySourceReferenceDto? xBinding = null,
                    ProjectGamePropertySourceReferenceDto? yBinding = null)
                {
                    var dialog = new ParticleEffectObjectAuthoringDialog(new ParticleEffectAttachment { EffectKey = effectKey });
                    dialog.Loaded += (_, _) =>
                    {
                        var inputs = (Dictionary<string, TextBox>)typeof(ParticleEffectObjectAuthoringDialog)
                            .GetField("_controlInputs", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(dialog)!;
                        inputs["AccelerationXPxPerSecond2"].Text = xValue;
                        if (yValue is not null) inputs["AccelerationYPxPerSecond2"].Text = yValue;
                        var bindings = (Dictionary<string, ProjectGamePropertySourceReferenceDto?>)typeof(ParticleEffectObjectAuthoringDialog)
                            .GetField("_bindings", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(dialog)!;
                        bindings["AccelerationXPxPerSecond2"] = xBinding;
                        bindings["AccelerationYPxPerSecond2"] = yBinding;
                        typeof(ParticleEffectObjectAuthoringDialog).GetMethod("Save_OnClick", BindingFlags.Instance | BindingFlags.NonPublic)!
                            .Invoke(dialog, [dialog, new RoutedEventArgs()]);
                    };
                    Assert.True(dialog.ShowDialog());
                    return CloneThroughAuthoringDialog(Assert.IsType<ParticleEffectAttachment>(dialog.ParticleEffect));
                }

                var boundAccelerationId = Guid.Parse("b2000000-0000-4000-8000-000000000010");
                var boundYAccelerationId = Guid.Parse("b2000000-0000-4000-8000-000000000013");
                var zeroAndSparseAcceleration = AuthorAcceleration("0", null);
                var sparseAndZeroAcceleration = AuthorAcceleration("", "0");
                var independentAcceleration = AuthorAcceleration("-32", "48");
                var boundAcceleration = AuthorAcceleration("", "",
                    new ProjectGamePropertySourceReferenceDto { OwnerId = boundAccelerationId, PropertyName = "FountainAccelerationX" },
                    new ProjectGamePropertySourceReferenceDto { OwnerId = boundYAccelerationId, PropertyName = "FountainAccelerationY" });
                var signedAccelerationX = authored.Settings.Single(setting => setting.ControlKey == "AccelerationXPxPerSecond2");
                var signedAccelerationY = authored.Settings.Single(setting => setting.ControlKey == "AccelerationYPxPerSecond2");
                Assert.Equal(18.5d, ReadNumber(signedAccelerationX.Value));
                Assert.Equal(-6.25d, ReadNumber(signedAccelerationY.Value));
                Assert.Equal(0d, ReadNumber(zeroAndSparseAcceleration.Settings.Single(setting => setting.ControlKey == "AccelerationXPxPerSecond2").Value));
                Assert.DoesNotContain(zeroAndSparseAcceleration.Settings, setting => setting.ControlKey == "AccelerationYPxPerSecond2");
                Assert.Null(boundAcceleration.Settings.Single(setting => setting.ControlKey == "AccelerationXPxPerSecond2").Value);
                Assert.Equal("FountainAccelerationX", boundAcceleration.Settings.Single(setting => setting.ControlKey == "AccelerationXPxPerSecond2").Binding!.PropertyName);
                Assert.Null(boundAcceleration.Settings.Single(setting => setting.ControlKey == "AccelerationYPxPerSecond2").Value);
                Assert.Equal("FountainAccelerationY", boundAcceleration.Settings.Single(setting => setting.ControlKey == "AccelerationYPxPerSecond2").Binding!.PropertyName);
                Assert.NotSame(authored.Settings, independentAcceleration.Settings);
                Assert.Equal(-32d, ReadNumber(independentAcceleration.Settings.Single(setting => setting.ControlKey == "AccelerationXPxPerSecond2").Value));
                Assert.Equal(48d, ReadNumber(independentAcceleration.Settings.Single(setting => setting.ControlKey == "AccelerationYPxPerSecond2").Value));
                Assert.Equal(0d, ReadNumber(sparseAndZeroAcceleration.Settings.Single(setting => setting.ControlKey == "AccelerationYPxPerSecond2").Value));
                Assert.DoesNotContain(sparseAndZeroAcceleration.Settings, setting => setting.ControlKey == "AccelerationXPxPerSecond2");

                var directionBindingId = Guid.Parse("b2000000-0000-4000-8000-000000000008");
                var arcingDialog = new ParticleEffectObjectAuthoringDialog(new ParticleEffectAttachment { EffectKey = "particle.electrical-arcing" });
                arcingDialog.Loaded += (_, _) =>
                {
                    var inputs = (Dictionary<string, TextBox>)typeof(ParticleEffectObjectAuthoringDialog)
                        .GetField("_controlInputs", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(arcingDialog)!;
                    inputs["EmissionTimingJitterPercent"].Text = "35";
                    var bindings = (Dictionary<string, ProjectGamePropertySourceReferenceDto?>)typeof(ParticleEffectObjectAuthoringDialog)
                        .GetField("_bindings", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(arcingDialog)!;
                    bindings["DirectionDegrees"] = new ProjectGamePropertySourceReferenceDto
                    {
                        OwnerId = directionBindingId,
                        PropertyName = "ArcDirection"
                    };
                    typeof(ParticleEffectObjectAuthoringDialog).GetMethod("Save_OnClick", BindingFlags.Instance | BindingFlags.NonPublic)!
                        .Invoke(arcingDialog, [arcingDialog, new RoutedEventArgs()]);
                };
                Assert.True(arcingDialog.ShowDialog());
                var arcing = Assert.IsType<ParticleEffectAttachment>(arcingDialog.ParticleEffect);
                Assert.Null(arcing.Settings.Single(setting => setting.ControlKey == "DirectionDegrees").Value);
                Assert.Equal(directionBindingId, arcing.Settings.Single(setting => setting.ControlKey == "DirectionDegrees").Binding!.OwnerId);
                Assert.Equal(35d, ReadNumber(arcing.Settings.Single(setting => setting.ControlKey == "EmissionTimingJitterPercent").Value));

                var omittedDialog = new ParticleEffectObjectAuthoringDialog(new ParticleEffectAttachment { EffectKey = effectKey });
                omittedDialog.Loaded += (_, _) => typeof(ParticleEffectObjectAuthoringDialog).GetMethod("Save_OnClick", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .Invoke(omittedDialog, [omittedDialog, new RoutedEventArgs()]);
                Assert.True(omittedDialog.ShowDialog());
                var omitted = CloneThroughAuthoringDialog(Assert.IsType<ParticleEffectAttachment>(omittedDialog.ParticleEffect));
                Assert.Empty(omitted.Settings);

                var legacyDialog = new ParticleEffectObjectAuthoringDialog(new ParticleEffectAttachment
                {
                    EffectKey = "particle.electrical-sparks",
                    Settings = [new ParticleEffectControlSettingDto { ControlKey = "EmissionRateMultiplier", Value = 0.75d }]
                });
                legacyDialog.Loaded += (_, _) => typeof(ParticleEffectObjectAuthoringDialog).GetMethod("Save_OnClick", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .Invoke(legacyDialog, [legacyDialog, new RoutedEventArgs()]);
                Assert.True(legacyDialog.ShowDialog());
                var legacy = Assert.IsType<ParticleEffectAttachment>(legacyDialog.ParticleEffect);
                Assert.Equal("particle.electrical-sparks", legacy.EffectKey);
                Assert.Equal(0.75d, ReadNumber(legacy.Settings.Single(setting => setting.ControlKey == "EmissionRateMultiplier").Value));

                var spatterBindingId = Guid.Parse("b2000000-0000-4000-8000-000000000005");
                var spatterDialog = new ParticleEffectObjectAuthoringDialog(new ParticleEffectAttachment
                {
                    EffectKey = "particle.water-spatter",
                    Settings = [new ParticleEffectControlSettingDto
                    {
                        ControlKey = "SpawnRadiusMultiplier",
                        Value = 0d,
                        Binding = new ProjectGamePropertySourceReferenceDto { OwnerId = spatterBindingId, PropertyName = "SpatterRadius" }
                    }]
                });
                spatterDialog.Loaded += (_, _) => typeof(ParticleEffectObjectAuthoringDialog).GetMethod("Save_OnClick", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .Invoke(spatterDialog, [spatterDialog, new RoutedEventArgs()]);
                Assert.True(spatterDialog.ShowDialog());
                var spatter = Assert.IsType<ParticleEffectAttachment>(spatterDialog.ParticleEffect);

                var evidenceRoot = Environment.GetEnvironmentVariable("STORYBOARD_PARTICLE_AUTHORING_EVIDENCE_DIRECTORY");
                var tempRoot = string.IsNullOrWhiteSpace(evidenceRoot)
                    ? Path.Combine(Path.GetTempPath(), "StoryboardDesigner.Tests", Guid.NewGuid().ToString("N"))
                    : Path.Combine(evidenceRoot, effectKey);
                Directory.CreateDirectory(tempRoot);
                try
                {
                    var objectId = Guid.Parse("b2000000-0000-4000-8000-000000000002");
                    var legacyObjectId = Guid.Parse("b2000000-0000-4000-8000-000000000003");
                    var omittedObjectId = Guid.Parse("b2000000-0000-4000-8000-000000000006");
                    var spatterObjectId = Guid.Parse("b2000000-0000-4000-8000-000000000007");
                    var arcingObjectId = Guid.Parse("b2000000-0000-4000-8000-000000000009");
                    var zeroSparseObjectId = Guid.Parse("b2000000-0000-4000-8000-000000000011");
                    var boundAccelerationObjectId = Guid.Parse("b2000000-0000-4000-8000-000000000012");
                    var sparseZeroObjectId = Guid.Parse("b2000000-0000-4000-8000-000000000014");
                    var independentObjectId = Guid.Parse("b2000000-0000-4000-8000-000000000015");
                    var room = new Room
                    {
                        Id = Guid.Parse("b2000000-0000-4000-8000-000000000004"),
                        Name = "Fountain room",
                        GameObjects =
                        [
                            new GameObject { ObjectId = objectId, Name = "Fountain", ParticleEffect = authored },
                            new GameObject { ObjectId = zeroSparseObjectId, Name = "Zero X fountain", ParticleEffect = zeroAndSparseAcceleration },
                            new GameObject { ObjectId = boundAccelerationObjectId, Name = "Bound acceleration fountain", ParticleEffect = boundAcceleration },
                            new GameObject { ObjectId = sparseZeroObjectId, Name = "Zero Y attachment", ParticleEffect = sparseAndZeroAcceleration },
                            new GameObject { ObjectId = independentObjectId, Name = "Independent signed attachment", ParticleEffect = independentAcceleration },
                            new GameObject { ObjectId = arcingObjectId, Name = "Arc", ParticleEffect = arcing },
                            new GameObject { ObjectId = omittedObjectId, Name = "Default fountain", ParticleEffect = omitted },
                            new GameObject { ObjectId = legacyObjectId, Name = "Sparks", ParticleEffect = legacy },
                            new GameObject { ObjectId = spatterObjectId, Name = "Spatter", ParticleEffect = spatter }
                        ]
                    };
                    var project = new ProjectModel
                    {
                        Name = "DirectionalParticleAuthoring",
                        Planets = [new Planet { Name = "World", Countries = [new Country { Name = "Land", Areas = [new Area { Name = "Garden", Rooms = [room] }] }] }]
                    };
                    var service = new JsonExportService();
                    var projectPath = Path.Combine(tempRoot, "DirectionalParticleAuthoring.sbe.json");
                    service.SaveProjectModel(projectPath, project);
                    var reopened = Assert.IsType<ProjectModel>(service.TryLoadProjectModel(projectPath));
                    var reopenedObjects = reopened.Planets.Single().Countries.Single().Areas.Single().Rooms.Single().GameObjects;
                    var reopenedFountain = reopenedObjects.Single(obj => obj.ObjectId == objectId).ParticleEffect!;
                    Assert.Equal(effectKey, reopenedFountain.EffectKey);
                    Assert.Equal(90d, ReadNumber(reopenedFountain.Settings.Single(setting => setting.ControlKey == "DirectionDegrees").Value));
                    Assert.Equal(bindingId, reopenedFountain.Settings.Single(setting => setting.ControlKey == "EmissionTimingJitterPercent").Binding!.OwnerId);
                    Assert.Equal("FountainJitter", reopenedFountain.Settings.Single(setting => setting.ControlKey == "EmissionTimingJitterPercent").Binding!.PropertyName);
                    Assert.Equal(0.85d, ReadNumber(reopenedFountain.Settings.Single(setting => setting.ControlKey == "EmissionRateMultiplier").Value));
                    Assert.Equal("FountainLifetime", reopenedFountain.Settings.Single(setting => setting.ControlKey == "LifetimeMultiplier").Binding!.PropertyName);
                    Assert.Equal(1.2d, ReadNumber(reopenedFountain.Settings.Single(setting => setting.ControlKey == "SizeMultiplier").Value));
                    Assert.Equal(0.5d, ReadNumber(reopenedFountain.Settings.Single(setting => setting.ControlKey == "SpawnRadiusMultiplier").Value));
                    Assert.Equal("FountainRadius", reopenedFountain.Settings.Single(setting => setting.ControlKey == "SpawnRadiusMultiplier").Binding!.PropertyName);
                    Assert.Equal("#1599CC", ReadText(reopenedFountain.Settings.Single(setting => setting.ControlKey == "Colors.Primary").Value));
                    Assert.Equal("FountainPrimary", reopenedFountain.Settings.Single(setting => setting.ControlKey == "Colors.Primary").Binding!.PropertyName);
                    Assert.Equal("#DDAA33", ReadText(reopenedFountain.Settings.Single(setting => setting.ControlKey == "Colors.Secondary").Value));
                    Assert.Equal("FountainSecondary", reopenedFountain.Settings.Single(setting => setting.ControlKey == "Colors.Secondary").Binding!.PropertyName);
                    Assert.Equal(18.5d, ReadNumber(reopenedFountain.Settings.Single(setting => setting.ControlKey == "AccelerationXPxPerSecond2").Value));
                    Assert.Equal(-6.25d, ReadNumber(reopenedFountain.Settings.Single(setting => setting.ControlKey == "AccelerationYPxPerSecond2").Value));
                    var reopenedZeroSparse = reopenedObjects.Single(obj => obj.ObjectId == zeroSparseObjectId).ParticleEffect!;
                    Assert.Equal(0d, ReadNumber(reopenedZeroSparse.Settings.Single(setting => setting.ControlKey == "AccelerationXPxPerSecond2").Value));
                    Assert.DoesNotContain(reopenedZeroSparse.Settings, setting => setting.ControlKey == "AccelerationYPxPerSecond2");
                    var reopenedBoundAcceleration = reopenedObjects.Single(obj => obj.ObjectId == boundAccelerationObjectId).ParticleEffect!;
                    Assert.Equal(boundAccelerationId, reopenedBoundAcceleration.Settings.Single(setting => setting.ControlKey == "AccelerationXPxPerSecond2").Binding!.OwnerId);
                    Assert.Equal("FountainAccelerationX", reopenedBoundAcceleration.Settings.Single(setting => setting.ControlKey == "AccelerationXPxPerSecond2").Binding!.PropertyName);
                    Assert.Equal(boundYAccelerationId, reopenedBoundAcceleration.Settings.Single(setting => setting.ControlKey == "AccelerationYPxPerSecond2").Binding!.OwnerId);
                    Assert.Equal("FountainAccelerationY", reopenedBoundAcceleration.Settings.Single(setting => setting.ControlKey == "AccelerationYPxPerSecond2").Binding!.PropertyName);
                    Assert.Null(reopenedBoundAcceleration.Settings.Single(setting => setting.ControlKey == "AccelerationXPxPerSecond2").Value);
                    Assert.Null(reopenedBoundAcceleration.Settings.Single(setting => setting.ControlKey == "AccelerationYPxPerSecond2").Value);
                    var reopenedSparseZero = reopenedObjects.Single(obj => obj.ObjectId == sparseZeroObjectId).ParticleEffect!;
                    Assert.Equal(0d, ReadNumber(reopenedSparseZero.Settings.Single(setting => setting.ControlKey == "AccelerationYPxPerSecond2").Value));
                    Assert.DoesNotContain(reopenedSparseZero.Settings, setting => setting.ControlKey == "AccelerationXPxPerSecond2");
                    var reopenedIndependent = reopenedObjects.Single(obj => obj.ObjectId == independentObjectId).ParticleEffect!;
                    Assert.Equal(-32d, ReadNumber(reopenedIndependent.Settings.Single(setting => setting.ControlKey == "AccelerationXPxPerSecond2").Value));
                    Assert.Equal(48d, ReadNumber(reopenedIndependent.Settings.Single(setting => setting.ControlKey == "AccelerationYPxPerSecond2").Value));
                    var reopenedOmittedFountain = reopenedObjects.Single(obj => obj.ObjectId == omittedObjectId).ParticleEffect!;
                    Assert.Equal(effectKey, reopenedOmittedFountain.EffectKey);
                    Assert.Empty(reopenedOmittedFountain.Settings);
                    var reopenedArcing = reopenedObjects.Single(obj => obj.ObjectId == arcingObjectId).ParticleEffect!;
                    Assert.Equal("particle.electrical-arcing", reopenedArcing.EffectKey);
                    Assert.Equal(directionBindingId, reopenedArcing.Settings.Single(setting => setting.ControlKey == "DirectionDegrees").Binding!.OwnerId);
                    Assert.Equal(35d, ReadNumber(reopenedArcing.Settings.Single(setting => setting.ControlKey == "EmissionTimingJitterPercent").Value));
                    Assert.Equal("particle.electrical-sparks", reopenedObjects.Single(obj => obj.ObjectId == legacyObjectId).ParticleEffect!.EffectKey);
                    Assert.Equal(0.75d, ReadNumber(reopenedObjects.Single(obj => obj.ObjectId == legacyObjectId).ParticleEffect!.Settings.Single().Value));
                    var reopenedSpatter = reopenedObjects.Single(obj => obj.ObjectId == spatterObjectId).ParticleEffect!;
                    Assert.Equal("particle.water-spatter", reopenedSpatter.EffectKey);
                    Assert.Equal(0d, ReadNumber(reopenedSpatter.Settings.Single(setting => setting.ControlKey == "SpawnRadiusMultiplier").Value));
                    Assert.Equal(spatterBindingId, reopenedSpatter.Settings.Single(setting => setting.ControlKey == "SpawnRadiusMultiplier").Binding!.OwnerId);

                    var exportPath = service.ExportCleanProjectV1(projectPath, reopened);
                    var exportRoot = Path.GetDirectoryName(exportPath)!;
                    var runtimeOptions = JsonExportService.CreateJsonOptions(propertyNameCaseInsensitive: true);
                    var importedRuntimeProject = Assert.IsType<RuntimeProjectDto>(JsonSerializer.Deserialize<RuntimeProjectDto>(File.ReadAllText(exportPath), runtimeOptions));
                    Assert.Equal("DirectionalParticleAuthoring", importedRuntimeProject.Name);

                    RuntimeGameObjectDto ImportExportedObject(Guid id) => Assert.IsType<RuntimeGameObjectDto>(
                        JsonSerializer.Deserialize<RuntimeGameObjectDto>(File.ReadAllText(Path.Combine(exportRoot, "GameObject", id.ToString("D").ToUpperInvariant() + ".runtime.json")), runtimeOptions));

                    // Reimport the exported root and object sidecars using the runtime contracts consumed by hosted projects.
                    var importedFountainAttachment = Assert.IsType<RuntimeParticleEffectAttachmentDto>(ImportExportedObject(objectId).ParticleEffect);
                    Assert.Equal(effectKey, importedFountainAttachment.EffectKey);
                    var importedFountainSettings = importedFountainAttachment.Settings!.ToDictionary(setting => setting.ControlKey);
                    Assert.Equal(new[]
                    {
                        "AccelerationXPxPerSecond2", "AccelerationYPxPerSecond2", "Colors.Primary", "Colors.Secondary", "DirectionDegrees", "EmissionRateMultiplier",
                        "EmissionTimingJitterPercent", "LifetimeMultiplier", "SizeMultiplier", "SpawnRadiusMultiplier"
                    }, importedFountainSettings.Keys.OrderBy(key => key, StringComparer.Ordinal).ToArray());
                    Assert.Equal(90d, ReadNumber(importedFountainSettings["DirectionDegrees"].Value));
                    Assert.Equal(0.85d, ReadNumber(importedFountainSettings["EmissionRateMultiplier"].Value));
                    Assert.Equal("FountainLifetime", importedFountainSettings["LifetimeMultiplier"].Binding!.PropertyName);
                    Assert.Equal(1.2d, ReadNumber(importedFountainSettings["SizeMultiplier"].Value));
                    Assert.Equal(0.5d, ReadNumber(importedFountainSettings["SpawnRadiusMultiplier"].Value));
                    Assert.Equal("FountainRadius", importedFountainSettings["SpawnRadiusMultiplier"].Binding!.PropertyName);
                    Assert.Null(importedFountainSettings["EmissionTimingJitterPercent"].Value);
                    Assert.Equal(bindingId, importedFountainSettings["EmissionTimingJitterPercent"].Binding!.OwnerId);
                    Assert.Equal("#1599CC", ReadText(importedFountainSettings["Colors.Primary"].Value));
                    Assert.Equal("FountainPrimary", importedFountainSettings["Colors.Primary"].Binding!.PropertyName);
                    Assert.Equal("#DDAA33", ReadText(importedFountainSettings["Colors.Secondary"].Value));
                    Assert.Equal("FountainSecondary", importedFountainSettings["Colors.Secondary"].Binding!.PropertyName);
                    Assert.Equal(18.5d, ReadNumber(importedFountainSettings["AccelerationXPxPerSecond2"].Value));
                    Assert.Equal(-6.25d, ReadNumber(importedFountainSettings["AccelerationYPxPerSecond2"].Value));

                    var importedZeroSparse = Assert.IsType<RuntimeParticleEffectAttachmentDto>(ImportExportedObject(zeroSparseObjectId).ParticleEffect);
                    Assert.Equal(effectKey, importedZeroSparse.EffectKey);
                    Assert.Equal(0d, ReadNumber(importedZeroSparse.Settings!.Single(setting => setting.ControlKey == "AccelerationXPxPerSecond2").Value));
                    Assert.DoesNotContain(importedZeroSparse.Settings!, setting => setting.ControlKey == "AccelerationYPxPerSecond2");

                    var importedBoundAcceleration = Assert.IsType<RuntimeParticleEffectAttachmentDto>(ImportExportedObject(boundAccelerationObjectId).ParticleEffect);
                    Assert.Equal(effectKey, importedBoundAcceleration.EffectKey);
                    Assert.Equal(boundAccelerationId, importedBoundAcceleration.Settings!.Single(setting => setting.ControlKey == "AccelerationXPxPerSecond2").Binding!.OwnerId);
                    Assert.Equal("FountainAccelerationX", importedBoundAcceleration.Settings!.Single(setting => setting.ControlKey == "AccelerationXPxPerSecond2").Binding!.PropertyName);
                    Assert.Equal(boundYAccelerationId, importedBoundAcceleration.Settings!.Single(setting => setting.ControlKey == "AccelerationYPxPerSecond2").Binding!.OwnerId);
                    Assert.Equal("FountainAccelerationY", importedBoundAcceleration.Settings!.Single(setting => setting.ControlKey == "AccelerationYPxPerSecond2").Binding!.PropertyName);
                    Assert.Null(importedBoundAcceleration.Settings!.Single(setting => setting.ControlKey == "AccelerationXPxPerSecond2").Value);
                    Assert.Null(importedBoundAcceleration.Settings!.Single(setting => setting.ControlKey == "AccelerationYPxPerSecond2").Value);
                    var importedSparseZero = Assert.IsType<RuntimeParticleEffectAttachmentDto>(ImportExportedObject(sparseZeroObjectId).ParticleEffect);
                    Assert.Equal(effectKey, importedSparseZero.EffectKey);
                    Assert.Equal(0d, ReadNumber(importedSparseZero.Settings!.Single(setting => setting.ControlKey == "AccelerationYPxPerSecond2").Value));
                    Assert.DoesNotContain(importedSparseZero.Settings!, setting => setting.ControlKey == "AccelerationXPxPerSecond2");
                    var importedIndependent = Assert.IsType<RuntimeParticleEffectAttachmentDto>(ImportExportedObject(independentObjectId).ParticleEffect);
                    Assert.Equal(effectKey, importedIndependent.EffectKey);
                    Assert.Equal(-32d, ReadNumber(importedIndependent.Settings!.Single(setting => setting.ControlKey == "AccelerationXPxPerSecond2").Value));
                    Assert.Equal(48d, ReadNumber(importedIndependent.Settings!.Single(setting => setting.ControlKey == "AccelerationYPxPerSecond2").Value));

                    var importedArc = Assert.IsType<RuntimeParticleEffectAttachmentDto>(ImportExportedObject(arcingObjectId).ParticleEffect);
                    Assert.Equal("particle.electrical-arcing", importedArc.EffectKey);
                    Assert.Equal(directionBindingId, importedArc.Settings!.Single(setting => setting.ControlKey == "DirectionDegrees").Binding!.OwnerId);
                    Assert.Equal(35d, ReadNumber(importedArc.Settings!.Single(setting => setting.ControlKey == "EmissionTimingJitterPercent").Value));

                    var importedOmittedFountain = Assert.IsType<RuntimeParticleEffectAttachmentDto>(ImportExportedObject(omittedObjectId).ParticleEffect);
                    Assert.Equal(effectKey, importedOmittedFountain.EffectKey);
                    Assert.Null(importedOmittedFountain.Settings);

                    var importedLegacySparks = Assert.IsType<RuntimeParticleEffectAttachmentDto>(ImportExportedObject(legacyObjectId).ParticleEffect);
                    Assert.Equal("particle.electrical-sparks", importedLegacySparks.EffectKey);
                    Assert.Equal(0.75d, ReadNumber(importedLegacySparks.Settings!.Single(setting => setting.ControlKey == "EmissionRateMultiplier").Value));
                    var importedLegacySpatter = Assert.IsType<RuntimeParticleEffectAttachmentDto>(ImportExportedObject(spatterObjectId).ParticleEffect);
                    Assert.Equal("particle.water-spatter", importedLegacySpatter.EffectKey);
                    Assert.Equal(0d, ReadNumber(importedLegacySpatter.Settings!.Single(setting => setting.ControlKey == "SpawnRadiusMultiplier").Value));
                    Assert.Equal(spatterBindingId, importedLegacySpatter.Settings!.Single(setting => setting.ControlKey == "SpawnRadiusMultiplier").Binding!.OwnerId);
                }
                finally
                {
                    if (string.IsNullOrWhiteSpace(evidenceRoot)) Directory.Delete(tempRoot, recursive: true);
                }
            }
            catch (Exception ex)
            {
                failure = ex;
            }
        }), nameof(DirectionalParticleRecipes_AuthorPersistExportAndReimportGenericSettings));

        if (failure is not null) throw failure;
    }

    [Fact]
    public void DirectionalRecipes_KeepTheirOwnAccelerationDefaults()
    {
        using var catalog = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Config", "presentation-effects.catalog.json")));
        var effects = catalog.RootElement.GetProperty("effects").EnumerateArray().ToDictionary(effect => effect.GetProperty("effectKey").GetString()!);
        foreach (var stream in effects["particle.water-fountain"].GetProperty("particleEffect").GetProperty("recipe").GetProperty("streams").EnumerateArray())
        {
            Assert.False(stream.TryGetProperty("accelerationXPxPerSecond2", out _));
            Assert.Equal(170d, stream.GetProperty("accelerationYPxPerSecond2").GetDouble());
        }
        foreach (var stream in effects["particle.electrical-arcing"].GetProperty("particleEffect").GetProperty("recipe").GetProperty("streams").EnumerateArray())
        {
            Assert.False(stream.TryGetProperty("accelerationXPxPerSecond2", out _));
            Assert.False(stream.TryGetProperty("accelerationYPxPerSecond2", out _));
        }
    }

    private static ParticleEffectAttachment CloneThroughAuthoringDialog(ParticleEffectAttachment source)
    {
        var dialog = new ParticleEffectObjectAuthoringDialog(source);
        var clone = (ParticleEffectAttachment)typeof(ParticleEffectObjectAuthoringDialog)
            .GetField("_initialAttachment", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(dialog)!;
        Assert.NotSame(source, clone);
        Assert.NotSame(source.Settings, clone.Settings);
        Assert.Equal(source.Settings.Count, clone.Settings.Count);
        foreach (var setting in source.Settings)
        {
            var clonedSetting = Assert.Single(clone.Settings, candidate => candidate.ControlKey == setting.ControlKey);
            Assert.NotSame(setting, clonedSetting);
            if (setting.Binding is not null)
            {
                Assert.NotSame(setting.Binding, clonedSetting.Binding);
                var originalName = setting.Binding.PropertyName;
                clonedSetting.Binding!.PropertyName = "Clone-only edit";
                Assert.Equal(originalName, setting.Binding.PropertyName);
                clonedSetting.Binding.PropertyName = originalName;
            }
        }
        dialog.Loaded += (_, _) => typeof(ParticleEffectObjectAuthoringDialog).GetMethod("Save_OnClick", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(dialog, [dialog, new RoutedEventArgs()]);
        Assert.True(dialog.ShowDialog());
        return Assert.IsType<ParticleEffectAttachment>(dialog.ParticleEffect);
    }

    private static void CaptureParticleDialog(Window dialog, string effectKey)
    {
        var directory = Environment.GetEnvironmentVariable("STORYBOARD_PARTICLE_AUTHORING_EVIDENCE_DIRECTORY");
        if (string.IsNullOrWhiteSpace(directory)) return;
        Directory.CreateDirectory(directory);
        dialog.UpdateLayout();
        var bitmap = new RenderTargetBitmap((int)Math.Ceiling(dialog.ActualWidth), (int)Math.Ceiling(dialog.ActualHeight), 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(dialog);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = File.Create(Path.Combine(directory, effectKey + "-authoring.png"));
        encoder.Save(stream);
    }

    [Fact]
    public void CatalogPopulatesChildCueInheritanceDefaultsAndExplicitSelections()
    {
        Exception? failure = null;
        StaTestThreadRunner.StartAndWait(new Thread(() =>
        {
            try
            {
                var catalog = new PresentationEffectsCatalogService().GetCatalog();
                var eligible = catalog.Categories.Where(category => category.ChildCueInheritanceEligible).ToList();
                var defaults = eligible.Where(category => category.ChildCueInheritanceDefault)
                    .Select(category => category.Category).OrderBy(static category => category, StringComparer.Ordinal).ToArray();
                Assert.Equal(new[] { "Movement", "Scale" }, defaults);

                var dialog = new GameObjectSettingsDialog(CreateSettingsRequest(
                    isPartOfParent: true,
                    placement: new StructuralPartPlacement { Mode = StructuralPartPlacementKind.ParentRelative },
                    inheritParentCueCategories: null));
                var panel = (StackPanel)typeof(GameObjectSettingsDialog)
                    .GetField("ParentCueInheritanceCategoriesPanel", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(dialog)!;
                var checkBoxes = panel.Children.OfType<CheckBox>().ToDictionary(box => box.Content!.ToString()!);
                Assert.Equal(eligible.Select(category => category.Category).OrderBy(static category => category, StringComparer.Ordinal),
                    checkBoxes.Keys.OrderBy(static category => category, StringComparer.Ordinal));
                Assert.DoesNotContain("PointParticleEffect", checkBoxes.Keys);
                Assert.Equal(defaults, checkBoxes.Where(pair => pair.Value.IsChecked == true)
                    .Select(static pair => pair.Key).OrderBy(static category => category, StringComparer.Ordinal).ToArray());
                Assert.Equal(defaults, dialog.Values.InheritParentCueCategories);

                checkBoxes["Movement"].IsChecked = false;
                checkBoxes["Scale"].IsChecked = false;
                checkBoxes["Highlight"].IsChecked = true;
                checkBoxes["Appearance"].IsChecked = true;
                checkBoxes["Disappearance"].IsChecked = true;
                Assert.Equal(new[] { "Appearance", "Disappearance", "Highlight" },
                    dialog.Values.InheritParentCueCategories!.OrderBy(static category => category, StringComparer.Ordinal));
                Assert.Contains("snaps", Assert.IsType<TextBlock>(checkBoxes["Movement"].ToolTip).Text, StringComparison.OrdinalIgnoreCase);
                Assert.Contains("situational scaling", Assert.IsType<TextBlock>(checkBoxes["Scale"].ToolTip).Text, StringComparison.OrdinalIgnoreCase);

                checkBoxes["Highlight"].IsChecked = false;
                checkBoxes["Appearance"].IsChecked = false;
                checkBoxes["Disappearance"].IsChecked = false;
                Assert.Empty(dialog.Values.InheritParentCueCategories!);
                checkBoxes["Scale"].IsChecked = true;
                Assert.Equal(new[] { "Scale" }, dialog.Values.InheritParentCueCategories);
                Assert.False(checkBoxes["Movement"].IsChecked);

                var placementMode = (ComboBox)dialog.FindName("StructuralPlacementModeComboBox");
                placementMode.SelectedIndex = 1;
                Assert.Null(dialog.Values.InheritParentCueCategories);
                placementMode.SelectedIndex = 0;
                Assert.Equal(new[] { "Scale" }, dialog.Values.InheritParentCueCategories);
                dialog.Close();

                var emptyDialog = new GameObjectSettingsDialog(CreateSettingsRequest(
                    isPartOfParent: true,
                    placement: new StructuralPartPlacement { Mode = StructuralPartPlacementKind.ParentRelative },
                    inheritParentCueCategories: []));
                var emptyPanel = (StackPanel)typeof(GameObjectSettingsDialog)
                    .GetField("ParentCueInheritanceCategoriesPanel", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(emptyDialog)!;
                Assert.All(emptyPanel.Children.OfType<CheckBox>(), checkBox => Assert.False(checkBox.IsChecked));
                Assert.Empty(emptyDialog.Values.InheritParentCueCategories!);
                emptyDialog.Close();

                var fixedDialog = new GameObjectSettingsDialog(CreateSettingsRequest(
                    isPartOfParent: true,
                    placement: new StructuralPartPlacement
                    {
                        Mode = StructuralPartPlacementKind.RoomCoordinates,
                        RoomCoordinateX = 160,
                        RoomCoordinateY = 240
                    },
                    inheritParentCueCategories: null));
                var inheritancePanel = (FrameworkElement)typeof(GameObjectSettingsDialog)
                    .GetField("ParentCueInheritancePanel", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(fixedDialog)!;
                var fixedHint = (FrameworkElement)typeof(GameObjectSettingsDialog)
                    .GetField("RoomCoordinateCueInheritanceHintTextBlock", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(fixedDialog)!;
                Assert.Equal(Visibility.Collapsed, inheritancePanel.Visibility);
                Assert.Equal(Visibility.Visible, fixedHint.Visibility);
                Assert.Null(fixedDialog.Values.InheritParentCueCategories);
                Assert.Equal(160, fixedDialog.Values.StructuralPartPlacement!.RoomCoordinateX);
                Assert.Equal(240, fixedDialog.Values.StructuralPartPlacement.RoomCoordinateY);
                fixedDialog.Close();

                var actionDialog = new RoomActionEditorDialog(
                    new CommandAction { Name = "Clear selection", ActionType = CommandActionType.ClearObjectPresentationCues },
                    PropertyResolutionScope.Object,
                    new GamePropertyPickerContext(new ProjectModel(), null, PropertyResolutionScope.Object, _ => []),
                    [], [], [], []);
                var selectionChoices = (IReadOnlyList<string>)typeof(RoomActionEditorDialog)
                    .GetMethod("BuildSelectionCueEffectKeyChoices", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .Invoke(actionDialog, null)!;
                var catalogSelectionKeys = new PresentationEffectsCatalogService().GetCatalog().Effects
                    .Where(effect => effect.Category == "Highlight")
                    .Select(static effect => effect.EffectKey).OrderBy(static key => key, StringComparer.OrdinalIgnoreCase).ToArray();
                Assert.Equal(catalogSelectionKeys, selectionChoices.OrderBy(static key => key, StringComparer.OrdinalIgnoreCase).ToArray());
                Assert.Contains("appearance.selection.outline.cyan", selectionChoices);
                actionDialog.Close();
            }
            catch (Exception ex)
            {
                failure = ex;
            }
        }), nameof(CatalogPopulatesChildCueInheritanceDefaultsAndExplicitSelections));

        if (failure is not null) throw failure;
    }

    [Fact]
    public void ExistingAnchorBinding_IsShownByVariableChooserAfterLoading()
    {
        Exception? failure = null;
        StaTestThreadRunner.StartAndWait(new Thread(() =>
        {
            try
            {
                var catalog = new ParticleEffectAuthoringCatalogService();
                var recipe = catalog.GetRecipes(ParticleEffectAuthoringContext.ObjectAttachment)
                    .First(option => catalog.GetControls(option.EffectKey).Any(control =>
                        string.Equals(control.Name, "EmissionRateMultiplier", StringComparison.OrdinalIgnoreCase)));
                var attachment = new ParticleEffectAttachment
                {
                    EffectKey = recipe.EffectKey,
                    Settings = [new ParticleEffectControlSettingDto
                    {
                        ControlKey = "EmissionRateMultiplier",
                        Binding = new ProjectGamePropertySourceReferenceDto
                        {
                            AnchorKey = "currentPhase",
                            PropertyName = "WindSpeed"
                        }
                    }]
                };
                var dialog = new ParticleEffectObjectAuthoringDialog(attachment);
                var panel = (StackPanel)typeof(ParticleEffectObjectAuthoringDialog)
                    .GetField("ControlsPanel", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(dialog)!;
                var rows = panel.Children.OfType<Grid>().ToList();
                var row = rows.Single(item => item.Children.OfType<TextBlock>().Single().Text.StartsWith("Emission rate", StringComparison.OrdinalIgnoreCase));
                Assert.Empty(row.Children.OfType<TextBox>().Single().Text);
                Assert.Contains(row.Children.OfType<Button>(), button =>
                    button.Content?.ToString() == "currentPhase.WindSpeed"
                    && (button.ToolTip?.ToString() ?? string.Empty).Contains("Bound to currentPhase.WindSpeed", StringComparison.Ordinal));
                dialog.Close();
            }
            catch (Exception ex)
            {
                failure = ex;
            }
        }), nameof(ExistingAnchorBinding_IsShownByVariableChooserAfterLoading));

        if (failure is not null) throw failure;
    }

    [Fact]
    public void StandardVariableChooser_OffersAndReturnsGeneratedEffectiveWindSpeed()
    {
        Exception? failure = null;
        StaTestThreadRunner.StartAndWait(new Thread(() =>
        {
            try
            {
                var (project, page) = CreateGeneratedWindPhaseProject();
                var choices = MainWindowViewModel.BuildComputedPropertyChoices(project, page);
                var choice = Assert.Single(choices, item => item.OwnerId == page.Id && item.PropertyName == "EffectiveWindSpeed");
                Assert.Contains("currentPhase", choice.EligibleAnchors);
                var context = new GamePropertyPickerContext(
                    project,
                    page,
                    PropertyResolutionScope.PhasePage,
                    _ => choices,
                    AllowReferenceModes: true,
                    RelativeOwnerId: page.Id,
                    AnchorKeys: ["currentPhase"]);
                var picker = new VariableChooserDialog(context, "Choose variable");
                var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) };
                timer.Tick += (_, _) =>
                {
                    timer.Stop();
                    var grid = (DataGrid)typeof(VariableChooserDialog)
                        .GetField("ChoicesDataGrid", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(picker)!;
                    var mode = (ComboBox)typeof(VariableChooserDialog)
                        .GetField("ReferenceModeComboBox", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(picker)!;
                    var anchor = (ComboBox)typeof(VariableChooserDialog)
                        .GetField("AnchorComboBox", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(picker)!;
                    mode.SelectedIndex = 2;
                    anchor.SelectedItem = "currentPhase";
                    grid.SelectedItem = choice;
                    typeof(VariableChooserDialog)
                        .GetMethod("Select_OnClick", BindingFlags.Instance | BindingFlags.NonPublic)!
                        .Invoke(picker, [picker, new RoutedEventArgs(Button.ClickEvent)]);
                };
                timer.Start();
                Assert.True(picker.ShowDialog());
                Assert.Equal("currentPhase", picker.SelectedReference?.AnchorKey);
                Assert.Equal("EffectiveWindSpeed", picker.SelectedReference?.PropertyName);
                Assert.Null(picker.SelectedReference?.OwnerId);
            }
            catch (Exception ex)
            {
                failure = ex;
            }
        }), nameof(StandardVariableChooser_OffersAndReturnsGeneratedEffectiveWindSpeed));

        if (failure is not null) throw failure;
    }

    [Fact]
    public void Fx001_ResolvesGeneratedWindAndEffectiveWindPropertiesNormally()
    {
        var (project, _) = CreateGeneratedWindPhaseProject();
        var catalog = new ParticleEffectAuthoringCatalogService();
        var recipe = catalog.GetRecipes(ParticleEffectAuthoringContext.Environmental).First(option =>
            catalog.GetControls(option.EffectKey).Any(control =>
                string.Equals(control.Kind, "number", StringComparison.OrdinalIgnoreCase)));
        var numberControl = catalog.GetControls(recipe.EffectKey).First(control =>
            string.Equals(control.Kind, "number", StringComparison.OrdinalIgnoreCase));

        project.EnvironmentalEffects.Add(new EnvironmentalEffectDefinition
        {
            Name = "Wind source parity",
            EffectKey = recipe.EffectKey,
            Settings = [new ParticleEffectControlSettingDto
            {
                ControlKey = numberControl.Name,
                Binding = new ProjectGamePropertySourceReferenceDto
                {
                    AnchorKey = "currentPhase",
                    PropertyName = "WindSpeed"
                }
            }]
        });
        var rule = new ParticleEffectAuthoringValidationRule(catalog);
        var validDescriptions = rule.Evaluate(ValidationRuleTestContext.Create(project))
            .Select(issue => issue.Description)
            .ToList();
        Assert.DoesNotContain(validDescriptions, description => description.Contains("cannot resolve variable 'WindSpeed'", StringComparison.OrdinalIgnoreCase));

        project.EnvironmentalEffects[0].Settings[0].Binding!.PropertyName = "EffectiveWindSpeed";
        var effectiveWindDescriptions = rule.Evaluate(ValidationRuleTestContext.Create(project))
            .Select(issue => issue.Description)
            .ToList();
        Assert.DoesNotContain(effectiveWindDescriptions, description => description.Contains("cannot resolve variable 'EffectiveWindSpeed'", StringComparison.OrdinalIgnoreCase));
    }

    [Theory]
    [InlineData(WeatherIntensity.Light, 0.5d)]
    [InlineData(WeatherIntensity.Moderate, 1d)]
    [InlineData(WeatherIntensity.Heavy, 2d)]
    [InlineData(WeatherIntensity.Catastrophic, 3d)]
    public void WeatherDerivedProperties_AreOrdinaryNumericComputations(WeatherIntensity intensity, double expectedMultiplier)
    {
        var (project, page) = CreateGeneratedWindPhaseProject();
        page.WeatherIntensity = intensity;
        var choices = MainWindowViewModel.BuildComputedPropertyChoices(project, page);
        var multiplier = Assert.Single(page.Variables, variable => variable.Name == "WeatherIntensityMultiplier");
        var effectiveWind = Assert.Single(page.Variables, variable => variable.Name == "EffectiveWindSpeed");

        Assert.True(multiplier.IsGeneratedEnvironmentalProperty);
        Assert.True(effectiveWind.IsGeneratedEnvironmentalProperty);
        Assert.Equal("Numeric", multiplier.Computation!.OutputType);
        Assert.Equal("Numeric", effectiveWind.Computation!.OutputType);
        Assert.Equal(expectedMultiplier.ToString("R", System.Globalization.CultureInfo.InvariantCulture), multiplier.GeneratedPreviewValue);
        Assert.Equal((18d * expectedMultiplier).ToString("R", System.Globalization.CultureInfo.InvariantCulture), effectiveWind.GeneratedPreviewValue);
        Assert.Equal("select", multiplier.Computation.Expression!.Kind);
        Assert.Equal("multiply", effectiveWind.Computation.Expression!.Kind);
        Assert.Equal("WindSpeed", effectiveWind.Computation.Expression.Left!.Source!.PropertyName);
        Assert.Equal("WeatherIntensityMultiplier", effectiveWind.Computation.Expression.Right!.Source!.PropertyName);
        Assert.Contains(choices, choice => choice.PropertyName == "EffectiveWindSpeed" && choice.EligibleAnchors.Contains("currentPhase"));
    }

    [Fact]
    public void WeatherDerivedProperties_DefaultToOneWithoutWeatherIntensity_AndCalmWindIsNotWindy()
    {
        var (project, page) = CreateGeneratedWindPhaseProject();
        page.WindSpeed = 0;
        _ = MainWindowViewModel.BuildComputedPropertyChoices(project, page);

        var multiplier = Assert.Single(page.Variables, variable => variable.Name == "WeatherIntensityMultiplier");
        var effectiveWind = Assert.Single(page.Variables, variable => variable.Name == "EffectiveWindSpeed");
        var isWindy = Assert.Single(page.Variables, variable => variable.Name == "IsWindy");
        Assert.Equal("1", multiplier.GeneratedPreviewValue);
        Assert.Equal("0", multiplier.DefaultValue);
        Assert.Equal("literal", multiplier.Computation!.Expression!.Kind);
        Assert.Equal("0", effectiveWind.GeneratedPreviewValue);
        Assert.Equal("false", isWindy.GeneratedPreviewValue);
        Assert.Equal("and", isWindy.Computation!.Expression!.Kind);
    }

    [Fact]
    public void GeneratedWeatherProperties_DoNotReplaceSameNamedAuthoredProperties()
    {
        var (project, page) = CreateGeneratedWindPhaseProject();
        var authoredMultiplier = new GamePropertyDefinition
        {
            Name = "WeatherIntensityMultiplier",
            DefaultValue = "0",
            ValueRestriction = GamePropertyValueRestriction.Numeric,
            Computation = new ProjectGamePropertyComputationDto
            {
                OutputType = "Numeric",
                Expression = new ProjectGamePropertyExpressionDto { Kind = "literal", Value = 7d }
            }
        };
        var authoredEffectiveWind = new GamePropertyDefinition
        {
            Name = "EffectiveWindSpeed",
            DefaultValue = "0",
            ValueRestriction = GamePropertyValueRestriction.Numeric,
            Computation = new ProjectGamePropertyComputationDto
            {
                OutputType = "Numeric",
                Expression = new ProjectGamePropertyExpressionDto { Kind = "literal", Value = 8d }
            }
        };
        page.Variables.Add(authoredMultiplier);
        page.Variables.Add(authoredEffectiveWind);

        var choices = MainWindowViewModel.BuildComputedPropertyChoices(project, page);

        Assert.Same(authoredMultiplier, Assert.Single(page.Variables, variable => variable.Name == "WeatherIntensityMultiplier"));
        Assert.Same(authoredEffectiveWind, Assert.Single(page.Variables, variable => variable.Name == "EffectiveWindSpeed"));
        Assert.False(authoredMultiplier.IsGeneratedEnvironmentalProperty);
        Assert.False(authoredEffectiveWind.IsGeneratedEnvironmentalProperty);
        Assert.Contains(choices, choice => choice.PropertyName == "WeatherIntensityMultiplier" && choice.OwnerId == page.Id);
        Assert.Contains(choices, choice => choice.PropertyName == "EffectiveWindSpeed" && choice.OwnerId == page.Id);
    }

    [Fact]
    public void WeatherDerivedProperties_AreIncludedInCleanExportAsV2Expressions()
    {
        var (project, page) = CreateGeneratedWindPhaseProject();
        page.WeatherIntensity = WeatherIntensity.Heavy;
        var tempRoot = Path.Combine(Path.GetTempPath(), "StoryboardDesigner.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempRoot);
        try
        {
            var authoredPath = Path.Combine(tempRoot, "WeatherComputed.sbe.json");
            var exporter = new JsonExportService();
            exporter.SaveProjectModel(authoredPath, project);
            exporter.ExportCleanProjectV1(authoredPath, project);
            var exportedJson = string.Join("\n", Directory.EnumerateFiles(Path.Combine(tempRoot, "GameRuntimeJson"), "*.json", SearchOption.AllDirectories)
                .Select(File.ReadAllText));

            Assert.Contains("WeatherIntensityMultiplier", exportedJson, StringComparison.Ordinal);
            Assert.Contains("EffectiveWindSpeed", exportedJson, StringComparison.Ordinal);
            Assert.Contains("computation", exportedJson, StringComparison.Ordinal);
            Assert.Contains("multiply", exportedJson, StringComparison.Ordinal);
        }
        finally
        {
            if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, recursive: true);
        }
    }

    [Fact]
    public void Validation_ReportsUnresolvedWrongKindAndOutOfRangeEffectSettings()
    {
        var catalog = new ParticleEffectAuthoringCatalogService();
        var recipe = catalog.GetRecipes(ParticleEffectAuthoringContext.Environmental)
            .First(option => catalog.GetControls(option.EffectKey).Any(control =>
                string.Equals(control.Kind, "number", StringComparison.OrdinalIgnoreCase)
                && (control.Minimum.HasValue || control.Maximum.HasValue)));
        var numericControl = catalog.GetControls(recipe.EffectKey).First(control =>
            string.Equals(control.Kind, "number", StringComparison.OrdinalIgnoreCase)
            && (control.Minimum.HasValue || control.Maximum.HasValue));
        var secondNumericControl = catalog.GetControls(recipe.EffectKey).First(control =>
            string.Equals(control.Kind, "number", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(control.Name, numericControl.Name, StringComparison.OrdinalIgnoreCase));
        var outsideRange = numericControl.Maximum.HasValue
            ? numericControl.Maximum.Value + 1
            : numericControl.Minimum!.Value - 1;
        var project = new ProjectModel();
        project.GlobalVariables.Add(new GamePropertyDefinition
        {
            Name = "switch",
            DefaultValue = "true",
            ValueRestriction = GamePropertyValueRestriction.TrueFalse
        });
        project.EnvironmentalEffects.Add(new EnvironmentalEffectDefinition
        {
            Name = "Invalid",
            EffectKey = recipe.EffectKey,
            Settings =
            [
                new ParticleEffectControlSettingDto
                {
                    ControlKey = numericControl.Name,
                    Value = outsideRange
                },
                new ParticleEffectControlSettingDto
                {
                    ControlKey = secondNumericControl.Name,
                    Value = 1d,
                    Binding = new ProjectGamePropertySourceReferenceDto { OwnerId = Guid.Empty, PropertyName = "switch" }
                }
            ],
            EnabledBinding = new ProjectGamePropertySourceReferenceDto { AnchorKey = "currentPhase", PropertyName = "missing" }
        });

        var descriptions = new ParticleEffectAuthoringValidationRule(catalog)
            .Evaluate(ValidationRuleTestContext.Create(project))
            .Select(issue => issue.Description)
            .ToList();

        Assert.Contains(descriptions, description => description.Contains("between", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(descriptions, description => description.Contains("requires Numeric", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(descriptions, description => description.Contains("unsupported anchor 'currentPhase'", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void GeneratedReadOnlyProperty_AllowsReviewingItsComputationWithoutEditControls()
    {
        Exception? failure = null;
        StaTestThreadRunner.StartAndWait(new Thread(() =>
        {
            try
            {
                var computation = new ProjectGamePropertyComputationDto
                {
                    OutputType = "Boolean",
                    Expression = new ProjectGamePropertyExpressionDto
                    {
                        Kind = "compare", Operator = "Equals",
                        Left = new ProjectGamePropertyExpressionDto { Kind = "property", Source = new ProjectGamePropertySourceReferenceDto { AnchorKey = "currentPhase", PropertyName = "TimeOfDay" } },
                        Right = new ProjectGamePropertyExpressionDto { Kind = "literal", Value = "Evening" }
                    }
                };
                var reviewOpened = false;
                var variableDialog = new VariableEditorDialog(
                    "IsEvening",
                    GamePropertyLifetime.Singleton,
                    "false",
                    GamePropertyValueRestriction.TrueFalse,
                    computation: computation,
                    editComputation: current =>
                    {
                        reviewOpened = true;
                        var review = new GamePropertyComputationEditorDialog(current, _ => null, _ => "currentPhase.TimeOfDay", readOnly: true);
                        Assert.False(((ComboBox)typeof(GamePropertyComputationEditorDialog)
                            .GetField("ResultKindComboBox", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(review)!).IsEnabled);
                        Assert.False(((Button)typeof(GamePropertyComputationEditorDialog)
                            .GetField("ChooseSourceButton", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(review)!).IsEnabled);
                        Assert.Contains("currentPhase.TimeOfDay", ((TextBlock)typeof(GamePropertyComputationEditorDialog)
                            .GetField("ExpressionPreviewTextBlock", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(review)!).Text);
                        Assert.Equal("Close", ((Button)typeof(GamePropertyComputationEditorDialog)
                            .GetField("SaveButton", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(review)!).Content);
                        review.Close();
                        return current;
                    },
                    readOnly: true);

                var reviewButton = (Button)typeof(VariableEditorDialog)
                    .GetField("EditComputationButton", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(variableDialog)!;
                Assert.Equal("Generated Game Property (Read-only)", variableDialog.Title);
                Assert.Equal(Visibility.Visible, ((TextBlock)typeof(VariableEditorDialog)
                    .GetField("GeneratedPropertyInfoTextBlock", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(variableDialog)!).Visibility);
                Assert.True(reviewButton.IsEnabled);
                Assert.Equal("Review computation...", reviewButton.Content);
                reviewButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert.True(reviewOpened);
                variableDialog.Close();

            }
            catch (Exception ex)
            {
                failure = ex;
            }
        }), nameof(GeneratedReadOnlyProperty_AllowsReviewingItsComputationWithoutEditControls));

        if (failure is not null) throw failure;
    }

    [Fact]
    public void SaveProjectModel_RoundTripsParticleStructuralEnvironmentalAndImageAuthoring()
    {
        var service = new JsonExportService();
        var tempRoot = Path.Combine(Path.GetTempPath(), "StoryboardDesigner.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempRoot);

        try
        {
            var directSource = new ProjectGamePropertySourceReferenceDto
            {
                AnchorKey = "currentPhase",
                PropertyName = "WindSpeed"
            };
            var enabledSource = new ProjectGamePropertySourceReferenceDto
            {
                OwnerId = Guid.Empty,
                PropertyName = "isNight"
            };
            var parent = new GameObject { Name = "Campfire" };
            var child = new GameObject
            {
                Name = "Smoke plume",
                IsPartOfParent = true,
                Placement = new StructuralPartPlacement
                {
                    Mode = StructuralPartPlacementKind.ParentRelative,
                    ParentRelativeOffsetX = 40,
                    ParentRelativeOffsetY = -80
                },
                ParticleEffect = new ParticleEffectAttachment
                {
                    EffectKey = "smoke",
                    OffsetXPx = 2.5,
                    OffsetYPx = -4,
                    Settings = [new ParticleEffectControlSettingDto
                    {
                        ControlKey = "Density",
                        Value = 0.65d,
                        Binding = new ProjectGamePropertySourceReferenceDto { OwnerId = Guid.Empty, PropertyName = "densitySource" }
                    }, new ParticleEffectControlSettingDto
                    {
                        ControlKey = "EmissionRateMultiplier",
                        Binding = directSource
                    }, new ParticleEffectControlSettingDto
                    {
                        ControlKey = "Colors.Primary",
                        Value = "#AA3300",
                        Binding = new ProjectGamePropertySourceReferenceDto { OwnerId = Guid.Empty, PropertyName = "primaryColor" }
                    }, new ParticleEffectControlSettingDto
                    {
                        ControlKey = "Colors.Secondary",
                        Value = "#1166CC",
                        Binding = new ProjectGamePropertySourceReferenceDto { OwnerId = Guid.Empty, PropertyName = "secondaryColor" }
                    }]
                }
            };
            var room = new Room
            {
                Name = "Clearing",
                GameObjects = [parent, child, new GameObject
                {
                    Name = "Wall-mounted sign",
                    IsPartOfParent = true,
                    Placement = new StructuralPartPlacement
                    {
                        Mode = StructuralPartPlacementKind.RoomCoordinates,
                        RoomCoordinateX = 120,
                        RoomCoordinateY = 200
                    }
                }],
                EnvironmentalEffects =
                [
                    new EnvironmentalEffectDefinition
                    {
                        Id = Guid.Parse("e0db76fa-5c2a-4474-8932-a128bac5a4a4"),
                        Name = "Rain",
                        EffectKey = "rain",
                        Applicability = StoryboardDesigner.App.Models.EnvironmentalEffectApplicability.Outdoor,
                        RenderOrder = 12,
                        Enabled = false,
                        EnabledBinding = enabledSource,
                        Settings = [new ParticleEffectControlSettingDto { ControlKey = "WindSpeedMultiplier", Value = 0d }]
                    },
                    new EnvironmentalEffectDefinition
                    {
                        Name = "Recipe default",
                        EffectKey = "rain",
                        Enabled = true
                    }
                ]
            };
            var project = new ProjectModel
            {
                Name = "ParticleAuthoringRoundTrip",
                PhaseBooks = [CreateGeneratedWindPhaseProject().Project.PhaseBooks.Single()],
                GlobalVariables =
                [
                    new GamePropertyDefinition { Name = "isNight", DefaultValue = "true", ValueRestriction = GamePropertyValueRestriction.TrueFalse },
                    new GamePropertyDefinition { Name = "densitySource", DefaultValue = "0.8", ValueRestriction = GamePropertyValueRestriction.Numeric },
                    new GamePropertyDefinition { Name = "primaryColor", DefaultValue = "#AA3300", ValueRestriction = GamePropertyValueRestriction.Unrestricted },
                    new GamePropertyDefinition { Name = "secondaryColor", DefaultValue = "#1166CC", ValueRestriction = GamePropertyValueRestriction.Unrestricted }
                ],
                ParticleEffectImageChoices = [new ParticleEffectImageChoice { EffectKey = "fire", ImageSlot = "flame", AssetPath = "art/fire.webp" }],
                Planets = [new Planet { Name = "World", Countries = [new Country { Name = "Land", Areas = [new Area { Name = "Woods", Rooms = [room] }] }] }]
            };

            var path = Path.Combine(tempRoot, "ParticleAuthoringRoundTrip.sbe.json");
            service.SaveProjectModel(path, project);
            var loaded = service.TryLoadProjectModel(path)!;
            var loadedRoom = loaded.Planets.Single().Countries.Single().Areas.Single().Rooms.Single();
            var loadedChild = loadedRoom.GameObjects.Single(obj => obj.Name == "Smoke plume");
            var loadedRoomPart = loadedRoom.GameObjects.Single(obj => obj.Name == "Wall-mounted sign");
            var loadedRain = loadedRoom.EnvironmentalEffects.Single(effect => effect.Name == "Rain");
            var loadedRecipeDefault = loadedRoom.EnvironmentalEffects.Single(effect => effect.Name == "Recipe default");

            Assert.Equal("smoke", loadedChild.ParticleEffect!.EffectKey);
            Assert.Equal(2.5, loadedChild.ParticleEffect.OffsetXPx);
            var loadedSettings = loadedChild.ParticleEffect.Settings.ToDictionary(setting => setting.ControlKey);
            Assert.Equal(0.65d, ReadNumber(loadedSettings["Density"].Value));
            Assert.Equal("densitySource", loadedSettings["Density"].Binding!.PropertyName);
            Assert.Equal("currentPhase", loadedSettings["EmissionRateMultiplier"].Binding!.AnchorKey);
            Assert.Equal("WindSpeed", loadedSettings["EmissionRateMultiplier"].Binding!.PropertyName);
            Assert.Null(loadedSettings["EmissionRateMultiplier"].Value);
            Assert.Equal("#AA3300", ReadText(loadedSettings["Colors.Primary"].Value));
            Assert.Equal("#1166CC", ReadText(loadedSettings["Colors.Secondary"].Value));
            Assert.Equal("primaryColor", loadedSettings["Colors.Primary"].Binding!.PropertyName);
            Assert.Equal("secondaryColor", loadedSettings["Colors.Secondary"].Binding!.PropertyName);
            Assert.True(loadedChild.IsPartOfParent);
            Assert.Equal(StructuralPartPlacementKind.ParentRelative, loadedChild.Placement.Mode);
            Assert.Equal(40, loadedChild.Placement.ParentRelativeOffsetX);
            Assert.True(loadedRoomPart.IsPartOfParent);
            Assert.Equal(StructuralPartPlacementKind.RoomCoordinates, loadedRoomPart.Placement.Mode);
            Assert.Equal(120, loadedRoomPart.Placement.RoomCoordinateX);
            Assert.Equal(200, loadedRoomPart.Placement.RoomCoordinateY);
            Assert.Equal("rain", loadedRain.EffectKey);
            Assert.Equal(Guid.Parse("e0db76fa-5c2a-4474-8932-a128bac5a4a4"), loadedRain.Id);
            Assert.False(loadedRain.Enabled);
            Assert.Null(loadedRain.EnabledBinding!.AnchorKey);
            Assert.Equal("isNight", loadedRain.EnabledBinding!.PropertyName);
            Assert.Equal(0d, ReadNumber(loadedRain.Settings.Single(setting => setting.ControlKey == "WindSpeedMultiplier").Value));
            Assert.True(loadedRecipeDefault.Enabled);
            Assert.Empty(loadedRecipeDefault.Settings);
            Assert.Null(loadedRecipeDefault.EnabledBinding);
            Assert.Equal("true", loaded.GlobalVariables.Single(variable => variable.Name == "isNight").DefaultValue);
            loaded.GlobalVariables.Single(variable => variable.Name == "isNight").DefaultValue = "false";
            service.SaveProjectModel(path, loaded);
            var reloadedAfterSourceMutation = service.TryLoadProjectModel(path)!;
            Assert.Equal("false", reloadedAfterSourceMutation.GlobalVariables.Single(variable => variable.Name == "isNight").DefaultValue);
            Assert.Equal("isNight", reloadedAfterSourceMutation.Planets.Single().Countries.Single().Areas.Single().Rooms.Single()
                .EnvironmentalEffects.Single(effect => effect.Name == "Rain").EnabledBinding!.PropertyName);
            Assert.Equal("art/fire.webp", loaded.ParticleEffectImageChoices.Single().AssetPath);
        }
        finally
        {
            Directory.Delete(tempRoot, recursive: true);
        }
    }

    [Fact]
    public void SaveReopenAndCleanExport_PreserveNestedParticleIdentityBindingsAndStagedArt()
    {
        var service = new JsonExportService();
        var catalog = new ParticleEffectAuthoringCatalogService();
        var fireRecipe = Assert.Single(catalog.GetRecipes(), recipe => recipe.EffectKey == "particle.campfire");
        var smokeRecipe = Assert.Single(catalog.GetRecipes(), recipe => recipe.EffectKey == "particle.campfire.smoke");
        var cloudRecipe = Assert.Single(catalog.GetRecipes(), recipe => recipe.EffectKey == "particle.cloud");
        Assert.Contains(catalog.GetControls(fireRecipe.EffectKey), control => control.Name == "EmissionRateMultiplier");
        Assert.Contains(catalog.GetControls(fireRecipe.EffectKey), control => control.Name == "SpawnRadiusMultiplier");
        Assert.Contains(catalog.GetControls(fireRecipe.EffectKey), control => control.Name == "Colors" && control.Kind == "colorPair");
        Assert.Contains(catalog.GetControls(smokeRecipe.EffectKey), control => control.Name == "EmissionRateMultiplier");
        Assert.Contains(catalog.GetControls(cloudRecipe.EffectKey), control => control.Name == "CoverageMultiplier");

        var tempRoot = Path.Combine(Path.GetTempPath(), "StoryboardDesigner.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempRoot);
        try
        {
            var imageFolder = Path.Combine(tempRoot, "art");
            Directory.CreateDirectory(imageFolder);
            var customFlameImage = Path.Combine(imageFolder, "custom-flame.png");
            var imageBytes = Convert.FromBase64String(TinyPngBase64);
            File.WriteAllBytes(customFlameImage, imageBytes);

            var parentId = Guid.Parse("a1000000-0000-4000-8000-000000000001");
            var relativePartId = Guid.Parse("a1000000-0000-4000-8000-000000000002");
            var roomCoordinatePartId = Guid.Parse("a1000000-0000-4000-8000-000000000003");
            var unsetInheritancePartId = Guid.Parse("a1000000-0000-4000-8000-000000000004");
            var optedOutPartId = Guid.Parse("a1000000-0000-4000-8000-000000000005");
            var movementOnlyPartId = Guid.Parse("a1000000-0000-4000-8000-000000000006");
            var fireRatePropertyId = Guid.Parse("a1000000-0000-4000-8000-000000000011");
            var fireCorePropertyId = Guid.Parse("a1000000-0000-4000-8000-000000000012");
            var fireEdgePropertyId = Guid.Parse("a1000000-0000-4000-8000-000000000013");
            var planetId = Guid.Parse("a1000000-0000-4000-8000-000000000021");
            var countryId = Guid.Parse("a1000000-0000-4000-8000-000000000022");
            var areaId = Guid.Parse("a1000000-0000-4000-8000-000000000023");
            var roomId = Guid.Parse("a1000000-0000-4000-8000-000000000024");
            var inheritedRainId = Guid.Parse("a1000000-0000-4000-8000-000000000031");
            var roomRainOptOutId = Guid.Parse("a1000000-0000-4000-8000-000000000032");
            var cloudIds = new[]
            {
                Guid.Parse("a1000000-0000-4000-8000-000000000041"),
                Guid.Parse("a1000000-0000-4000-8000-000000000042"),
                Guid.Parse("a1000000-0000-4000-8000-000000000043")
            };

            var parent = new GameObject
            {
                ObjectId = parentId,
                Name = "Hearth",
                IsContainer = true,
                HideContainedObjects = false,
                Variables =
                [
                    new GamePropertyDefinition { Id = fireRatePropertyId, Name = "FireRate", DefaultValue = "0.65", ValueRestriction = GamePropertyValueRestriction.Numeric },
                    new GamePropertyDefinition { Id = fireCorePropertyId, Name = "FireCore", DefaultValue = "#FF6A00", ValueRestriction = GamePropertyValueRestriction.Unrestricted },
                    new GamePropertyDefinition { Id = fireEdgePropertyId, Name = "FireEdge", DefaultValue = "#FFC44D", ValueRestriction = GamePropertyValueRestriction.Unrestricted }
                ]
            };
            var relativePart = new GameObject
            {
                ObjectId = relativePartId,
                Name = "Flame emitter",
                IsPartOfParent = true,
                InheritParentCueCategories = ["Movement", "Scale", "Highlight", "Appearance", "Disappearance"],
                Placement = new StructuralPartPlacement
                {
                    Mode = StructuralPartPlacementKind.ParentRelative,
                    ParentRelativeOffsetX = 41.5,
                    ParentRelativeOffsetY = -13.25
                },
                ImageVariants =
                [
                    new ObjectImageVariant
                    {
                        VariantName = "default",
                        ImageLocalAlignmentOffsetX = 2.5,
                        ImageLocalAlignmentOffsetY = -1.25,
                        ImageLocalAlignmentRotationDegrees = 17,
                        IsDefault = true
                    }
                ],
                PointLight = new PointLight
                {
                    OffsetXPx = 3.25,
                    OffsetYPx = -4.5,
                    RadiusPx = 118,
                    DirectionDeg = 42,
                    Color = "#FF8A22",
                    IntensityScale = 0.8
                },
                ParticleEffect = new ParticleEffectAttachment
                {
                    EffectKey = fireRecipe.EffectKey,
                    OffsetXPx = 1.75,
                    OffsetYPx = -2.25,
                    Settings =
                    [
                        new ParticleEffectControlSettingDto
                        {
                            ControlKey = "EmissionRateMultiplier",
                            Value = 0d,
                            Binding = new ProjectGamePropertySourceReferenceDto { OwnerId = parentId, PropertyName = "FireRate" }
                        },
                        new ParticleEffectControlSettingDto
                        {
                            ControlKey = "SpawnRadiusMultiplier",
                            Binding = new ProjectGamePropertySourceReferenceDto { AnchorKey = "currentPhase", PropertyName = "WindSpeed" }
                        },
                        new ParticleEffectControlSettingDto
                        {
                            ControlKey = "Colors.Primary",
                            Value = "#FF6A00",
                            Binding = new ProjectGamePropertySourceReferenceDto { OwnerId = parentId, PropertyName = "FireCore" }
                        },
                        new ParticleEffectControlSettingDto
                        {
                            ControlKey = "Colors.Secondary",
                            Value = "#FFC44D",
                            Binding = new ProjectGamePropertySourceReferenceDto { OwnerId = parentId, PropertyName = "FireEdge" }
                        }
                    ]
                }
            };
            var roomCoordinatePart = new GameObject
            {
                ObjectId = roomCoordinatePartId,
                Name = "Smoke source",
                IsPartOfParent = true,
                InheritParentCueCategories = [],
                Placement = new StructuralPartPlacement
                {
                    Mode = StructuralPartPlacementKind.RoomCoordinates,
                    RoomCoordinateX = 312.75,
                    RoomCoordinateY = 188.5
                },
                ImageVariants =
                [
                    new ObjectImageVariant
                    {
                        VariantName = "default",
                        ImageLocalAlignmentOffsetX = -3.5,
                        ImageLocalAlignmentOffsetY = 4.25,
                        ImageLocalAlignmentRotationDegrees = -8,
                        IsDefault = true
                    }
                ],
                ParticleEffect = new ParticleEffectAttachment
                {
                    EffectKey = smokeRecipe.EffectKey,
                    OffsetXPx = -1.5,
                    OffsetYPx = 2.75,
                    Settings = [new ParticleEffectControlSettingDto { ControlKey = "EmissionRateMultiplier", Value = 0.4d }]
                }
            };
            var unsetInheritancePart = new GameObject
            {
                ObjectId = unsetInheritancePartId,
                Name = "Old unspecialized part",
                IsPartOfParent = true,
                Placement = new StructuralPartPlacement { Mode = StructuralPartPlacementKind.ParentRelative }
            };
            var optedOutPart = new GameObject
            {
                ObjectId = optedOutPartId,
                Name = "Parent-relative scale opt-out",
                IsPartOfParent = true,
                InheritParentCueCategories = [],
                Placement = new StructuralPartPlacement { Mode = StructuralPartPlacementKind.ParentRelative }
            };
            var movementOnlyPart = new GameObject
            {
                ObjectId = movementOnlyPartId,
                Name = "Movement without parent scaling",
                IsPartOfParent = true,
                InheritParentCueCategories = ["Movement"],
                Placement = new StructuralPartPlacement { Mode = StructuralPartPlacementKind.ParentRelative }
            };
            parent.ContainedObjects = [relativePart, roomCoordinatePart, unsetInheritancePart, optedOutPart, movementOnlyPart];

            var rainDefaults = new EnvironmentalEffectDefinition
            {
                Id = inheritedRainId,
                Name = "Rain",
                EffectKey = "particle.rain",
                Enabled = true,
                RenderOrder = 7,
                Settings = [new ParticleEffectControlSettingDto { ControlKey = "WindSpeedMultiplier", Value = 0.75d }]
            };
            var roomRainOptOut = new EnvironmentalEffectDefinition
            {
                Id = roomRainOptOutId,
                Name = "Rain",
                EffectKey = "particle.rain",
                Enabled = false,
                RenderOrder = 19
            };
            var clouds = new[]
            {
                new EnvironmentalEffectDefinition
                {
                    Id = cloudIds[0], Name = "Cloud north", EffectKey = cloudRecipe.EffectKey, Enabled = true, RenderOrder = 2,
                    Settings = [new ParticleEffectControlSettingDto { ControlKey = "CoverageMultiplier", Value = 0d }]
                },
                new EnvironmentalEffectDefinition
                {
                    Id = cloudIds[1], Name = "Cloud center", EffectKey = cloudRecipe.EffectKey, Enabled = true, RenderOrder = 5,
                    Settings = [new ParticleEffectControlSettingDto { ControlKey = "CoverageMultiplier", Value = 0.65d }]
                },
                new EnvironmentalEffectDefinition
                {
                    Id = cloudIds[2], Name = "Cloud south", EffectKey = cloudRecipe.EffectKey, Enabled = true, RenderOrder = 8,
                    Settings = [new ParticleEffectControlSettingDto
                    {
                        ControlKey = "CoverageMultiplier",
                        Value = 1.25d,
                        Binding = new ProjectGamePropertySourceReferenceDto { AnchorKey = "currentPhase", PropertyName = "WindSpeed" }
                    }]
                }
            };

            var room = new Room
            {
                Id = roomId,
                Name = "Hearth room",
                GameObjects = [parent],
                EnvironmentalEffects = [roomRainOptOut, .. clouds]
            };
            var area = new Area { Id = areaId, Name = "Courtyard", Rooms = [room], StartingRoomId = roomId };
            var country = new Country { Id = countryId, Name = "Northlands", Areas = [area], StartingAreaName = area.Name };
            var planet = new Planet { Id = planetId, Name = "Ember", Countries = [country], StartingCountryName = country.Name };
            var phaseProject = CreateGeneratedWindPhaseProject().Project;
            var project = new ProjectModel
            {
                Name = "ParticleHardening",
                StartingPlanetName = planet.Name,
                PhaseBooks = phaseProject.PhaseBooks,
                EnvironmentalEffects = [rainDefaults],
                ParticleEffectImageChoices = [new ParticleEffectImageChoice
                {
                    EffectKey = fireRecipe.EffectKey,
                    ImageSlot = "flame-tip",
                    AssetPath = Path.GetRelativePath(tempRoot, customFlameImage).Replace('\\', '/')
                }],
                Planets = [planet]
            };
            ScopeHierarchy.AttachParents(project);
            Assert.Same(parent, relativePart.ParentScope);
            Assert.Same(parent, roomCoordinatePart.ParentScope);

            var path = Path.Combine(tempRoot, "ParticleHardening.sbe.json");
            service.SaveProjectModel(path, project);
            var firstReopen = Assert.IsType<ProjectModel>(service.TryLoadProjectModel(path));
            ScopeHierarchy.AttachParents(firstReopen);
            var firstRoom = firstReopen.Planets.Single().Countries.Single().Areas.Single().Rooms.Single();
            var firstParent = Assert.Single(firstRoom.GameObjects);
            var firstRelativePart = Assert.Single(firstParent.ContainedObjects, child => child.ObjectId == relativePartId);
            var firstRoomCoordinatePart = Assert.Single(firstParent.ContainedObjects, child => child.ObjectId == roomCoordinatePartId);
            var firstUnsetInheritancePart = Assert.Single(firstParent.ContainedObjects, child => child.ObjectId == unsetInheritancePartId);
            Assert.Same(firstParent, firstRelativePart.ParentScope);
            Assert.Same(firstParent, firstRoomCoordinatePart.ParentScope);
            Assert.Equal(parentId, firstParent.ObjectId);
            Assert.Null(firstUnsetInheritancePart.InheritParentCueCategories);
            Assert.Empty(firstParent.ContainedObjects.Single(child => child.ObjectId == optedOutPartId).InheritParentCueCategories!);
            Assert.Equal(new[] { "Movement" }, firstParent.ContainedObjects.Single(child => child.ObjectId == movementOnlyPartId).InheritParentCueCategories);
            Assert.Equal(roomId, firstRoom.Id);
            Assert.Equal(fireRatePropertyId, firstParent.Variables.Single(variable => variable.Name == "FireRate").Id);
            Assert.Equal(new[] { "Appearance", "Disappearance", "Highlight", "Movement", "Scale" },
                firstRelativePart.InheritParentCueCategories!.OrderBy(static category => category, StringComparer.Ordinal));
            Assert.Equal(fireRecipe.EffectKey, firstRelativePart.ParticleEffect!.EffectKey);
            Assert.Equal(41.5, firstRelativePart.Placement.ParentRelativeOffsetX);
            Assert.Equal(-13.25, firstRelativePart.Placement.ParentRelativeOffsetY);
            Assert.Equal(17, firstRelativePart.ImageVariants.Single().ImageLocalAlignmentRotationDegrees);
            Assert.Equal(StructuralPartPlacementKind.RoomCoordinates, firstRoomCoordinatePart.Placement.Mode);
            Assert.Empty(firstRoomCoordinatePart.InheritParentCueCategories!);
            Assert.Equal(312.75, firstRoomCoordinatePart.Placement.RoomCoordinateX);
            Assert.Equal(188.5, firstRoomCoordinatePart.Placement.RoomCoordinateY);
            Assert.Equal(-8, firstRoomCoordinatePart.ImageVariants.Single().ImageLocalAlignmentRotationDegrees);
            Assert.Equal("art/custom-flame.png", firstReopen.ParticleEffectImageChoices.Single().AssetPath);

            service.SaveProjectModel(path, firstReopen);
            var reopenedAgain = Assert.IsType<ProjectModel>(service.TryLoadProjectModel(path));
            ScopeHierarchy.AttachParents(reopenedAgain);
            var reloadedRoom = reopenedAgain.Planets.Single().Countries.Single().Areas.Single().Rooms.Single();
            var reloadedParent = Assert.Single(reloadedRoom.GameObjects);
            var reloadedFlame = Assert.Single(reloadedParent.ContainedObjects, child => child.ObjectId == relativePartId);
            var reloadedSmoke = Assert.Single(reloadedParent.ContainedObjects, child => child.ObjectId == roomCoordinatePartId);
            var reloadedUnsetInheritancePart = Assert.Single(reloadedParent.ContainedObjects, child => child.ObjectId == unsetInheritancePartId);
            var reloadedRain = Assert.Single(reloadedRoom.EnvironmentalEffects, effect => effect.Name == "Rain");
            Assert.Equal(roomRainOptOutId, reloadedRain.Id);
            Assert.False(reloadedRain.Enabled);
            Assert.Empty(reloadedRain.Settings);
            Assert.Null(reloadedRain.EnabledBinding);
            Assert.Equal(inheritedRainId, Assert.Single(reopenedAgain.EnvironmentalEffects, effect => effect.Name == "Rain").Id);
            Assert.Equal(3, reloadedRoom.EnvironmentalEffects.Count(effect => effect.EffectKey == cloudRecipe.EffectKey));
            Assert.Equal(3, reloadedRoom.EnvironmentalEffects.Where(effect => effect.EffectKey == cloudRecipe.EffectKey).Select(effect => effect.Id).Distinct().Count());
            Assert.Equal(0d, ReadNumber(reloadedRoom.EnvironmentalEffects.Single(effect => effect.Id == cloudIds[0]).Settings.Single().Value));
            Assert.Equal(0d, ReadNumber(reloadedFlame.ParticleEffect!.Settings.Single(setting => setting.ControlKey == "EmissionRateMultiplier").Value));
            Assert.Equal("WindSpeed", reloadedFlame.ParticleEffect.Settings.Single(setting => setting.ControlKey == "SpawnRadiusMultiplier").Binding!.PropertyName);
            Assert.Equal(parentId, reloadedFlame.ParticleEffect.Settings.Single(setting => setting.ControlKey == "Colors.Primary").Binding!.OwnerId);
            Assert.Equal("#FFC44D", ReadText(reloadedFlame.ParticleEffect.Settings.Single(setting => setting.ControlKey == "Colors.Secondary").Value));
            Assert.Equal("particle.campfire.smoke", reloadedSmoke.ParticleEffect!.EffectKey);
            Assert.Equal(new[] { "Appearance", "Disappearance", "Highlight", "Movement", "Scale" },
                reloadedFlame.InheritParentCueCategories!.OrderBy(static category => category, StringComparer.Ordinal));
            Assert.Empty(reloadedSmoke.InheritParentCueCategories!);
            Assert.Null(reloadedUnsetInheritancePart.InheritParentCueCategories);
            Assert.Empty(reloadedParent.ContainedObjects.Single(child => child.ObjectId == optedOutPartId).InheritParentCueCategories!);
            Assert.Equal(new[] { "Movement" }, reloadedParent.ContainedObjects.Single(child => child.ObjectId == movementOnlyPartId).InheritParentCueCategories);

            service.ExportCleanProjectV1(path, reopenedAgain);
            var runtimeRoot = Path.Combine(tempRoot, "GameRuntimeJson");
            var runtimeProjectPath = Path.Combine(runtimeRoot, "ParticleHardening.sbr.runtime.json");
            var runtimeRoomPath = Path.Combine(runtimeRoot, "Room", roomId.ToString("D").ToUpperInvariant() + ".runtime.json");
            var runtimeParentPath = Path.Combine(runtimeRoot, "GameObject", parentId.ToString("D").ToUpperInvariant() + ".runtime.json");
            using var runtimeProject = JsonDocument.Parse(File.ReadAllText(runtimeProjectPath));
            using var runtimeRoom = JsonDocument.Parse(File.ReadAllText(runtimeRoomPath));
            using var runtimeParent = JsonDocument.Parse(File.ReadAllText(runtimeParentPath));

            using var runtimePlanet = JsonDocument.Parse(File.ReadAllText(Path.Combine(runtimeRoot, "Planet", planetId.ToString("D").ToUpperInvariant() + ".runtime.json")));
            using var runtimeCountry = JsonDocument.Parse(File.ReadAllText(Path.Combine(runtimeRoot, "Country", countryId.ToString("D").ToUpperInvariant() + ".runtime.json")));
            using var runtimeArea = JsonDocument.Parse(File.ReadAllText(Path.Combine(runtimeRoot, "Area", areaId.ToString("D").ToUpperInvariant() + ".runtime.json")));
            Assert.Equal(planetId, runtimePlanet.RootElement.GetProperty("Id").GetGuid());
            Assert.Equal(countryId, runtimeCountry.RootElement.GetProperty("Id").GetGuid());
            Assert.Equal(areaId, runtimeArea.RootElement.GetProperty("Id").GetGuid());
            Assert.Equal(roomId, runtimeRoom.RootElement.GetProperty("Id").GetGuid());
            Assert.Contains(parentId, runtimeRoom.RootElement.GetProperty("gameObjectIds").EnumerateArray().Select(value => value.GetGuid()));

            var cleanParent = runtimeParent.RootElement;
            var cleanParts = cleanParent.GetProperty("containedObjects").EnumerateArray().ToList();
            var cleanFlame = Assert.Single(cleanParts, child => child.GetProperty("Id").GetGuid() == relativePartId);
            var cleanSmoke = Assert.Single(cleanParts, child => child.GetProperty("Id").GetGuid() == roomCoordinatePartId);
            var cleanUnsetInheritancePart = Assert.Single(cleanParts, child => child.GetProperty("Id").GetGuid() == unsetInheritancePartId);
            Assert.Equal(parentId.ToString(), cleanFlame.GetProperty("designTimeParentObjectId").GetString());
            Assert.Equal(parentId.ToString(), cleanSmoke.GetProperty("designTimeParentObjectId").GetString());
            Assert.False(cleanUnsetInheritancePart.TryGetProperty("inheritParentCueCategories", out _));
            var cleanOptedOutPart = Assert.Single(cleanParts, child => child.GetProperty("Id").GetGuid() == optedOutPartId);
            Assert.Equal("ParentRelative", cleanOptedOutPart.GetProperty("partPlacementMode").GetString());
            Assert.Empty(cleanOptedOutPart.GetProperty("inheritParentCueCategories").EnumerateArray());
            var cleanMovementOnlyPart = Assert.Single(cleanParts, child => child.GetProperty("Id").GetGuid() == movementOnlyPartId);
            Assert.Equal("ParentRelative", cleanMovementOnlyPart.GetProperty("partPlacementMode").GetString());
            Assert.Equal(new[] { "Movement" }, cleanMovementOnlyPart.GetProperty("inheritParentCueCategories").EnumerateArray().Select(value => value.GetString()));
            Assert.Equal("ParentRelative", cleanFlame.GetProperty("partPlacementMode").GetString());
            Assert.Equal(new[] { "Appearance", "Disappearance", "Highlight", "Movement", "Scale" },
                cleanFlame.GetProperty("inheritParentCueCategories").EnumerateArray().Select(value => value.GetString())
                    .OrderBy(static category => category, StringComparer.Ordinal));
            Assert.Equal(parentId, cleanParent.GetProperty("Id").GetGuid());
            Assert.Equal(41.5, cleanFlame.GetProperty("parentRelativeOffsetX").GetDouble());
            Assert.Equal(-13.25, cleanFlame.GetProperty("parentRelativeOffsetY").GetDouble());
            Assert.Equal(17, cleanFlame.GetProperty("imageVariants")[0].GetProperty("imageLocalAlignmentRotationDegrees").GetDouble());
            Assert.Equal(2.5, cleanFlame.GetProperty("imageVariants")[0].GetProperty("imageLocalAlignmentOffsetX").GetDouble());
            Assert.Equal(-1.25, cleanFlame.GetProperty("imageVariants")[0].GetProperty("imageLocalAlignmentOffsetY").GetDouble());
            Assert.Equal("RoomCoordinates", cleanSmoke.GetProperty("partPlacementMode").GetString());
            Assert.Empty(cleanSmoke.GetProperty("inheritParentCueCategories").EnumerateArray());
            Assert.Equal(312.75, cleanSmoke.GetProperty("partRoomCoordinateX").GetDouble());
            Assert.Equal(188.5, cleanSmoke.GetProperty("partRoomCoordinateY").GetDouble());
            Assert.Equal(-8, cleanSmoke.GetProperty("imageVariants")[0].GetProperty("imageLocalAlignmentRotationDegrees").GetDouble());
            Assert.Equal(-3.5, cleanSmoke.GetProperty("imageVariants")[0].GetProperty("imageLocalAlignmentOffsetX").GetDouble());
            Assert.Equal(4.25, cleanSmoke.GetProperty("imageVariants")[0].GetProperty("imageLocalAlignmentOffsetY").GetDouble());

            var cleanPointLight = cleanFlame.GetProperty("pointLight");
            Assert.Equal(3.25, cleanPointLight.GetProperty("offsetXPx").GetDouble());
            Assert.Equal(-4.5, cleanPointLight.GetProperty("offsetYPx").GetDouble());
            Assert.Equal(118, cleanPointLight.GetProperty("radiusPx").GetDouble());
            Assert.Equal("#FF8A22", cleanPointLight.GetProperty("color").GetString());

            var fireEffect = cleanFlame.GetProperty("particleEffect");
            Assert.Equal(fireRecipe.EffectKey, fireEffect.GetProperty("effectKey").GetString());
            Assert.Equal(1.75, fireEffect.GetProperty("offsetXPx").GetDouble());
            Assert.Equal(-2.25, fireEffect.GetProperty("offsetYPx").GetDouble());
            var fireSettings = fireEffect.GetProperty("settings").EnumerateArray().ToDictionary(setting => setting.GetProperty("controlKey").GetString()!);
            Assert.Equal(0d, fireSettings["EmissionRateMultiplier"].GetProperty("value").GetDouble());
            Assert.Equal(parentId, fireSettings["EmissionRateMultiplier"].GetProperty("binding").GetProperty("ownerId").GetGuid());
            Assert.Equal("FireRate", fireSettings["EmissionRateMultiplier"].GetProperty("binding").GetProperty("propertyName").GetString());
            Assert.False(fireSettings["EmissionRateMultiplier"].GetProperty("binding").TryGetProperty("computation", out _));
            Assert.False(fireSettings.ContainsKey("LifetimeMultiplier"));
            Assert.Equal("currentPhase", fireSettings["SpawnRadiusMultiplier"].GetProperty("binding").GetProperty("anchorKey").GetString());
            Assert.Equal("WindSpeed", fireSettings["SpawnRadiusMultiplier"].GetProperty("binding").GetProperty("propertyName").GetString());
            Assert.False(fireSettings["SpawnRadiusMultiplier"].TryGetProperty("value", out _));
            Assert.Equal("#FF6A00", fireSettings["Colors.Primary"].GetProperty("value").GetString());
            Assert.Equal("FireCore", fireSettings["Colors.Primary"].GetProperty("binding").GetProperty("propertyName").GetString());
            Assert.Equal("#FFC44D", fireSettings["Colors.Secondary"].GetProperty("value").GetString());
            Assert.Equal("FireEdge", fireSettings["Colors.Secondary"].GetProperty("binding").GetProperty("propertyName").GetString());
            var cleanProperties = cleanParent.GetProperty("gameProperties").EnumerateArray().ToList();
            Assert.All(cleanProperties, property => Assert.False(property.TryGetProperty("computation", out _)));
            Assert.Equal(fireRatePropertyId, Assert.Single(cleanProperties, property => property.GetProperty("name").GetString() == "FireRate").GetProperty("id").GetGuid());
            Assert.Equal(fireCorePropertyId, Assert.Single(cleanProperties, property => property.GetProperty("name").GetString() == "FireCore").GetProperty("id").GetGuid());
            Assert.Equal(fireEdgePropertyId, Assert.Single(cleanProperties, property => property.GetProperty("name").GetString() == "FireEdge").GetProperty("id").GetGuid());

            var projectRain = Assert.Single(runtimeProject.RootElement.GetProperty("environmentalEffects").EnumerateArray(), effect => effect.GetProperty("name").GetString() == "Rain");
            Assert.Equal(inheritedRainId, projectRain.GetProperty("id").GetGuid());
            Assert.True(projectRain.GetProperty("enabled").GetBoolean());
            Assert.Equal(0.75, projectRain.GetProperty("settings")[0].GetProperty("value").GetDouble());
            var roomEffects = runtimeRoom.RootElement.GetProperty("environmentalEffects").EnumerateArray().ToList();
            var cleanRainOptOut = Assert.Single(roomEffects, effect => effect.GetProperty("name").GetString() == "Rain");
            Assert.Equal(roomRainOptOutId, cleanRainOptOut.GetProperty("id").GetGuid());
            Assert.False(cleanRainOptOut.GetProperty("enabled").GetBoolean());
            Assert.False(cleanRainOptOut.TryGetProperty("settings", out _));
            var cleanClouds = roomEffects.Where(effect => effect.GetProperty("effectKey").GetString() == cloudRecipe.EffectKey).ToList();
            Assert.Equal(3, cleanClouds.Count);
            Assert.Equal(cloudIds.OrderBy(id => id), cleanClouds.Select(effect => effect.GetProperty("id").GetGuid()).OrderBy(id => id));
            Assert.Equal(new[] { 0d, 0.65d, 1.25d }, cleanClouds.Select(effect => effect.GetProperty("settings")[0].GetProperty("value").GetDouble()).OrderBy(value => value));
            Assert.Equal("currentPhase", Assert.Single(cleanClouds, effect => effect.GetProperty("id").GetGuid() == cloudIds[2])
                .GetProperty("settings")[0].GetProperty("binding").GetProperty("anchorKey").GetString());
            Assert.Equal(new[] { "Cloud center", "Cloud north", "Cloud south" }, cleanClouds
                .Select(effect => effect.GetProperty("name").GetString())
                .OrderBy(name => name, StringComparer.Ordinal));
            var cleanSmokeEffect = cleanSmoke.GetProperty("particleEffect");
            Assert.Equal(smokeRecipe.EffectKey, cleanSmokeEffect.GetProperty("effectKey").GetString());
            Assert.Equal(0.4, cleanSmokeEffect.GetProperty("settings")[0].GetProperty("value").GetDouble());

            var choices = runtimeProject.RootElement.GetProperty("particleEffectImageChoices").EnumerateArray().ToList();
            var choice = Assert.Single(choices);
            Assert.Equal(fireRecipe.EffectKey, choice.GetProperty("effectKey").GetString());
            Assert.Equal("flame-tip", choice.GetProperty("imageSlot").GetString());
            var exportedImagePath = choice.GetProperty("assetPath").GetString()!;
            Assert.False(Path.IsPathRooted(exportedImagePath));
            Assert.StartsWith("assets/images/_shared/", exportedImagePath, StringComparison.Ordinal);
            var stagedImage = Path.Combine(runtimeRoot, exportedImagePath.Replace('/', Path.DirectorySeparatorChar));
            Assert.Equal(SHA256.HashData(imageBytes), SHA256.HashData(File.ReadAllBytes(stagedImage)));

            using var manifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(runtimeRoot, "assets", "assets-manifest.json")));
            var imageManifest = Assert.Single(manifest.RootElement.GetProperty("images").EnumerateArray());
            Assert.Equal(exportedImagePath, imageManifest.GetProperty("exportedPath").GetString());
            Assert.Equal(Convert.ToHexString(SHA256.HashData(imageBytes)), imageManifest.GetProperty("sha256").GetString(), ignoreCase: true);
            Assert.Contains(imageManifest.GetProperty("references").EnumerateArray().Select(value => value.GetString()),
                value => value == $"particle-effect:{fireRecipe.EffectKey}:image-slot:flame-tip:choice:0");
            Assert.Empty(manifest.RootElement.GetProperty("unresolvedSources").EnumerateArray());
        }
        finally
        {
            if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, recursive: true);
        }
    }

    private static ObjectBasicPropertiesEditRequest CreateSettingsRequest(
        bool isPartOfParent,
        StructuralPartPlacement placement,
        IReadOnlyList<string>? inheritParentCueCategories)
    {
        return new ObjectBasicPropertiesEditRequest(
            "Child", "", "", false, 1, false, 1, false, 1,
            false, false, false, false, false, false, false, false, false, 1, "GroupedStack",
            false, false, "AllRequired", 1, [], Array.Empty<GameObjectSelectionOption>(), "",
            IsPartOfParent: isPartOfParent,
            StructuralPartPlacement: placement,
            InheritParentCueCategories: inheritParentCueCategories);
    }

    private static (ProjectModel Project, PhaseNode Page) CreateGeneratedWindPhaseProject()
    {
        var book = new PhaseNode { Tier = PhaseTier.Book, PhaseKey = "Book", DisplayName = "Book" };
        var chapter = new PhaseNode { Tier = PhaseTier.Chapter, PhaseKey = "Chapter", DisplayName = "Chapter" };
        var page = new PhaseNode
        {
            Tier = PhaseTier.Page,
            PhaseKey = "Page",
            DisplayName = "Page",
            WindSpeed = 18,
            WindDirection = 90
        };
        Assert.True(book.AddChildScope(chapter));
        Assert.True(chapter.AddChildScope(page));
        var project = new ProjectModel { PhaseBooks = [book] };
        return (project, page);
    }

    private static double ReadNumber(object? value) => value switch
    {
        System.Text.Json.JsonElement element => element.GetDouble(),
        IConvertible convertible => convertible.ToDouble(System.Globalization.CultureInfo.InvariantCulture),
        _ => throw new InvalidOperationException($"Expected numeric setting, got {value?.GetType().Name ?? "null"}.")
    };

    private static string? ReadText(object? value) => value switch
    {
        System.Text.Json.JsonElement element when element.ValueKind == System.Text.Json.JsonValueKind.String => element.GetString(),
        string text => text,
        _ => null
    };
}
