using Microsoft.AspNetCore.Mvc;
using OpenAIWeb.Models.Config;
using OpenAIWeb.Services.Interfaces;
using OpenAIWeb.Services.Infrastructure;

namespace OpenAIWeb.Controllers
{
    public class ConfigController : Controller
    {
        private readonly IConfigService _configService;

        public ConfigController(IConfigService configService)
        {
            _configService = configService;
        }

        public IActionResult Index()
        {
            var config = _configService.GetConfig();
            return View(config);
        }

        [HttpPost]
        public IActionResult Save(
            OpenAIConfig config,
            string? servicesText,
            string? teamText,
            [FromForm(Name = "enabledModuleIds")] List<string>? enabledModuleIds)
        {
            // Convertir textareas (una línea = un elemento)
            config.Services = (servicesText ?? "")
                .Split('\n', StringSplitOptions.RemoveEmptyEntries)
                .Select(s => s.Trim())
                .Where(s => s.Length > 0)
                .ToList();

            config.Team = (teamText ?? "")
                .Split('\n', StringSplitOptions.RemoveEmptyEntries)
                .Select(s => s.Trim())
                .Where(s => s.Length > 0)
                .ToList();

            // Checkboxes: lista vacía = todos habilitados
            config.EnabledModules = enabledModuleIds ?? new List<string>();

            _configService.SaveConfig(config);
            TempData["Message"] = "Configuracion guardada correctamente.";
            return RedirectToAction("Index");
        }
    }
}
