# Carry Push Designer fixture

This owner-local fixture is generated and checked by
`PushRoomObjectOnGridAuthoringTests.PersistentFixture_SaveReopenCloneAndCleanExport_PreservesGenericAndConfiguredPushPayloads`.
The source project is `CarryPushFixture.sbe.json`; the clean runtime export is in
`GameRuntimeJson/`. Run from `C:\work\GIT\StoryBoard.Designer`:

```powershell
dotnet test ./StoryboardDesigner.App.Tests/StoryboardDesigner.App.Tests.csproj --no-restore --filter "FullyQualifiedName~PushRoomObjectOnGridAuthoringTests.PersistentFixture" --verbosity minimal -p:OutDir=./bin/PushR01Tests/
```

Stable authoring IDs:

| Item | ID |
| --- | --- |
| Luggage room | `20000000-0000-0000-0000-000000000001` |
| Storeroom | `20000000-0000-0000-0000-000000000002` |
| Kitchen | `20000000-0000-0000-0000-000000000003` |
| Player | `10000000-0000-0000-0000-000000000002` |
| Trunk base definition | `10000000-0000-0000-0000-000000000001` |
| Placed trunk instance | `10000000-0000-0000-0000-000000000005` |
| Cloned trunk instance | `10000000-0000-0000-0000-000000000006` |
| Suitcase | `10000000-0000-0000-0000-000000000003` |
| Stack support | `10000000-0000-0000-0000-000000000004` |
| Generic Push action | `50000000-0000-0000-0000-000000000001` |
| Named destination / Direct override Push action | `50000000-0000-0000-0000-000000000004` |
| Push-to-stack scenario action | `50000000-0000-0000-0000-000000000005` |

The trunk instances are created through the Designer's **Add Existing Quantifiable Object** action from the Area Base Object definition. The fixture verifies linked-base identity, inherited movable behavior, empty local structural children, and independent placed IDs after save/reopen. The generic room Push has no actor, target, direction, or requested-distance overrides and is shared by the trunk and suitcase. A second Push authors the trunk target and named storeroom destination with a Direct visualization override; its cloned action preserves Direct. Another Push authors the suitcase target and eastward movement into the compatible stack support. The room also has two southbound traversal connections, to Storeroom and Kitchen.

Runtime command scenarios for Engine/Host acceptance:

```text
push trunk south 15
push suitcase east 2
push trunk into the storeroom
push trunk south 5
```

Restore and run the retained package consumer from the repository root:

```powershell
dotnet restore ./tools/CarryPushEngineSmoke/CarryPushEngineSmoke.csproj --force --source C:/work/LocalNugetDevFeed
dotnet run --project ./tools/CarryPushEngineSmoke/CarryPushEngineSmoke.csproj --no-restore -- ./StoryboardDesigner.App.Tests/TestData/CarryPush/GameRuntimeJson/CarryPushFixture.sbr.runtime.json 'push suitcase east 2' 120 80
dotnet run --project ./tools/CarryPushEngineSmoke/CarryPushEngineSmoke.csproj --no-restore -- ./StoryboardDesigner.App.Tests/TestData/CarryPush/GameRuntimeJson/CarryPushFixture.sbr.runtime.json 'push trunk south 15' 80 40
dotnet run --project ./tools/CarryPushEngineSmoke/CarryPushEngineSmoke.csproj --no-restore -- ./StoryboardDesigner.App.Tests/TestData/CarryPush/GameRuntimeJson/CarryPushFixture.sbr.runtime.json 'push trunk into the storeroom' 80 40
```

The smoke harness uses `RuntimeHostManagerFactory` and the public host-facing command/debugger interfaces from the floating Engine packages. The Engine package loaded this clean export successfully. On Configuration/Engine `1.0.25-local.20261118.t152058858`, `push suitcase east 2` returned Success and placed the suitcase on the compatible support. `push trunk south 15` committed 12 steps, requested clarification for the two south exits, and completed successfully after the harness selected Storeroom and transferred the pair. `push trunk into the storeroom` returned Failure with `Push destination could not be resolved to a departure direction`, so Engine review finding R02 still blocks named-destination runtime acceptance. The named authored scenario and its Direct setting are present in the export and round-trip tests, but Engine execution of authored overrides remains pending corrected delivery. These are Engine package host-facing API results; the ASP.NET GameHost process itself has not been run by this Designer session.
