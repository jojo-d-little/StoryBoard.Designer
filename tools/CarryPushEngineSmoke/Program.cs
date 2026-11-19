using System.Text.Json;
using Storyboard.Shared.GameManager;
using Storyboard.Shared.HostContracts;
using Storyboard.Shared.RuntimeContracts.Enums;

if (args.Length < 2)
{
    Console.Error.WriteLine("Usage: CarryPushEngineSmoke <runtime-project.sbr.runtime.json> <command> [player-x] [player-y]");
    return 64;
}

var projectPath = args[0];
var command = args[1];
var clients = RuntimeHostManagerFactory.Create();
var debugger = clients.RuntimeGameDebugger;
var loaded = debugger.LoadGameRuntimeProject(projectPath);
if (!loaded.Success)
{
    Console.WriteLine(JsonSerializer.Serialize(new { Loaded = false, loaded.Diagnostics }, new JsonSerializerOptions { WriteIndented = true }));
    return 1;
}

if (args.Length >= 4)
{
    var playerId = Guid.Parse("10000000-0000-0000-0000-000000000002");
    var xSet = debugger.TrySetVariable(playerId, "positionX", args[2], out var xError);
    var ySet = debugger.TrySetVariable(playerId, "positionY", args[3], out var yError);
    if (!xSet || !ySet)
    {
        Console.WriteLine(JsonSerializer.Serialize(new { Loaded = true, PositionSetupFailed = true, xError, yError }));
        return 3;
    }
}

var requestContext = new HostRequestContext { CorrelationId = $"carry-push-smoke-{Guid.NewGuid():N}" };
var result = clients.RuntimeGameManagerThinClient.ProcessCommand(requestContext, command, GameDiagnosticsLevel.Medium);
HostProcessCommandResult? clarificationResult = null;
if (result.PendingClarification is { } pending)
{
    var selected = pending.Candidates.FirstOrDefault(candidate =>
        candidate.DisplayNameInGame.Contains("Storeroom", StringComparison.OrdinalIgnoreCase))
        ?? pending.Candidates.First();
    clarificationResult = clients.RuntimeGameManagerThinClient.ProcessCommand(
        requestContext,
        new HostProcessCommandRequest
        {
            CommandCorrelationId = result.CommandCorrelationId,
            RawCommandText = command,
            DiagnosticsLevel = GameDiagnosticsLevel.Medium,
            ClarificationAnswers =
            [
                new HostClarificationAnswer
                {
                    SlotId = pending.SlotId,
                    SelectedObjectScopeNodeId = selected.ObjectScopeNodeId
                }
            ]
        });
}

Console.WriteLine(JsonSerializer.Serialize(
    new { Loaded = true, Command = command, Result = result, ClarificationResult = clarificationResult },
    new JsonSerializerOptions { WriteIndented = true }));
return (clarificationResult ?? result).Success ? 0 : 2;
