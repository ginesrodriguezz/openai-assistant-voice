using OpenAIWeb.Services.Interfaces;
using OpenAIWeb.Services.OpenAI;
using OpenAIWeb.Services.Chat;
using OpenAIWeb.Services.Infrastructure;
using OpenAIWeb.Services.Appointments;
using OpenAIWeb.Models.Config;
using OpenAIWeb.Models.Core;
using OpenAIWeb.Modules;
using OpenAIWeb.Tools;

var builder = WebApplication.CreateBuilder(args);

// ── MVC ───────────────────────────────────────────────────────────────────
builder.Services.AddControllersWithViews().AddRazorRuntimeCompilation();

// ── Sesiones HTTP (necesarias para mantener sessionId por usuario) ─────────
builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromMinutes(30);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
});

// ── Servicios existentes ──────────────────────────────────────────────────
builder.Services.AddSingleton<IConfigService, ConfigService>();
builder.Services.AddScoped<IOpenAIService, OpenAIService>();
builder.Services.AddSingleton<IConversationLogService, ConversationLogService>();

// ── Historial de conversación ─────────────────────────────────────────────
builder.Services.AddSingleton<IConversationHistoryService, ConversationHistoryService>();

// ── Módulos de funcionalidad (cada módulo = prompt + tools + ejecución) ───
// Para añadir una nueva funcionalidad: registrar aquí como IAssistantModule.
builder.Services.AddScoped<IAssistantModule, AppointmentModule>();
builder.Services.AddScoped<IAssistantModule, CenterInfoModule>();
builder.Services.AddScoped<IAssistantModule, LeaveMessageModule>();
builder.Services.AddScoped<IAssistantModule, HumanEscalationModule>();

// ── Storage para mensajes de pacientes (LeaveMessageModule) ──────────────
builder.Services.AddSingleton<IMessageStorageService, MessageStorageService>();

// ── Sistema de detección de intención + composición dinámica de prompts ───
builder.Services.AddSingleton<ISessionModuleTracker, SessionModuleTracker>();
builder.Services.AddScoped<IIntentDetector, IntentDetector>();
builder.Services.AddScoped<IPromptComposer, PromptComposer>();

// ── Tool dispatcher: enruta tool calls al módulo correspondiente ──────────
builder.Services.AddScoped<IToolExecutor, ModuleToolDispatcher>();

// ── Guardrails: rate limiting + sanitización de input ─────────────────────
builder.Services.AddSingleton<IRateLimiter, RateLimiter>();
builder.Services.AddScoped<IInputPreprocessor, InputPreprocessor>();

// HttpClient tipado para AppointmentApiClient
builder.Services.AddHttpClient<IAppointmentApiClient, AppointmentApiClient>(client =>
{
    client.BaseAddress = new Uri("https://api.tu-sistema-citas.com"); // TODO: cambiar en producción
    client.Timeout = TimeSpan.FromSeconds(10);
});

// Singleton: el handler de Realtime WebSocket usa IServiceScopeFactory para crear scopes
// en cada tool call (IToolExecutor es Scoped, pero el handler es Singleton)
builder.Services.AddSingleton<OpenAIWeb.Handlers.OpenAIRealtimeHandler>();

var app = builder.Build();

// ── Pipeline ──────────────────────────────────────────────────────────────
if (app.Environment.IsDevelopment())
{
    app.UseDeveloperExceptionPage();
}
else
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseWebSockets();
app.UseRouting();
app.UseSession();       // debe ir antes de MapControllerRoute
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

try
{
    Console.WriteLine("Iniciando aplicacion web...");
    app.Run();
}
catch (Exception ex)
{
    Console.WriteLine("ERROR CRITICO DURANTE LA EJECUCION:");
    Console.WriteLine(ex.ToString());
    throw;
}
