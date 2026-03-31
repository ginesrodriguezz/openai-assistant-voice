using System.Text;
using System.Text.Json;
using OpenAI;
using OpenAI.Chat;
using OpenAIWeb.Modules;

namespace OpenAIWeb.Services.Interfaces;

public class IntentDetector : IIntentDetector
{
    private readonly IConfigService _configService;
    private readonly ILogger<IntentDetector> _logger;
    private const string ClassifierModel = "gpt-4o-mini";

    public IntentDetector(IConfigService configService, ILogger<IntentDetector> logger)
    {
        _configService = configService;
        _logger = logger;
    }

    public async Task<IReadOnlySet<string>> DetectIntentsAsync(
        string userMessage,
        IReadOnlyList<IAssistantModule> modules)
    {
        if (modules.Count == 0)
            return new HashSet<string>();

        var config = _configService.GetConfig();
        if (string.IsNullOrEmpty(config.ApiKey))
            return new HashSet<string>();

        try
        {
            var client = new OpenAIClient(config.ApiKey);
            var chatClient = client.GetChatClient(ClassifierModel);

            var systemPrompt = BuildClassifierPrompt(modules);

            var options = new ChatCompletionOptions
            {
                Temperature = 0f,
                MaxOutputTokenCount = 100
            };

            var messages = new List<ChatMessage>
            {
                ChatMessage.CreateSystemMessage(systemPrompt),
                ChatMessage.CreateUserMessage(userMessage)
            };

            var completion = await chatClient.CompleteChatAsync(messages, options);
            var responseText = completion.Value.Content[0].Text.Trim();

            _logger.LogInformation("[IntentDetector] Input: \"{Message}\" → Output: {Result}",
                userMessage, responseText);

            return ParseModuleIds(responseText, modules);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "[IntentDetector] Error detectando intención, continuando sin módulos");
            return new HashSet<string>();
        }
    }

    private static string BuildClassifierPrompt(IReadOnlyList<IAssistantModule> modules)
    {
        var sb = new StringBuilder();
        sb.AppendLine("Eres un clasificador de intenciones. Dado el mensaje del usuario, devuelve un JSON array con los IDs de los módulos relevantes. Devuelve [] si ninguno aplica.");
        sb.AppendLine();
        sb.AppendLine("Módulos disponibles:");
        foreach (var m in modules)
            sb.AppendLine($"- \"{m.ModuleId}\": {m.IntentDescription}");
        sb.AppendLine();
        sb.AppendLine("Reglas:");
        sb.AppendLine("- Un mensaje puede activar varios módulos.");
        sb.AppendLine("- Solo incluye un módulo si hay intención clara, no por menciones vagas.");
        sb.AppendLine("- Devuelve SOLO un JSON array de strings válido. Sin explicación.");
        return sb.ToString();
    }

    private static IReadOnlySet<string> ParseModuleIds(
        string responseText,
        IReadOnlyList<IAssistantModule> modules)
    {
        var validIds = new HashSet<string>(modules.Select(m => m.ModuleId));
        var result = new HashSet<string>();

        try
        {
            var arr = JsonSerializer.Deserialize<string[]>(responseText);
            if (arr != null)
            {
                foreach (var id in arr)
                {
                    if (validIds.Contains(id))
                        result.Add(id);
                }
            }
        }
        catch (JsonException)
        {
            // Si el modelo devuelve algo que no es JSON válido, ignorar
        }

        return result;
    }
}
