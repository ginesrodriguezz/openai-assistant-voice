using OpenAIWeb.Modules;

namespace OpenAIWeb.Services.Interfaces;

public interface IIntentDetector
{
    /// <summary>
    /// Clasifica el mensaje del usuario y devuelve los ModuleIds relevantes.
    /// Usa gpt-4o-mini para coste mínimo.
    /// </summary>
    Task<IReadOnlySet<string>> DetectIntentsAsync(
        string userMessage,
        IReadOnlyList<IAssistantModule> modules);
}
