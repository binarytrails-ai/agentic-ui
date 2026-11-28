using System.Text.Json;
using AGUI.Abstractions;
using AGUI.Client;
using AgenticUiDemo.Contracts;
using Microsoft.AspNetCore.Components.AI;
using Microsoft.Extensions.AI;

namespace AgenticUiDemo.Web.State;

/// <summary>Creates the single UIAgent bound to the shared support state, connected to the agent server's AG-UI endpoint.</summary>
public sealed class SupportAgentFactory(IHttpClientFactory httpClientFactory)
{
    public const string HttpClientName = "agent-server";
    public const string Endpoint = "/ag-ui";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public UIAgent<SupportRequestState> Create(SupportRequestState initial, SupportToolSurface? surface = null)
    {
        var chatClient = new AGUIChatClient(new AGUIChatClientOptions(httpClientFactory.CreateClient(HttpClientName), Endpoint));
        var threadId = Guid.NewGuid().ToString("N");
        UIAgent<SupportRequestState>? agent = null;
        var toolSurface = surface ?? new SupportToolSurface();
        var tools = new SupportFrontendTools(toolSurface);

        agent = new UIAgent<SupportRequestState>(chatClient, options =>
        {
            options.AddBlockHandler(new SupportActivityHandler());
            foreach (var action in tools.CreateUIActions())
            {
                options.RegisterUIAction(action);
            }

            options.ChatOptions = new ChatOptions
            {
                Tools = [.. tools.CreateFunctions()],
                RawRepresentationFactory = _ => new RunAgentInput
                {
                    ThreadId = threadId,
                    State = JsonSerializer.SerializeToElement(SupportStateMerger.ToDraft(agent!.State.Value), Json),
                },
            };
            options.StateMapper = ctx =>
            {
                CaptureToolResults(ctx, toolSurface);
                if (ctx.Update.RawRepresentation is StateSnapshotEvent snapshot
                    && snapshot.Snapshot.Deserialize<SupportRequestState>(Json) is { } incoming)
                {
                    var merged = SupportStateMerger.Clone(agent!.State.Value);
                    SupportStateMerger.MergeSnapshot(merged, incoming);
                    ctx.SetState(merged);
                }
            };
        }, initial);

        return agent;
    }

    /// <summary>
    /// After an approval resumes the run, the tool result arrives without a matching tool call, so the framework
    /// builds no block for it. It is surfaced here so the request-draft card can show the outcome.
    /// </summary>
    public static void CaptureToolResults(StateMapperContext ctx, SupportToolSurface surface)
    {
        foreach (var result in ctx.UnhandledContents.OfType<FunctionResultContent>().ToList())
        {
            surface.ReportToolResult(result.CallId, result.Result);
        }
    }
}
