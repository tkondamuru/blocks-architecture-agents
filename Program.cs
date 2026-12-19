using Blocks.Agents;
using Blocks.Components;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

builder.Services.AddSingleton<ProjectStore>();
builder.Services.AddSingleton<Llm>();
builder.Services.AddScoped<RouterAgent>();
builder.Services.AddScoped<ArchitectAgent>();
builder.Services.AddScoped<ExplainerAgent>();
builder.Services.AddScoped<AdvisorAgent>();
builder.Services.AddScoped<FlowAgent>();
builder.Services.AddScoped<Orchestrator>();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();

app.UseAntiforgery();

app.MapStaticAssets();
// Download the current diagram model of a project as JSON
app.MapGet("/projects/{id}/model.json", (string id, ProjectStore store) =>
    store.ModelJson(id) is { } json
        ? Results.File(System.Text.Encoding.UTF8.GetBytes(json), "application/json", $"{id}.model.json")
        : Results.NotFound());

app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
