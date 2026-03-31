namespace OpenAIWeb.Services.Interfaces;

public interface IPromptComposer
{
    /// <summary>
    /// Compone el system prompt = base + sub-prompts de los módulos activos.
    /// </summary>
    string ComposePrompt(IReadOnlySet<string> activeModuleIds);

    /// <summary>
    /// Compone el system prompt con TODOS los módulos (usado por Realtime/voz).
    /// </summary>
    string ComposeFullPrompt();
}
