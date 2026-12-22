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
builder.Services.AddScoped<DeepDiveAgent>();
builder.Services.AddScoped<DeepDiveService>();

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
// Download a project as a Markdown study note (Mermaid diagrams, flows, decisions, Q&A): opens in Obsidian or any editor
app.MapGet("/projects/{id}/notes.md", (string id, ProjectStore store) =>
    store.Markdown(id) is { } md
        ? Results.File(System.Text.Encoding.UTF8.GetBytes(md.Text), "text/markdown; charset=utf-8", md.FileName)
        : Results.NotFound());

// How to write an importable file: give it to any agent that describes a system for Blocks
app.MapGet("/import-format.md", () =>
{
    using var s = typeof(Program).Assembly.GetManifestResourceStream("blocks-import-format.md")!;
    using var r = new StreamReader(s);
    return Results.File(System.Text.Encoding.UTF8.GetBytes(r.ReadToEnd()), "text/markdown; charset=utf-8", "blocks-import-format.md");
});

app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
