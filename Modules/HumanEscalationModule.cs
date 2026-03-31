using System.Text;
using System.Text.Json;
using OpenAI.Chat;

namespace OpenAIWeb.Modules;

public class HumanEscalationModule : IAssistantModule
{
    public string ModuleId => "human_escalation";

    public string IntentDescription =>
        "El usuario quiere hablar con una persona real, ser transferido a un humano, " +
        "resolver dudas sobre facturación, cambios de datos, o temas administrativos " +
        "que el bot no puede gestionar.";

    public string GetSubPrompt()
    {
        var sb = new StringBuilder();
        sb.AppendLine("\n# DERIVACIÓN A HUMANO (tool calling)");
        sb.AppendLine("Si el paciente pide hablar con una persona, o tiene consultas sobre facturación, cambios de datos u otros temas administrativos:");
        sb.AppendLine("1. Confirma que va a ser transferido: \"Te transfiero con un compañero. Un momento, por favor.\"");
        sb.AppendLine("2. Llama a transfer_call con el motivo de la transferencia.");
        sb.AppendLine("- No intentes resolver tú mismo temas administrativos, de facturación o cambios de datos.");
        return sb.ToString();
    }

    // ── Tool definitions: Chat Completions API ───────────────────────────

    private static readonly ChatTool TransferCallTool = ChatTool.CreateFunctionTool(
        functionName: "transfer_call",
        functionDescription: "Transfiere la llamada a un agente humano. Usar cuando el paciente pide hablar con una persona o tiene temas administrativos.",
        functionParameters: BinaryData.FromString("""
        {
          "type": "object",
          "properties": {
            "reason": { "type": "string", "description": "Motivo de la transferencia (facturación, cambio de datos, solicitud del usuario, etc.)" }
          },
          "required": ["reason"]
        }
        """)
    );

    public IReadOnlyList<ChatTool> GetChatTools() => new List<ChatTool> { TransferCallTool };

    // ── Tool definitions: Realtime API ───────────────────────────────────

    public IReadOnlyList<object> GetRealtimeTools() => new object[]
    {
        new
        {
            type = "function",
            name = "transfer_call",
            description = "Transfiere la llamada a un agente humano.",
            parameters = new
            {
                type = "object",
                properties = new
                {
                    reason = new { type = "string", description = "Motivo de la transferencia" }
                },
                required = new[] { "reason" }
            }
        }
    };

    // ── Tool execution ───────────────────────────────────────────────────

    public Task<string?> ExecuteToolAsync(string functionName, string argumentsJson)
    {
        if (functionName != "transfer_call")
            return Task.FromResult<string?>(null);

        using var doc = JsonDocument.Parse(argumentsJson);
        var reason = doc.RootElement.TryGetProperty("reason", out var r) ? r.GetString() ?? "" : "";

        var result = JsonSerializer.Serialize(new
        {
            action = "transfer",
            reason,
            message = "Te transfiero con un compañero. Un momento, por favor."
        });

        return Task.FromResult<string?>(result);
    }
}
