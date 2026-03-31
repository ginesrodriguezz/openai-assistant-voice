using OpenAIWeb.Models.Core;

namespace OpenAIWeb.Services.Interfaces
{
    public interface IMessageStorageService
    {
        Task SaveMessageAsync(string callerName, string callerPhone, string messageText, string sessionId);

        /// <summary>
        /// Devuelve todas las notas/mensajes dejados por pacientes.
        /// </summary>
        List<UserMessage> GetAll();
    }
}
