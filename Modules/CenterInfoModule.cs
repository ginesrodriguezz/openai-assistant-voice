using System.Text;
using System.Text.Json;
using OpenAI.Chat;
using OpenAIWeb.Services.Interfaces;

namespace OpenAIWeb.Modules;

public class CenterInfoModule : IAssistantModule
{
    private readonly IConfigService _configService;

    public CenterInfoModule(IConfigService configService) => _configService = configService;

    public string ModuleId => "center_info";

    public string IntentDescription =>
        "El usuario quiere información sobre el centro: horarios, ubicación, dirección, " +
        "teléfono, contacto, web, servicios, especialidades, equipo, profesionales, " +
        "seguros, mutuas, precios, primera visita, parking.";

    public string GetSubPrompt()
    {
        var sb = new StringBuilder();
        sb.AppendLine("\n# INFORMACIÓN DEL CENTRO (tool calling)");
        sb.AppendLine("Usa la función get_center_info para obtener datos del centro cuando el paciente pregunte.");
        sb.AppendLine("- Parámetro info_type: horario, ubicacion, contacto, servicios, equipo, seguros, precios, primera_visita, parking, general.");
        sb.AppendLine("- Presenta la información de forma natural y breve.");
        sb.AppendLine("- Siempre ofrece ayuda adicional al final: \"¿Te ayudo con algo más?\" o \"¿Quieres agendar una cita?\".");
        return sb.ToString();
    }

    // ── Tool definitions: Chat Completions API ───────────────────────────

    private static readonly ChatTool GetCenterInfoTool = ChatTool.CreateFunctionTool(
        functionName: "get_center_info",
        functionDescription: "Obtiene información del centro según el tipo solicitado.",
        functionParameters: BinaryData.FromString("""
        {
          "type": "object",
          "properties": {
            "info_type": {
              "type": "string",
              "description": "Tipo de información: horario, ubicacion, contacto, servicios, equipo, seguros, precios, primera_visita, parking, general",
              "enum": ["horario", "ubicacion", "contacto", "servicios", "equipo", "seguros", "precios", "primera_visita", "parking", "general"]
            }
          },
          "required": ["info_type"]
        }
        """)
    );

    public IReadOnlyList<ChatTool> GetChatTools() => new List<ChatTool> { GetCenterInfoTool };

    // ── Tool definitions: Realtime API ───────────────────────────────────

    public IReadOnlyList<object> GetRealtimeTools() => new object[]
    {
        new
        {
            type = "function",
            name = "get_center_info",
            description = "Obtiene información del centro según el tipo solicitado.",
            parameters = new
            {
                type = "object",
                properties = new
                {
                    info_type = new
                    {
                        type = "string",
                        description = "Tipo de información: horario, ubicacion, contacto, servicios, equipo, seguros, precios, primera_visita, parking, general",
                        @enum = new[] { "horario", "ubicacion", "contacto", "servicios", "equipo", "seguros", "precios", "primera_visita", "parking", "general" }
                    }
                },
                required = new[] { "info_type" }
            }
        }
    };

    // ── Tool execution ───────────────────────────────────────────────────

    public Task<string?> ExecuteToolAsync(string functionName, string argumentsJson)
    {
        if (functionName != "get_center_info")
            return Task.FromResult<string?>(null);

        using var doc = JsonDocument.Parse(argumentsJson);
        var infoType = doc.RootElement.GetProperty("info_type").GetString() ?? "general";
        var config = _configService.GetConfig();

        var result = infoType switch
        {
            "horario" => new { info = !string.IsNullOrEmpty(config.Schedule) ? config.Schedule : "Horario no disponible." },
            "ubicacion" => new { info = !string.IsNullOrEmpty(config.Address) ? config.Address : "Dirección no disponible." },
            "contacto" => new { info = $"Teléfono: {config.Phone}. Web: {config.WebUrl}" },
            "servicios" => new { info = config.Services.Count > 0 ? string.Join(", ", config.Services) : "Servicios no disponibles." },
            "equipo" => new { info = config.Team.Count > 0 ? string.Join("; ", config.Team) : "Equipo no disponible." },
            "seguros" => new { info = $"Trabajamos con varios seguros y mutuas. Para confirmar, llámanos al {config.Phone}." },
            "precios" => new { info = $"Para información sobre precios, llámanos al {config.Phone} o consulta {config.WebUrl}." },
            "primera_visita" => new { info = $"En la primera visita hacemos una valoración inicial. Llámanos al {config.Phone} para reservar." },
            "parking" => new { info = $"Para información sobre aparcamiento, consúltanos al {config.Phone}." },
            _ => new { info = $"Centro: {config.GeneralInfo}" }
        };

        return Task.FromResult<string?>(JsonSerializer.Serialize(result));
    }
}
