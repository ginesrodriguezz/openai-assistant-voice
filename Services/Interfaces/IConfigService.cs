using OpenAIWeb.Models.Config;

namespace OpenAIWeb.Services.Interfaces
{
    public interface IConfigService
    {
        OpenAIConfig GetConfig();
        void SaveConfig(OpenAIConfig config);

        /// <summary>
        /// Prompt base sin sub-prompts de módulos (identidad, reglas, info del centro).
        /// Los módulos inyectan sus sub-prompts dinámicamente según la intención detectada.
        /// </summary>
        string GetBasePrompt();

        /// <summary>Backward compat: equivale a GetBasePrompt().</summary>
        string GetMasterPrompt();

        string? TryGetStaticResponse(string message);
    }
}
