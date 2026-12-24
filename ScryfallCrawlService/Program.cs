using Microsoft.EntityFrameworkCore;
using MtgDeckBuilderServices;
using Persistence.Schema;
using ScryfallCrawlService;
using System.Text.Json;

var builder = Host.CreateApplicationBuilder(args);

// Register EF Core DbContext
builder.Services.AddDbContext<MtgCustomDecksBuilderContext>(options =>
{
    options.UseSqlServer(
        "Data Source=DESKTOP-3K6IPDC;Initial Catalog=MtgCustomDecksBuilder;Integrated Security=True;Trust Server Certificate=True",
        sqlOptions => sqlOptions.CommandTimeout(300) // 5 minutes
    );
#if DEBUG
    //options.EnableSensitiveDataLogging();
    //options.EnableDetailedErrors();
#endif
});

// Register HttpClientFactory
builder.Services.AddHttpClient();

// Register in-memory cache
builder.Services.AddMemoryCache();

builder.Services.AddScoped<ScryfallBulkDataLoaderService>();

builder.Services.AddScoped<ScryfallSetWorker>();
builder.Services.AddScoped<ScryfallBulkDataWorker>();

// Register your worker
builder.Services.AddHostedService<ScryfallCoordinatorWorker>();
//builder.Services.AddHostedService<ScryfallBulkDataWorker>();

// FIX: Use builder.Host.UseWindowsService() instead of builder.UseWindowsService()
builder.Services.AddWindowsService();

//builder.Services.Configure<JsonSerializerOptions>(options =>
//{
//    options.PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower; // Use snake_case for JSON property names
//    options.PropertyNameCaseInsensitive = true; // Allow case-insensitive matching
//});

var host = builder.Build();





host.Run();
