using System.Text;
using OpenAIWeb.Modules;

using OpenAIWeb.Services.Interfaces;

namespace OpenAIWeb.Services.OpenAI;

public class PromptComposer : IPromptComposer
{
    private readonly IConfigService _configService;
    private readonly IEnumerable<IAssistantModule> _modules;

    public PromptComposer(IConfigService configService, IEnumerable<IAssistantModule> modules)
    {
        _configService = configService;
        _modules = modules;
    }

    public string ComposePrompt(IReadOnlySet<string> activeModuleIds)
    {
        var sb = new StringBuilder();
        sb.Append(_configService.GetBasePrompt());

        foreach (var module in _modules)
        {
            if (activeModuleIds.Contains(module.ModuleId))
                sb.Append(module.GetSubPrompt());
        }

        return sb.ToString();
    }

    public string ComposeFullPrompt()
    {
        var sb = new StringBuilder();
        sb.Append(_configService.GetBasePrompt());

        foreach (var module in _modules)
            sb.Append(module.GetSubPrompt());

        return sb.ToString();
    }
}
