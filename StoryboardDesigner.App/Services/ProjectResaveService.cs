using System.IO;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using StoryboardDesigner.App.Models;
using StoryboardDesigner.App.ViewModels;

namespace StoryboardDesigner.App.Services;

/// <summary>
/// Options for one <see cref="ProjectResaveService"/> run.
/// </summary>
/// <param name="WhatIf">
/// When <see langword="true"/>, the project is loaded, saved and exported inside an isolated
/// temporary copy and only the would-be changes are reported; nothing in the real project or
/// runtime export folder is written.
/// </param>
public sealed record ProjectResaveOptions(bool WhatIf = false);

/// <summary>
/// The outcome of re-saving one project through the Designer's load → save → clean export path.
/// </summary>
/// <param name="ProjectFilePath">Full path of the <c>*.sbe.json</c> project file.</param>
/// <param name="Succeeded">Whether load, save and export all completed.</param>
/// <param name="WhatIf">Whether this was a report-only run.</param>
/// <param name="ChangedFiles">Files added, modified or removed (absolute paths in the real project or export folder), each prefixed with <c>A</c>, <c>M</c> or <c>D</c>.</param>
/// <param name="LoadDiagnostics">Load-time findings, such as legacy Movable values migrated or rotations snapped.</param>
/// <param name="Errors">Load, save or export errors. Non-empty when <paramref name="Succeeded"/> is <see langword="false"/>.</param>
/// <param name="RuntimeExportFolder">The real runtime export folder for the project, when it could be resolved.</param>
public sealed record ProjectResaveReport(
    string ProjectFilePath,
    bool Succeeded,
    bool WhatIf,
    IReadOnlyList<string> ChangedFiles,
    IReadOnlyList<string> LoadDiagnostics,
    IReadOnlyList<string> Errors,
    string? RuntimeExportFolder);

/// <summary>
/// Re-saves Designer projects headlessly through the same <see cref="JsonExportService"/> load →
/// save → clean export path the Designer shell uses when a project is opened, saved and exported
/// (Movable Feature Consistency M7). It never edits project JSON by hand.
/// </summary>
public sealed class ProjectResaveService
{
    private static readonly Regex EnvironmentVariableToken = new("%([A-Za-z_][A-Za-z0-9_]*)%", RegexOptions.Compiled);
    private static readonly string[] GeneratedFolderNames = ["GameRuntimeJson", "GameExportedJson", "Variants"];

    private readonly Func<JsonExportService> _serviceFactory;

    /// <summary>Creates the service with the default <see cref="JsonExportService"/>.</summary>
    public ProjectResaveService()
        : this(static () => new JsonExportService())
    {
    }

    internal ProjectResaveService(Func<JsonExportService> serviceFactory)
    {
        _serviceFactory = serviceFactory;
    }

    /// <summary>
    /// Loads the process environment the way the Designer shell does at startup, so
    /// user-level variables such as <c>STORYBOARD_ASSET_SOURCE_ROOT</c> resolve identically.
    /// </summary>
    public static void PrepareEnvironmentLikeDesigner()
    {
        UserEnvironmentVariableRefreshService.RefreshMissingProcessVariables();
    }

    /// <summary>Re-saves one project and reports what changed.</summary>
    public ProjectResaveReport Resave(string projectFilePath, ProjectResaveOptions? options = null)
    {
        options ??= new ProjectResaveOptions();
        var fullProjectPath = Path.GetFullPath(projectFilePath);
        var diagnostics = new List<string>();
        var errors = new List<string>();
        string? realRuntimeFolder = null;

        ProjectResaveReport Fail(string message)
        {
            errors.Add(message);
            return new ProjectResaveReport(fullProjectPath, false, options.WhatIf, Array.Empty<string>(), diagnostics, errors, realRuntimeFolder);
        }

        if (!fullProjectPath.EndsWith(".sbe.json", StringComparison.OrdinalIgnoreCase))
        {
            return Fail("Project path must be a *.sbe.json file.");
        }

        if (!File.Exists(fullProjectPath))
        {
            return Fail($"Project file does not exist: {fullProjectPath}");
        }

        var realProjectFolder = Path.GetDirectoryName(fullProjectPath)!;
        var authoringFiles = EnumerateAuthoringJsonFiles(realProjectFolder).ToList();

        var missingVariables = FindUndefinedEnvironmentVariables(authoringFiles, realProjectFolder);
        if (missingVariables.Count > 0)
        {
            foreach (var missing in missingVariables)
            {
                errors.Add(missing);
            }

            return Fail("Environment variables used by the project are not defined. Define them as the Designer sees them (user environment) and retry.");
        }

        var legacyMovableCount = CountLegacyMovableObjects(authoringFiles);
        if (legacyMovableCount > 0)
        {
            diagnostics.Add($"Migrated legacy appearance.isMovable/isMovableDefaultValue to the top-level fields on {legacyMovableCount} object(s).");
        }

        string? runtimeExpression;
        try
        {
            runtimeExpression = _serviceFactory().TryLoadProjectModel(fullProjectPath)?.RuntimeExportDirectory;
            realRuntimeFolder = RuntimeExportDestinationResolver.Resolve(fullProjectPath, runtimeExpression);
        }
        catch (Exception ex)
        {
            return Fail($"Load failed: {ex.Message}");
        }

        var runtimeIsInsideProject = IsSameOrNested(realRuntimeFolder, realProjectFolder);
        var before = Snapshot(realProjectFolder, runtimeIsInsideProject ? null : realRuntimeFolder);

        string? tempRoot = null;
        try
        {
            string workProjectPath;
            string? isolatedRuntimeFolder = null;
            if (options.WhatIf)
            {
                tempRoot = Path.Combine(Path.GetTempPath(), "StoryboardDesigner.ProjectResave", Guid.NewGuid().ToString("N"));
                var workProjectFolder = Path.Combine(tempRoot, Path.GetFileName(realProjectFolder));
                CopyDirectory(realProjectFolder, workProjectFolder);
                workProjectPath = Path.Combine(workProjectFolder, Path.GetFileName(fullProjectPath));
                if (!runtimeIsInsideProject)
                {
                    isolatedRuntimeFolder = Path.Combine(tempRoot, "runtime");
                    if (Directory.Exists(realRuntimeFolder))
                    {
                        CopyDirectory(realRuntimeFolder, isolatedRuntimeFolder);
                    }
                }
            }
            else
            {
                workProjectPath = fullProjectPath;
            }

            var runResult = RunDesignerPipeline(workProjectPath, isolatedRuntimeFolder, diagnostics, errors);
            if (!runResult)
            {
                return new ProjectResaveReport(fullProjectPath, false, options.WhatIf, Array.Empty<string>(), diagnostics, errors, realRuntimeFolder);
            }

            var after = options.WhatIf
                ? Snapshot(Path.GetDirectoryName(workProjectPath)!, isolatedRuntimeFolder)
                : Snapshot(realProjectFolder, runtimeIsInsideProject ? null : realRuntimeFolder);
            var changes = Diff(before, after, realProjectFolder, realRuntimeFolder);
            return new ProjectResaveReport(fullProjectPath, true, options.WhatIf, changes, diagnostics, errors, realRuntimeFolder);
        }
        finally
        {
            if (tempRoot is not null && Directory.Exists(tempRoot))
            {
                try
                {
                    Directory.Delete(tempRoot, recursive: true);
                }
                catch (IOException)
                {
                }
            }
        }
    }

    /// <summary>
    /// The Designer's open → save → export sequence (MainWindowViewModel.OpenProject, then
    /// SaveProject with its runtime export), without the WPF shell.
    /// </summary>
    private bool RunDesignerPipeline(string projectFilePath, string? runtimeFolderOverride, List<string> diagnostics, List<string> errors)
    {
        var service = _serviceFactory();
        ProjectModel? project;
        try
        {
            project = service.TryLoadProjectModel(projectFilePath);
        }
        catch (Exception ex)
        {
            errors.Add($"Load failed: {ex.Message}");
            return false;
        }

        if (project is null)
        {
            errors.Add("Load failed: the project root or global node is missing or invalid.");
            return false;
        }

        var snapped = MainWindowViewModel.SnapNonCardinalRoomObjectRotationsToQuarterTurns(project);
        if (snapped > 0)
        {
            diagnostics.Add($"Snapped {snapped} room object rotation value(s) to cardinal quarter-turn angles.");
        }

        ScopeHierarchy.AttachParents(project);

        try
        {
            service.SaveProjectModel(projectFilePath, project);
        }
        catch (Exception ex)
        {
            errors.Add($"Save failed: {ex.Message}");
            return false;
        }

        var originalRuntimeExpression = project.RuntimeExportDirectory;
        try
        {
            if (runtimeFolderOverride is not null)
            {
                // Report-only runs keep the export inside the isolated copy. The setting was
                // already saved unchanged above, so this redirect is never persisted.
                project.RuntimeExportDirectory = runtimeFolderOverride;
            }

            service.ExportCleanProjectV1(projectFilePath, project);
        }
        catch (Exception ex)
        {
            errors.Add($"Export failed: {ex.Message}");
            return false;
        }
        finally
        {
            project.RuntimeExportDirectory = originalRuntimeExpression;
        }

        return true;
    }

    private static IEnumerable<string> EnumerateAuthoringJsonFiles(string projectFolder)
    {
        foreach (var path in Directory.EnumerateFiles(projectFolder, "*.json", SearchOption.AllDirectories))
        {
            var segments = Path.GetRelativePath(projectFolder, path)
                .Split([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar], StringSplitOptions.RemoveEmptyEntries);
            if (segments.Any(segment => GeneratedFolderNames.Contains(segment, StringComparer.OrdinalIgnoreCase)))
            {
                continue;
            }

            yield return path;
        }
    }

    private static List<string> FindUndefinedEnvironmentVariables(IEnumerable<string> files, string projectFolder)
    {
        var missing = new SortedDictionary<string, SortedSet<string>>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in files)
        {
            foreach (Match match in EnvironmentVariableToken.Matches(File.ReadAllText(file)))
            {
                var name = match.Groups[1].Value;
                if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(name)))
                {
                    continue;
                }

                if (!missing.TryGetValue(name, out var users))
                {
                    users = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
                    missing[name] = users;
                }

                users.Add(Path.GetRelativePath(projectFolder, file));
            }
        }

        return missing
            .Select(pair => $"%{pair.Key}% is not defined (used by {string.Join(", ", pair.Value.Take(5))}{(pair.Value.Count > 5 ? $" and {pair.Value.Count - 5} more" : string.Empty)}).")
            .ToList();
    }

    private static int CountLegacyMovableObjects(IEnumerable<string> files)
    {
        var total = 0;
        foreach (var file in files)
        {
            MovableFeatureLegacyMigration.Migrate(File.ReadAllText(file), out var count);
            total += count;
        }

        return total;
    }

    private static Dictionary<string, string> Snapshot(string projectFolder, string? externalRuntimeFolder)
    {
        var snapshot = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        void Add(string root, string prefix)
        {
            if (!Directory.Exists(root))
            {
                return;
            }

            foreach (var file in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories))
            {
                snapshot[prefix + Path.GetRelativePath(root, file)] = HashFile(file);
            }
        }

        Add(projectFolder, "project|");
        if (externalRuntimeFolder is not null)
        {
            Add(externalRuntimeFolder, "runtime|");
        }

        return snapshot;
    }

    private static List<string> Diff(
        IReadOnlyDictionary<string, string> before,
        IReadOnlyDictionary<string, string> after,
        string realProjectFolder,
        string realRuntimeFolder)
    {
        string ToRealPath(string key)
        {
            var separator = key.IndexOf('|');
            var prefix = key[..separator];
            var relative = key[(separator + 1)..];
            return Path.Combine(prefix == "runtime" ? realRuntimeFolder : realProjectFolder, relative);
        }

        var changes = new List<string>();
        foreach (var (key, hash) in after)
        {
            if (!before.TryGetValue(key, out var previous))
            {
                changes.Add($"A {ToRealPath(key)}");
            }
            else if (!string.Equals(previous, hash, StringComparison.Ordinal))
            {
                changes.Add($"M {ToRealPath(key)}");
            }
        }

        changes.AddRange(before.Keys.Where(key => !after.ContainsKey(key)).Select(key => $"D {ToRealPath(key)}"));
        return changes.OrderBy(static change => change[2..], StringComparer.OrdinalIgnoreCase).ToList();
    }

    private static string HashFile(string path)
    {
        using var stream = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(stream));
    }

    private static void CopyDirectory(string source, string destination)
    {
        Directory.CreateDirectory(destination);
        foreach (var file in Directory.EnumerateFiles(source))
        {
            File.Copy(file, Path.Combine(destination, Path.GetFileName(file)), overwrite: true);
        }

        foreach (var child in Directory.EnumerateDirectories(source))
        {
            CopyDirectory(child, Path.Combine(destination, Path.GetFileName(child)));
        }
    }

    private static bool IsSameOrNested(string path, string root)
    {
        var relative = Path.GetRelativePath(Path.GetFullPath(root), Path.GetFullPath(path));
        return relative == "." || (!Path.IsPathRooted(relative)
            && relative != ".."
            && !relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal)
            && !relative.StartsWith(".." + Path.AltDirectorySeparatorChar, StringComparison.Ordinal));
    }
}
