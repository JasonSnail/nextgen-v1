# fab-control

Deterministic, single-tool workflow engine for fab equipment with pluggable models, legacy VB flow encapsulation, and TAP (NATS-like) message bus simulation.

## Layout
- `apps/EQP-A/` – Console host wiring FlowEngine, TAP router, fake SECS worker, config.
- `kernel/Fab.FlowEngine/` – Flow definition/builder (YAML + DSL), runtime state, executor/resume loop.
- `kernel/Fab.ActivityCore/` – Activity dispatcher (routes SECS/MES via TAP, Legacy via facade).
- `kernel/Fab.EventRouter/` – TAP inbound → FlowEngine resume.
- `kernel/Fab.Diagnostics/` – Trace recorder abstractions.
- `common/Fab.NatsCommon/` – TAP client (in-memory), ActivityRequest/Response.
- `legacy/Fab.LegacyFacade/` – LegacyFlowService (C#) wrapping VB bridge/globals.
- `legacy/VBLegacyFlow/` – VB bridge, globals snapshot/delta, legacy scenario.
- `models/ModelA_EQP300mm/` – FlowSpec YAML + C# DSL builder.
- `tests/` – xUnit sanity tests.

## Quick start
Prereqs: .NET 8 SDK.

```bash
dotnet build
dotnet run --project apps/EQP-A/EQP-A.csproj
```

What happens:
1) Loads `AppConfig.json` (`ToolId: EQP-A`, `Model: ModelA_EQP300mm`).
2) Builds `ModelAFlow` (DSL) and seeds `WorkflowContext` (`PortReady = true`).
3) Starts TAP router + fake SECS worker.
4) Runs flow until terminal (`Done` or `Error`), logging via `ConsoleTraceRecorder`.

## Core concepts
- **FlowDefinition**: Steps = Internal | Activity | Terminal. Defined via YAML (`Main.yaml`) or DSL (`ModelAFlow.cs`). Includes retry, success/failure branches, expected events.
- **FlowRuntimeState**: Tracks current step, waiting status, retries, correlation IDs, workflow context.
- **WorkflowContext**: Per-tool variable bag with simple condition evaluation (`ctx.GetVar[bool]("PortReady") == true`).
- **FlowEngine**: Executes steps deterministically, handles retries, dispatches activities, and resumes on inbound events.
- **ActivityDispatcher**: Routes activities:
  - `Legacy.*` → `LegacyFlowService` (C#) → VB bridge → deltaVars applied to context.
  - `SECS.*` / `MES.*` → publishes `ActivityRequest` to TAP, waits for `ActivityResponse`.
- **TAP bus (simulated)**: `NatsTapClient` provides in-memory publish/subscribe for requests/responses. Topics are filtered by `ToolId`.
- **Legacy isolation**:
  - `LegacyGlobals` loads C# context into VB dictionary; `DumpState` returns deltas only.
  - `VBLegacyBridge` is the single entry; `LegacyScenario` maps step → side-effect-free state updates.
- **Workers**:
  - `SecsWorkerFake` subscribes to outbound TAP requests and emits matching `Event` (`<ActivitySuffix>Done`) with a dummy payload.
  - Swap with real SECS/MES workers or VB DLL worker as needed.

## FlowSpec example (ModelA)
- `models/ModelA_EQP300mm/Main.yaml`
- Steps:
  1) `CheckPort` (internal) -> `Clamp`
  2) `Clamp` (`SECS.Clamp`) -> `VerifyFoup` on success, `Error` on failure
  3) `VerifyFoup` (`Legacy.VerifyFoup`) -> `LoadRecipe`
  4) `LoadRecipe` (`SECS.LoadRecipe`) -> `Done`
  5) `Done` / `Error` (terminal)

## Extending
- **Add a model**: Create `models/<ModelName>/` with `Main.yaml` and/or DSL builder; embed YAML in csproj; register in the app.
- **Add activities**: Implement worker-side handling for new `SECS.*`/`MES.*` activities; extend `LegacyScenario` for new `Legacy.*` steps.
- **Production TAP**: Replace `NatsTapClient` with a JetStream-backed implementation via `INatsTapClient` and `INatsConnectionFactory`.
- **Diagnostics**: Swap `ConsoleTraceRecorder` with a structured logger by implementing `ITraceRecorder`.

## Testing
```bash
dotnet test
```
Current tests cover context condition eval and YAML parsing. Add flow-behavior tests by simulating TAP responses and asserting terminal steps/context deltas.

## Notes
- Correlation/expected event defaults: `ActivityDispatcher` derives `<Suffix>Done` when not provided; `FlowEngine` uses `ExpectedEvent` on the step when present.
- Legacy bridge is intentionally side-effect-free; all state goes through `LegacyGlobals` snapshot/delta to keep deterministic workflow state. 
