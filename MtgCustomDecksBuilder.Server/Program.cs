using BObj.Dto;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.IdentityModel.Tokens;
using MtgCustomDecksBuilder.Server.Schema.ApplicationDbContext;
using MtgCustomDecksBuilder.Server.Services;
using MtgCustomDecksBuilder.Server.Tools;
using MtgDeckBuilderServices;
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;
using Persistence.Schema;
using System.Net;
using System.Text;
using System.Text.Json.Serialization;

var builder = WebApplication.CreateBuilder(args);

builder.Configuration
    .SetBasePath(Directory.GetCurrentDirectory())
    .AddJsonFile("appsettings.json", optional: false, reloadOnChange: true)
    .AddJsonFile($"appsettings.{builder.Environment.EnvironmentName}.json", optional: true, reloadOnChange: true)
    .AddEnvironmentVariables();

builder.Services.AddMemoryCache();
builder.Services.AddHttpClient();
builder.Services.AddScoped<BulkDataLoaderService>();
//builder.Services.AddTransient<ScryfallService>();
builder.Services.AddTransient<ImageProcessor>();

var allowSpecificOrigins = "_allowClientOrigin";
var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>();
builder.Services.AddCors(options =>
{
    options.AddPolicy(name: allowSpecificOrigins,
        policy =>
        {
            //policy.AllowAnyOrigin();
            policy.WithOrigins(allowedOrigins)
                .AllowAnyHeader()
                .AllowAnyMethod()
                .AllowCredentials();
        });
});

// Add services to the container.
//var connectionString = builder.Configuration.GetConnectionString("DefaultConnection") ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");
builder.Services.AddDbContext<MtgDeckBuilderIdentityContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("MtgDeckBuilderIdentity")));

builder.Services.AddDefaultIdentity<IdentityUser>(options =>
                options.SignIn.RequireConfirmedAccount = true)
    .AddEntityFrameworkStores<MtgDeckBuilderIdentityContext>();


builder.Services.AddAuthentication(option =>
{
    option.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    option.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
    .AddJwtBearer(options =>
    {
        var key = builder.Configuration["Jwt:Key"];
        var keyBytes = Encoding.ASCII.GetBytes(key);
        options.SaveToken = true;

        options.TokenValidationParameters = new TokenValidationParameters
        {
            //define which claim requires to check
            ValidateIssuerSigningKey = true,
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            IssuerSigningKey = new SymmetricSecurityKey(keyBytes),
            ValidIssuer = builder.Configuration["Jwt:Issuer"],
            ValidAudience = builder.Configuration["Jwt:Issuer"]
        };
        options.Events = new JwtBearerEvents
        {
            OnMessageReceived = context =>
            {
                var token = context.Request.Cookies["ash_auth_cookie"];
                context.Token = token;
                return Task.CompletedTask;
            }
        };
    });


//ADD CONTEXT CONNECTIONS
//TO SCAFFOLD THIS DB USE: dotnet ef dbcontext scaffold "Data Source=DESKTOP-3K6IPDC;Initial Catalog=MtgCustomDecksBuilder;Integrated Security=True;Trust Server Certificate=True" Microsoft.EntityFrameworkCore.SqlServer -o Schema --force
builder.Services.AddDbContext<MtgCustomDecksBuilderContext>(options =>
{
    options.UseSqlServer(builder.Configuration.GetConnectionString("MtgCustomDecksBuilder") ?? throw new InvalidOperationException("Connection string for master context not found."));
#if DEBUG
    options.EnableSensitiveDataLogging(); // Enable sensitive data logging
    options.EnableDetailedErrors(); // Enable detailed error messages);
#endif
});

builder.Services.AddTransient<TokenManagerMiddleware>();
builder.Services.AddTransient<IJwtTokenManager, JwtTokenManager>();
builder.Services.AddSingleton<IHttpContextAccessor, HttpContextAccessor>();
builder.Services.AddSingleton<MtgApiManager.Lib.Service.IMtgServiceProvider, MtgApiManager.Lib.Service.MtgServiceProvider>();
builder.Services.AddDistributedMemoryCache();

builder.Services.AddControllers().AddJsonOptions(options =>
{
    options.JsonSerializerOptions.ReferenceHandler = ReferenceHandler.IgnoreCycles;
    options.JsonSerializerOptions.PropertyNamingPolicy = null;
}).AddNewtonsoftJson(options =>
{
    options.SerializerSettings.ReferenceLoopHandling = ReferenceLoopHandling.Ignore;
    options.SerializerSettings.ContractResolver = new DefaultContractResolver
    {
        NamingStrategy = new DefaultNamingStrategy() // Ensures Pascal case
    };
});
// Learn more about configuring Swagger/OpenAPI at https://aka.ms/aspnetcore/swashbuckle
builder.Services.AddEndpointsApiExplorer();


builder.Services.Configure<IdentityOptions>(options =>
{
    // Default Lockout settings.
    options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
    options.Lockout.MaxFailedAccessAttempts = 5;
    options.Lockout.AllowedForNewUsers = true;
});

//adding jwt auth
builder.Services.AddScoped<IJwtTokenManager, JwtTokenManager>();

builder.Services.ConfigureApplicationCookie(options =>
{
    // Cookie settings
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
    options.Cookie.SameSite = SameSiteMode.Strict;
    options.ExpireTimeSpan = TimeSpan.FromDays(7);


#if DEBUG
    options.Cookie.SecurePolicy = CookieSecurePolicy.None;
#else
    options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
#endif

    options.LoginPath = "/Login"; //TODO: change this to a controller action
    options.AccessDeniedPath = "/AccessDenied";
    options.SlidingExpiration = true;
});

var app = builder.Build();


// Load bulk data into cache in a scoped service -- do not w3ait     --- scryfall data
//using (var scope = app.Services.CreateScope())
//{
//    var dumpService = scope.ServiceProvider.GetRequiredService<ScryfallService>();
//    await dumpService.GetDumpAsync();
//}

// Load bulk data into cache in a scoped service -- do not w3ait     --- scryfall data
//Task.Run(async () =>
//{
//    using (var scope = app.Services.CreateScope())
//    {
//        var bulkDataLoader = scope.ServiceProvider.GetRequiredService<BulkDataLoaderService>();
//        await bulkDataLoader.LoadBulkDataAsync();
//    }
//});

// Load card data from db for faster control response in things like lookup dropdowns
using (var scope = app.Services.CreateScope())
{
    var masterContext = scope.ServiceProvider.GetRequiredService<MtgCustomDecksBuilderContext>();
    var cache = scope.ServiceProvider.GetRequiredService<IMemoryCache>();

    //var mtgCards = masterContext.MtgCards
    //    .Include(c => c.MtgCardLegalities)
    //    .Include(c => c.MtgCardSets)
    //        .ThenInclude(cardSet => cardSet.MtgSetFkNavigation)
    //    .ToList();

    //cache.Set("MtgCardsCache", mtgCards);

    var scryfallSets = masterContext.ScryfallMtgSets.ToList();
    cache.Set("ScryfallSetsCache", scryfallSets);

    List<string> excludedLayouts = new List<string>
    {
        "token","art_series","host","augment","scheme","emblem","planar","vanguard","double_faced_token"
    };

    var allCards = new List<ScryfallCard>();
    int chunkSize = 10000;
    int totalCount = masterContext.ScryfallCards
        .Count(x => x.Object != null && x.Object.ToLower() == "card"
                 && !excludedLayouts.Contains(x.Layout != null ? x.Layout.ToLower() : "")
                 && x.Games != null && x.Games.ToLower().Contains("paper")
                 && x.OracleId != null);

    for (int i = 0; i < totalCount; i += chunkSize)
    {
        var chunk = masterContext.ScryfallCards
            .AsNoTracking()
            .Where(x => x.Object != null && x.Object.ToLower() == "card"
                     && !excludedLayouts.Contains(x.Layout != null ? x.Layout.ToLower() : "")
                     && x.Games != null && x.Games.ToLower().Contains("paper")
                     && x.OracleId != null)
            .Include(c => c.ScryfallCardImageUris)
            .Include(c => c.ScryfallCardLegalities)
            .Include(c => c.ScryfallCardPurchaseUris)
            .Include(c => c.ScryfallCardRelatedUris)
            .Include(c => c.ScryfallCardFaces)
            .OrderBy(x => x.Id) // Ensure stable ordering
            .Skip(i)
            .Take(chunkSize)
            .ToList();

        allCards.AddRange(chunk);
    }

    cache.Set("ScryfallCardsCache", allCards);

    List<string> languages = allCards.DistinctBy(x => x.Lang).Select(x => x.Lang).ToList();
    cache.Set("Languages", languages);

    var variantList = new Dictionary<string, List<ScryfallMtgSet>>();

    foreach (var card in allCards)
    {
        var set = scryfallSets.FirstOrDefault(x => x.Id.ToString() == card.SetId);
        if (set != null && card.OracleId != null) 
        {
            if (variantList.ContainsKey(card.OracleId))
                variantList[card.OracleId].Add(set);
            else
                variantList.Add(card.OracleId, new List<ScryfallMtgSet>() { set });
        }
    }

    cache.Set("ScryfallCardVariantCache", variantList);
    
    cache.TryGetValue("MtgCardDtosCache", out List<MtgCardDto> cards);
    cache.TryGetValue("ScryfallCardVariantCache", out Dictionary<string, List<ScryfallMtgSet>> cardVariants);
    //cache.TryGetValue("ScryfallCardsCache", out List<ScryfallCard> cards);
    cache.TryGetValue("ScryfallSetsCache", out List<ScryfallMtgSet> sets);

    // After loading ScryfallCardsCache and ScryfallSetsCache
    var mtgCardDtos = allCards
        .Select(card => MtgCardDto.FromScryfallEntity(card, cardVariants, sets/*, cache*/))
        .ToList();

    cache.Set("MtgCardDtosCache", mtgCardDtos);

    //var imageProcessor = scope.ServiceProvider.GetRequiredService<ImageProcessor>();
    //START THIS WITH CORRECT DIMENSIONS
    //imageProcessor.ProcessImages();
}

app.MapIdentityApi<MyUser>();

app.UseHttpsRedirection();

app.UseStatusCodePages(async context => {
    var response = context.HttpContext.Response;

    if (response.StatusCode == (int)HttpStatusCode.Unauthorized)
    {
        response.Redirect("/Login");
    }
});


app.UseDefaultFiles();
app.UseStaticFiles();

app.UseRouting();

app.UseCors(allowSpecificOrigins);

app.UseAuthentication();
app.UseAuthorization();

app.UseMiddleware<TokenManagerMiddleware>();

app.MapControllers();

app.MapFallbackToFile("/index.html");
app.MapGet("/api/health", () => Results.Ok("Healthy"));

app.Run();
