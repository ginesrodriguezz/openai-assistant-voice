namespace OpenAIWeb.Services.Interfaces;

public interface ISessionModuleTracker
{
    /// <summary>Devuelve los módulos activos para una sesión.</summary>
    IReadOnlySet<string> GetActiveModules(string sessionId);

    /// <summary>
    /// Añade módulos detectados al set activo de la sesión (unión).
    /// Devuelve true si se añadieron módulos nuevos (requiere recomposición del prompt).
    /// </summary>
    bool ActivateModules(string sessionId, IReadOnlySet<string> moduleIds);
}
