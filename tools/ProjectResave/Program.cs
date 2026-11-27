using System.Text.Json;
using StoryboardDesigner.App.Services;

// Headless batch re-save for Designer projects (Movable Feature Consistency M7).
// Runs the Designer's own JsonExportService load -> save -> clean export path; no WPF.
//
// Usage: ProjectResave [--what-if] [--continue-on-error] [--report <file.json>] <project.sbe.json>...

var projectPaths = new List<string>();
var whatIf = false;
var continueOnError = false;
string? reportPath = null;

for (var index = 0; index < args.Length; index++)
{
    var arg = args[index];
    switch (arg.ToLowerInvariant())
    {
        case "--what-if":
            whatIf = true;
            break;
        case "--continue-on-error":
            continueOnError = true;
            break;
        case "--report":
            if (index + 1 >= args.Length)
            {
                Console.Error.WriteLine("--report needs a file path.");
                return 2;
            }

            reportPath = args[++index];
            break;
        case "-h":
        case "--help":
            PrintUsage();
            return 0;
        default:
            if (arg.StartsWith("--", StringComparison.Ordinal))
            {
                Console.Error.WriteLine($"Unknown option: {arg}");
                PrintUsage();
                return 2;
            }

            projectPaths.Add(arg);
            break;
    }
}

if (projectPaths.Count == 0)
{
    PrintUsage();
    return 2;
}

ProjectResaveService.PrepareEnvironmentLikeDesigner();
var service = new ProjectResaveService();
var reports = new List<ProjectResaveReport>();
var failed = 0;

foreach (var projectPath in projectPaths)
{
    Console.WriteLine($"== {(whatIf ? "[WhatIf] " : string.Empty)}{Path.GetFullPath(projectPath)}");
    ProjectResaveReport report;
    try
    {
        report = service.Resave(projectPath, new ProjectResaveOptions(whatIf));
    }
    catch (Exception ex)
    {
        report = new ProjectResaveReport(Path.GetFullPath(projectPath), false, whatIf, [], [], [$"Unexpected failure: {ex}"], null);
    }

    reports.Add(report);
    foreach (var diagnostic in report.LoadDiagnostics)
    {
        Console.WriteLine($"   load: {diagnostic}");
    }

    foreach (var error in report.Errors)
    {
        Console.WriteLine($"   ERROR: {error}");
    }

    Console.WriteLine($"   {(whatIf ? "would change" : "changed")}: {report.ChangedFiles.Count} file(s)");
    foreach (var change in report.ChangedFiles)
    {
        Console.WriteLine($"     {change}");
    }

    Console.WriteLine(report.Succeeded ? "   PASS" : "   FAIL");
    if (!report.Succeeded)
    {
        failed++;
        if (!continueOnError)
        {
            Console.WriteLine("Stopping at the first failed project (use --continue-on-error to keep going).");
            break;
        }
    }
}

if (reportPath is not null)
{
    var fullReportPath = Path.GetFullPath(reportPath);
    Directory.CreateDirectory(Path.GetDirectoryName(fullReportPath)!);
    File.WriteAllText(fullReportPath, JsonSerializer.Serialize(reports, new JsonSerializerOptions { WriteIndented = true }));
    Console.WriteLine($"Report written to {fullReportPath}");
}

Console.WriteLine($"Done: {reports.Count - failed} succeeded, {failed} failed, {projectPaths.Count - reports.Count} not run.");
return failed == 0 ? 0 : 1;

static void PrintUsage()
{
    Console.WriteLine("Usage: ProjectResave [--what-if] [--continue-on-error] [--report <file.json>] <project.sbe.json>...");
}
