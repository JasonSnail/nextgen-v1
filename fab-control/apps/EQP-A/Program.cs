using Fab.ActivityCore;
using Fab.Diagnostics;
using Fab.EventRouter;
using Fab.FlowEngine;
using Fab.LegacyFacade;
using Fab.NatsCommon;
using ModelA_EQP300mm;

namespace EQP_A;

internal class Program
{
    private static async Task Main(string[] args)
    {
        var config = AppConfig.Load("AppConfig.json");
        using var cts = new CancellationTokenSource();
        Console.CancelKeyPress += (_, e) =>
        {
            e.Cancel = true;
            cts.Cancel();
        };

        var trace = new ConsoleTraceRecorder();
        var tapClient = new NatsTapClient(trace);
        var legacyFlow = new LegacyFlowService(trace);
        var dispatcher = new ActivityDispatcher(config.ToolId, tapClient, legacyFlow, trace);
        var definition = ModelAFlow.Build();
        var context = new WorkflowContext(new Dictionary<string, object>
        {
            { "PortReady", true }
        });
        var runtime = FlowRuntimeState.New(config.ToolId, definition, context);
        var engine = new FlowEngine(definition, dispatcher, trace);

        await trace.RecordAsync("App", $"Booting tool {config.ToolId} with model {config.Model}", cts.Token);

        await using var router = new TapEventRouter(tapClient, engine, runtime, trace);
        await router.StartAsync(cts.Token);

        var fakeSecs = new SecsWorkerFake(config.ToolId, tapClient, trace);
        fakeSecs.Start();

        await engine.RunUntilWaitAsync(runtime, cts.Token);

        while (!runtime.IsCompleted && !cts.IsCancellationRequested)
        {
            await Task.Delay(100, cts.Token);
        }

        fakeSecs.Dispose();
        await trace.RecordAsync("App", $"Workflow finished. State={runtime.CurrentStep} Completed={runtime.IsCompleted}", cts.Token);
    }
}
