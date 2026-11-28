using AgenticUiDemo.Web.Components;
using AgenticUiDemo.Web.State;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
builder.Services.AddRazorComponents().AddInteractiveServerComponents();

// The chat talks only to the agent server over AG-UI (service discovery). AG-UI streams are long-lived SSE,
// so the standard resilience handler (30s timeout, retries that would re-run the agent) is removed.
#pragma warning disable EXTEXP0001 // RemoveAllResilienceHandlers is experimental.
builder.Services.AddHttpClient(SupportAgentFactory.HttpClientName, client =>
{
    client.BaseAddress = new Uri("https+http://agent-server");
    client.Timeout = Timeout.InfiniteTimeSpan;
})
.RemoveAllResilienceHandlers();
#pragma warning restore EXTEXP0001
// The traditional ticket UI talks to the support desk REST API. Short calls, so the standard resilience handler stays.
// Web never speaks MCP: the agent server is the only MCP client.
builder.Services.AddHttpClient(SupportDeskRequestsClient.HttpClientName, client =>
    client.BaseAddress = new Uri("https+http://support-desk"));
builder.Services.AddScoped<SupportAgentFactory>();
builder.Services.AddScoped<ISupportRequestsClient, SupportDeskRequestsClient>();
builder.Services.AddScoped<SupportRequestsStore>();
builder.Services.AddScoped<ToastService>();
builder.Services.AddScoped<ISupportDraftStore, BrowserSessionDraftStore>();

var app = builder.Build();
app.UseAntiforgery();
app.MapStaticAssets();
app.MapDefaultEndpoints();
app.MapRazorComponents<App>().AddInteractiveServerRenderMode();
app.Run();

public partial class Program;
