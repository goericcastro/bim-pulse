using BimPulse.Core.Services;
using BimPulse.Infrastructure.Ai;
using BimPulse.Infrastructure.ClickUp;
using BimPulse.Infrastructure.Data;
using BimPulse.Infrastructure.Dedup;
using BimPulse.Infrastructure.Feeds;
using BimPulse.Infrastructure.Jobs;
using BimPulse.Web.Components;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

builder.Services.AddDbContextFactory<BimPulseDbContext>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("BimPulse")
        ?? "Data Source=bimpulse.db"));

builder.Services.AddScoped<IDeduplicationService, DeduplicationService>();

builder.Services.AddHttpClient<IFeedFetcher, RssFeedFetcher>(client =>
{
    client.DefaultRequestHeaders.UserAgent.ParseAdd(
        "Mozilla/5.0 (compatible; BimPulseBot/1.0; +https://github.com/)");
});

// Default: local, no external API calls or cost. To use Claude for real
// summarization/classification instead, swap this for:
//   builder.Services.Configure<ClaudeOptions>(builder.Configuration.GetSection(ClaudeOptions.SectionName));
//   builder.Services.AddHttpClient<IAiEngine, ClaudeAiEngine>();
builder.Services.AddScoped<IAiEngine, LocalAiEngine>();

builder.Services.Configure<ClickUpOptions>(builder.Configuration.GetSection(ClickUpOptions.SectionName));
builder.Services.AddHttpClient<IClickUpClient, ClickUpClient>();

builder.Services.AddHostedService<FeedSyncService>();

var app = builder.Build();

{
    var dbFactory = app.Services.GetRequiredService<IDbContextFactory<BimPulseDbContext>>();
    await using var db = await dbFactory.CreateDbContextAsync();
    await db.Database.MigrateAsync();
    await BimPulse.Infrastructure.Data.SeedData.SeedAsync(db);
}

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();

app.UseAntiforgery();

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
