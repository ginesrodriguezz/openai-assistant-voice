using OpenAI.Chat;

namespace OpenAIWeb.Modules;

/// <summary>
/// Módulo autocontenido de funcionalidad del asistente.
/// Cada módulo encapsula: descripción de intención, sub-prompt, tools y ejecución.
/// Para añadir una nueva funcionalidad: implementar esta interfaz + registrar en DI.
/// </summary>
public interface IAssistantModule
{
    /// <summary>Identificador único del módulo (ej: "appointments").</summary>
    string ModuleId { get; }

    /// <summary>
    /// Descripción en lenguaje natural de lo que cubre este módulo.
    /// Usada por el IntentDetector para clasificar mensajes del usuario.
    /// </summary>
    string IntentDescription { get; }

    /// <summary>
    /// Sub-prompt detallado que se inyecta en el system message
    /// cuando este módulo está activo para la sesión.
    /// </summary>
    string GetSubPrompt();

    /// <summary>Tools para la Chat Completions API (objetos ChatTool del SDK).</summary>
    IReadOnlyList<ChatTool> GetChatTools();

    /// <summary>Tools para la Realtime API (objetos anónimos JSON).</summary>
    IReadOnlyList<object> GetRealtimeTools();

    /// <summary>
    /// Ejecuta una tool call perteneciente a este módulo.
    /// Devuelve null si la función no pertenece a este módulo,
    /// lo que permite al dispatcher probar el siguiente módulo.
    /// </summary>
    Task<string?> ExecuteToolAsync(string functionName, string argumentsJson);
}
