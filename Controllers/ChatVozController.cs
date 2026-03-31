using Microsoft.AspNetCore.Mvc;
using OpenAIWeb.Handlers;

namespace OpenAIWeb.Controllers
{
    public class ChatVozController : Controller
    {
        private readonly OpenAIRealtimeHandler _realtimeHandler;

        public ChatVozController(OpenAIRealtimeHandler realtimeHandler)
        {
            _realtimeHandler = realtimeHandler;
        }

        public IActionResult Index()
        {
            return View();
        }

        [Route("/chat-voz-ws")]
        public async Task Get()
        {
            if (HttpContext.WebSockets.IsWebSocketRequest)
            {
                using var webSocket = await HttpContext.WebSockets.AcceptWebSocketAsync();
                await _realtimeHandler.HandleWebSocketAsync(HttpContext, webSocket);
            }
            else
            {
                HttpContext.Response.StatusCode = StatusCodes.Status400BadRequest;
            }
        }
    }
}
