using LinguaBot.Data;
using LinguaBot.Endpoints;
using LinguaBot.Services;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using VoiceService;
using WebApplication1.Services.Chat;

string contentRoot = Directory.GetCurrentDirectory();
if (!Directory.Exists(Path.Combine(contentRoot, "wwwroot")))
{
    var subDir = Path.Combine(contentRoot, "WebApplication1", "WebApplication1");
    if (Directory.Exists(Path.Combine(subDir, "wwwroot")))
    {
        contentRoot = subDir;
    }
    else if (Directory.Exists(Path.Combine(AppContext.BaseDirectory, "wwwroot")))
    {
        contentRoot = AppContext.BaseDirectory;
    }
}

var builder = WebApplication.CreateBuilder(new WebApplicationOptions
{
    Args = args,
    ContentRootPath = contentRoot
});

// 1. База данных PostgreSQL (ApplicationDbContext)
builder.Services.AddDbContext<ApplicationDbContext>((sp, options) =>
{
    var config = sp.GetRequiredService<IConfiguration>();
    var connectionString = config.GetConnectionString("DefaultConnection");
    if (string.IsNullOrWhiteSpace(connectionString))
    {
        connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection")
            ?? "Host=localhost;Port=5432;Database=linguabot_db;Username=postgres;Password=postgres";
    }
    options.UseNpgsql(connectionString);
});

// 2. Отказоустойчивое ядро данных и сервисы обучения
builder.Services.AddSingleton<LinguaDataStore>();
builder.Services.AddSingleton<ScenarioCatalog>();
builder.Services.AddSingleton<IntelligentLanguageEngine>();
builder.Services.AddSingleton<ExerciseEvaluationService>();
builder.Services.AddSingleton<AdaptivePracticeService>();
builder.Services.AddSingleton<NotificationService>();
builder.Services.AddHostedService<NotificationSchedulerHostedService>();
builder.Services.AddHttpClient<IAiProviderService, AiProviderService>();
builder.Services.AddScoped<PlacementTestGeneratorService>();
builder.Services.AddScoped<ExerciseGeneratorService>();
builder.Services.AddScoped<DialogueAnalysisService>();
builder.Services.AddHttpClient<GeminiService>();

// 3. Сервисы голоса (Piper TTS / Whisper STT) и чата
builder.Services.AddHttpClient();
builder.Services.AddControllers();
builder.Services.AddVoiceServices();
builder.Services.AddChatServices(builder.Configuration);

// 4. Защита сессионных cookie (DataProtection) и настройка CORS
var storagePath = builder.Configuration["Storage:Path"];
var keysRoot = !string.IsNullOrWhiteSpace(storagePath)
    ? (Path.GetDirectoryName(Path.GetFullPath(storagePath)) ?? builder.Environment.ContentRootPath)
    : Path.Combine(builder.Environment.ContentRootPath, "App_Data");
var keysDir = Path.Combine(keysRoot, "DataProtection-Keys");
Directory.CreateDirectory(keysDir);

builder.Services.AddDataProtection()
    .SetApplicationName("LinguaBot")
    .PersistKeysToFileSystem(new DirectoryInfo(keysDir));

var configuredOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>();
if (configuredOrigins == null || configuredOrigins.Length == 0)
{
    var rawOrigins = builder.Configuration["Cors:AllowedOrigins"];
    if (!string.IsNullOrWhiteSpace(rawOrigins))
    {
        configuredOrigins = rawOrigins.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }
}

var allowedOrigins = (configuredOrigins is { Length: > 0 }
        ? configuredOrigins
        : new[] { "https://swinki.ru", "https://www.swinki.ru" })
    .Select(o => o.Trim().TrimEnd('/'))
    .Where(o => !string.IsNullOrWhiteSpace(o) && o != "*" && Uri.TryCreate(o, UriKind.Absolute, out _))
    .ToHashSet(StringComparer.OrdinalIgnoreCase);

builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        policy.SetIsOriginAllowed(origin =>
              {
                  if (string.IsNullOrWhiteSpace(origin)) return false;
                  var normalized = origin.Trim().TrimEnd('/');
                  if (allowedOrigins.Contains(normalized)) return true;

                  if (builder.Environment.IsDevelopment() &&
                      Uri.TryCreate(normalized, UriKind.Absolute, out var uri) &&
                      (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps) &&
                      uri.IsLoopback)
                  {
                      return true;
                  }

                  return false;
              })
              .AllowAnyMethod()
              .AllowAnyHeader()
              .AllowCredentials();
    });
});

var app = builder.Build();

// Безопасное автоприменение миграций БД (с грациозным фоллбэком при оффлайн-сервере PostgreSQL)
try
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    var dataStore = scope.ServiceProvider.GetRequiredService<LinguaDataStore>();
    db.Database.Migrate();
    dataStore.IsDatabaseAvailable = true;
    Console.WriteLine("[Database] PostgreSQL migrations applied successfully.");
}
catch (Exception ex)
{
    var dataStore = app.Services.GetService<LinguaDataStore>();
    if (dataStore != null) dataStore.IsDatabaseAvailable = false;
    Console.WriteLine($"[Database Warning] PostgreSQL is not reachable: {ex.Message}. Using resilient LinguaDataStore (App_Data/linguabot_store.json) for offline/demo mode.");
}

var forwardedOptions = new ForwardedHeadersOptions
{
    ForwardedHeaders = Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedFor | Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedProto
};
forwardedOptions.KnownNetworks.Clear();
forwardedOptions.KnownProxies.Clear();
app.UseForwardedHeaders(forwardedOptions);

app.UseCors();
app.UseDefaultFiles();
app.UseStaticFiles();

// Поддержка WebSocket для режима живого звонка (Voice Call)
app.UseWebSockets();

// 5. Подключение модульных эндпоинтов 15 функций MVP
app.MapAuthEndpoints();
app.MapProfileEndpoints();
app.MapOnboardingEndpoints();
app.MapDialogueEndpoints();
app.MapExerciseEndpoints();
app.MapDictionaryEndpoints();
app.MapDailyPlanAndStatsEndpoints();
app.MapNotificationEndpoints();
app.MapPlacementTestEndpoints();
app.MapAiSettingsEndpoints();
app.MapVoiceEndpoints();
app.MapChatEndpoints();
app.MapControllers();

// Health check
app.MapGet("/api/health", () => Results.Ok(new
{
    status = "healthy",
    product = "LinguaBot",
    version = "2.0-MVP",
    time = DateTime.UtcNow
}));

app.Run();

public partial class Program { }
