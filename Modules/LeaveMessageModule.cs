using System.Text;
using System.Text.Json;
using OpenAI.Chat;
using OpenAIWeb.Services.Interfaces;

namespace OpenAIWeb.Modules;

public class LeaveMessageModule : IAssistantModule
{
    private readonly IMessageStorageService _storage;

    public LeaveMessageModule(IMessageStorageService storage) => _storage = storage;

    public string ModuleId => "leave_message";

    public string IntentDescription =>
        "El usuario quiere dejar un mensaje, recado o nota para el centro, " +
        "o quiere que le devuelvan la llamada.";

    public string GetSubPrompt()
    {
        var sb = new StringBuilder();
        sb.AppendLine("\n# DEJAR MENSAJE (tool calling)");
        sb.AppendLine("Si el paciente quiere dejar un mensaje o recado, recoge estos datos (uno por turno):");
        sb.AppendLine("1. Nombre completo");
        sb.AppendLine("2. Teléfono de contacto");
        sb.AppendLine("3. El mensaje que quiere dejar");
        sb.AppendLine("→ Cuando tengas los 3 datos, confirma con el paciente y llama a leave_message.");
        sb.AppendLine("→ Tras guardar, confirma: \"Tu mensaje ha sido registrado. Nos pondremos en contacto contigo.\"");
        return sb.ToString();
    }

    // ── Tool definitions: Chat Completions API ───────────────────────────

    private static readonly ChatTool LeaveMessageTool = ChatTool.CreateFunctionTool(
        functionName: "leave_message",
        functionDescription: "Guarda un mensaje o recado del paciente para que el centro le contacte.",
        functionParameters: BinaryData.FromString("""
        {
          "type": "object",
          "properties": {
            "caller_name":  { "type": "string", "description": "Nombre completo de la persona" },
            "caller_phone": { "type": "string", "description": "Teléfono de contacto" },
            "message_text": { "type": "string", "description": "El mensaje o recado que quiere dejar" }
          },
          "required": ["caller_name", "caller_phone", "message_text"]
        }
        """)
    );

    public IReadOnlyList<ChatTool> GetChatTools() => new List<ChatTool> { LeaveMessageTool };

    // ── Tool definitions: Realtime API ───────────────────────────────────

    public IReadOnlyList<object> GetRealtimeTools() => new object[]
    {
        new
        {
            type = "function",
            name = "leave_message",
            description = "Guarda un mensaje o recado del paciente para que el centro le contacte.",
            parameters = new
            {
                type = "object",
                properties = new
                {
                    caller_name = new { type = "string", description = "Nombre completo de la persona" },
                    caller_phone = new { type = "string", description = "Teléfono de contacto" },
                    message_text = new { type = "string", description = "El mensaje o recado que quiere dejar" }
                },
                required = new[] { "caller_name", "caller_phone", "message_text" }
            }
        }
    };

    // ── Tool execution ───────────────────────────────────────────────────

    public async Task<string?> ExecuteToolAsync(string functionName, string argumentsJson)
    {
        if (functionName != "leave_message")
            return null;

        using var doc = JsonDocument.Parse(argumentsJson);
        var args = doc.RootElement;

        var callerName = args.GetProperty("caller_name").GetString() ?? "";
        var callerPhone = args.GetProperty("caller_phone").GetString() ?? "";
        var messageText = args.GetProperty("message_text").GetString() ?? "";

        await _storage.SaveMessageAsync(callerName, callerPhone, messageText, sessionId: "");

        return JsonSerializer.Serialize(new
        {
            success = true,
            message = "Mensaje registrado correctamente."
        });
    }
}
