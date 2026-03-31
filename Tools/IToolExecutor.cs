namespace OpenAIWeb.Tools;

public interface IToolExecutor
{
    /// <summary>
    /// Ejecuta una tool call y devuelve el resultado serializado como JSON string.
    /// </summary>
    Task<string> ExecuteAsync(string functionName, string argumentsJson);
}
