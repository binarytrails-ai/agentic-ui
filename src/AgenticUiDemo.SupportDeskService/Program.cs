using AgenticUiDemo.SupportDeskService;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();

// One store, one ticket service, two surfaces: MCP (/mcp) for the agent, REST (/api/support-requests) for the web UI.
builder.Services.AddSingleton<ISupportTicketStore, InMemorySupportTicketStore>();
builder.Services.AddSingleton<SupportTicketService>();
builder.Services
    .AddMcpServer()
    .WithHttpTransport()
    .WithTools<SupportRequestTools>();

var app = builder.Build();
app.MapDefaultEndpoints();
app.MapMcp("/mcp");
app.MapSupportRequestsApi();
app.Run();

public partial class Program;
