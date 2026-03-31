using System.Text.Json;
using OpenAIWeb.Modules;
using OpenAIWeb.Tools;

using OpenAIWeb.Services.Interfaces;

namespace OpenAIWeb.Services.Infrastructure;

/// <summary>
/// Implementa IToolExecutor enrutando cada tool call al módulo correspondiente.
/// Itera los módulos registrados; el primero que devuelva != null maneja la función.
/// </summary>
public class ModuleToolDispatcher : IToolExecutor
{
    private readonly IEnumerable<IAssistantModule> _modules;
    private readonly ILogger<ModuleToolDispatcher> _logger;

    public ModuleToolDispatcher(IEnumerable<IAssistantModule> modules, ILogger<ModuleToolDispatcher> logger)
    {
        _modules = modules;
        _logger = logger;
    }

    public async Task<string> ExecuteAsync(string functionName, string argumentsJson)
    {
        foreach (var module in _modules)
        {
            var result = await module.ExecuteToolAsync(functionName, argumentsJson);
            if (result != null)
            {
                _logger.LogInformation("[ToolDispatcher] {Function} → manejado por módulo '{Module}'",
                    functionName, module.ModuleId);
                return result;
            }
        }

        _logger.LogWarning("[ToolDispatcher] Función '{Function}' no reconocida por ningún módulo", functionName);
        return JsonSerializer.Serialize(new { error = $"Función '{functionName}' no reconocida." });
    }
}
