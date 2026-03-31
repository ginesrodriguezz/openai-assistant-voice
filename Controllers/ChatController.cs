using Microsoft.AspNetCore.Mvc;
using OpenAIWeb.Models.Core;
using OpenAIWeb.Models.Config;
using OpenAIWeb.Services.Interfaces;
using OpenAIWeb.Services.OpenAI;

namespace OpenAIWeb.Controllers
{
    public class ChatController : Controller
    {
        private readonly IOpenAIService _openAIService;
        private readonly IConversationLogService _logService;
        private readonly IConfigService _configService;

        private const string SessionConvIdKey = "TextConvId";
        private const string SessionPendingSttKey = "PendingSttChars";

        public ChatController(IOpenAIService openAIService, IConversationLogService logService, IConfigService configService)
        {
            _openAIService = openAIService;
            _logService = logService;
            _configService = configService;
        }

        public IActionResult Index()
        {
            // Al abrir el chat, borrar el convId anterior para que SendMessage cree uno nuevo
            HttpContext.Session.Remove(SessionConvIdKey);
            return View();
        }

        [HttpPost]
        public async Task<IActionResult> SendMessage(string message)
        {
            if (string.IsNullOrWhiteSpace(message)) return BadRequest("El mensaje no puede estar vacio.");

            try
            {
                var sessionId = HttpContext.Session.Id;
                var config = _configService.GetConfig();

                // Inicio lazy: crear la conversación solo cuando se envía el primer mensaje
                var convId = HttpContext.Session.GetString(SessionConvIdKey);
                if (string.IsNullOrEmpty(convId))
                {
                    convId = _logService.StartConversation(sessionId, "text");
                    HttpContext.Session.SetString(SessionConvIdKey, convId);
                }

                // Recuperar chars de STT pendientes (si el mensaje vino de voz)
                var pendingSttChars = 0;
                var pendingSttStr = HttpContext.Session.GetString(SessionPendingSttKey);
                if (!string.IsNullOrEmpty(pendingSttStr))
                {
                    int.TryParse(pendingSttStr, out pendingSttChars);
                    HttpContext.Session.Remove(SessionPendingSttKey);
                }

                // Registrar mensaje del usuario
                if (!string.IsNullOrEmpty(convId))
                {
                    var sttCost = pendingSttChars > 0 ? _logService.CalculateSttCost(pendingSttChars) : 0m;
                    _logService.AddMessage(convId, new MessageLog
                    {
                        Role = "user",
                        Content = message,
                        Timestamp = DateTime.Now,
                        SttChars = pendingSttChars,
                        SttCost = sttCost
                    });
                }

                var result = await _openAIService.SendMessageWithStatsAsync(message, sessionId);

                // Registrar respuesta del asistente con tokens, coste y observabilidad
                if (!string.IsNullOrEmpty(convId))
                {
                    var chatCost = _logService.CalculateChatCost(result.InputTokens, result.OutputTokens, config.Model);
                    _logService.AddMessage(convId, new MessageLog
                    {
                        Role = "assistant",
                        Content = result.Response,
                        Timestamp = DateTime.Now,
                        InputTokens = result.InputTokens,
                        OutputTokens = result.OutputTokens,
                        ChatCost = chatCost,
                        LatencyMs = result.LatencyMs,
                        DetectedIntents = result.DetectedIntents ?? new(),
                        ToolsExecuted = result.ToolsExecuted ?? new(),
                        Error = result.Error,
                        IsStaticResponse = result.IsStaticResponse
                    });
                }

                return Json(new { response = result.Response });
            }
            catch (Exception ex)
            {
                return Json(new { error = ex.Message });
            }
        }

        [HttpPost]
        public async Task StreamMessage(string message)
        {
            if (string.IsNullOrWhiteSpace(message))
            {
                Response.StatusCode = 400;
                return;
            }

            var sessionId = HttpContext.Session.Id;
            Response.ContentType = "text/event-stream";
            Response.Headers["Cache-Control"] = "no-cache";
            Response.Headers["Connection"] = "keep-alive";

            await foreach (var chunk in _openAIService.StreamMessageAsync(message, sessionId))
            {
                await Response.WriteAsync($"data: {chunk}\n\n");
                await Response.Body.FlushAsync();
            }

            await Response.WriteAsync("data: [DONE]\n\n");
            await Response.Body.FlushAsync();
        }

        [HttpPost]
        public async Task<IActionResult> SpeechToText()
        {
            var file = Request.Form.Files.FirstOrDefault();
            if (file == null) return BadRequest("No se recibio ningun archivo de audio.");

            using var ms = new MemoryStream();
            await file.CopyToAsync(ms);
            var audioData = ms.ToArray();

            try
            {
                var text = await _openAIService.SpeechToTextAsync(audioData);

                // Guardar chars transcritos en session para asociarlos al próximo SendMessage
                if (!string.IsNullOrEmpty(text))
                    HttpContext.Session.SetString(SessionPendingSttKey, text.Length.ToString());

                return Json(new { text });
            }
            catch (Exception ex)
            {
                return Json(new { error = ex.Message });
            }
        }

        [HttpPost]
        public async Task<IActionResult> TextToSpeech([FromBody] TextToSpeechRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.Text)) return BadRequest("El texto no puede estar vacio.");

            try
            {
                var audioBytes = await _openAIService.TextToSpeechAsync(request.Text);

                // Añadir coste TTS al último mensaje del asistente
                var convId = HttpContext.Session.GetString(SessionConvIdKey);
                if (!string.IsNullOrEmpty(convId))
                {
                    var ttsCost = _logService.CalculateTtsCost(request.Text.Length);
                    _logService.AddTtsCostToLastAssistantMessage(convId, request.Text.Length, ttsCost);
                }

                return File(audioBytes, "audio/mpeg", "speech.mp3");
            }
            catch (Exception ex)
            {
                return Json(new { error = ex.Message });
            }
        }
    }

    public class TextToSpeechRequest
    {
        public string Text { get; set; } = string.Empty;
    }
}
