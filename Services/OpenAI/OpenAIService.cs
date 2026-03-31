using OpenAI;
using OpenAI.Chat;
using OpenAI.Audio;
using OpenAIWeb.Models.Config;
using OpenAIWeb.Models.Core;
using OpenAIWeb.Modules;
using OpenAIWeb.Tools;
using System.ClientModel;
using System.Diagnostics;

using OpenAIWeb.Services.Interfaces;

namespace OpenAIWeb.Services.OpenAI
{
    public class OpenAIService : IOpenAIService
    {
        private readonly IConfigService _configService;
        private readonly IConversationHistoryService _historyService;
        private readonly IToolExecutor _toolExecutor;
        private readonly IIntentDetector _intentDetector;
        private readonly ISessionModuleTracker _moduleTracker;
        private readonly IPromptComposer _promptComposer;
        private readonly IReadOnlyList<IAssistantModule> _modules;
        private readonly IRateLimiter _rateLimiter;
        private readonly IInputPreprocessor _preprocessor;
        private readonly ILogger<OpenAIService> _logger;

        public OpenAIService(
            IConfigService configService,
            IConversationHistoryService historyService,
            IToolExecutor toolExecutor,
            IIntentDetector intentDetector,
            ISessionModuleTracker moduleTracker,
            IPromptComposer promptComposer,
            IEnumerable<IAssistantModule> modules,
            IRateLimiter rateLimiter,
            IInputPreprocessor preprocessor,
            ILogger<OpenAIService> logger)
        {
            _configService = configService;
            _historyService = historyService;
            _toolExecutor = toolExecutor;
            _intentDetector = intentDetector;
            _moduleTracker = moduleTracker;
            _promptComposer = promptComposer;
            _modules = modules.ToList();
            _rateLimiter = rateLimiter;
            _preprocessor = preprocessor;
            _logger = logger;
        }

        private OpenAIClient GetClient()
        {
            var config = _configService.GetConfig();
            if (string.IsNullOrEmpty(config.ApiKey))
                throw new InvalidOperationException("API Key no configurada. Configúrala en la página de Ajustes.");
            return new OpenAIClient(config.ApiKey);
        }

        // ── Compatibilidad con llamadas sin sessionId (single-turn) ────────
        public Task<string> SendMessageAsync(string message) =>
            SendMessageAsync(message, sessionId: "stateless");

        public async Task<string> SendMessageAsync(string message, string sessionId)
        {
            var result = await SendMessageWithStatsAsync(message, sessionId);
            return result.Response;
        }

        // ── Implementación principal: multi-turn + intent detection + tool calling ──
        public async Task<ChatResult> SendMessageWithStatsAsync(string message, string sessionId)
        {
            var sw = Stopwatch.StartNew();
            var intentsList = new List<string>();
            var toolsList = new List<string>();

            try
            {
                // 0. Sanitizar input
                message = _preprocessor.Sanitize(message);
                if (string.IsNullOrEmpty(message))
                {
                    sw.Stop();
                    return new ChatResult("No he recibido ningún mensaje. ¿En qué puedo ayudarte?", 0, 0, sw.ElapsedMilliseconds);
                }

                // 0b. Rate limiting
                if (!_rateLimiter.TryAcquire(sessionId))
                {
                    sw.Stop();
                    return new ChatResult(
                        "Estás enviando mensajes muy rápido. Espera un momento, por favor.",
                        0, 0, sw.ElapsedMilliseconds, Error: "Rate limited");
                }

                // 1. Respuesta estática local (evita llamada a la API y ahorra tokens)
                var staticResponse = _configService.TryGetStaticResponse(message);
                if (staticResponse != null)
                {
                    sw.Stop();
                    return new ChatResult(staticResponse, 0, 0, sw.ElapsedMilliseconds,
                        IsStaticResponse: true);
                }

                var config = _configService.GetConfig();
                var chatClient = GetClient().GetChatClient(config.Model);

                // 2. Filtrar módulos habilitados por cliente y detectar intenciones
                var enabledModules = config.EnabledModules.Count > 0
                    ? _modules.Where(m => config.EnabledModules.Contains(m.ModuleId)).ToList()
                    : _modules.ToList(); // vacío = todos habilitados

                var detectedIntents = await _intentDetector.DetectIntentsAsync(message, enabledModules);
                intentsList = detectedIntents.ToList();

                // 2b. Tracking off-topic: sin intenciones detectadas → posible abuso
                if (intentsList.Count == 0)
                {
                    _rateLimiter.IncrementOffTopic(sessionId);
                    if (_rateLimiter.GetOffTopicCount(sessionId) > 3)
                    {
                        _logger.LogWarning("[Guardrail] Sesión {SessionId}: {Count} mensajes off-topic consecutivos",
                            sessionId, _rateLimiter.GetOffTopicCount(sessionId));
                    }
                }
                else
                {
                    _rateLimiter.ResetOffTopic(sessionId);
                }
                var modulesChanged = _moduleTracker.ActivateModules(sessionId, detectedIntents);
                var activeModuleIds = _moduleTracker.GetActiveModules(sessionId);

                _logger.LogInformation("[Intent] Detectados: [{Detected}] | Activos: [{Active}]",
                    string.Join(", ", detectedIntents),
                    string.Join(", ", activeModuleIds));

                // 3. Recuperar historial y componer system prompt dinámico
                var history = _historyService.GetHistory(sessionId);
                if (history.Count == 0 || modulesChanged)
                {
                    var composedPrompt = _promptComposer.ComposePrompt(activeModuleIds);
                    _historyService.UpdateSystemMessage(sessionId, composedPrompt);
                }

                history.Add(ChatMessage.CreateUserMessage(message));

                // 4. Recoger tools de los módulos habilitados
                var tools = enabledModules.SelectMany(m => m.GetChatTools()).ToList();

                // 5. Tool call loop — máx. 5 iteraciones para evitar bucles infinitos
                int maxIterations = 5;
                while (maxIterations-- > 0)
                {
                    var options = new ChatCompletionOptions
                    {
                        Temperature = (float)config.Temperature,
                        MaxOutputTokenCount = config.MaxTokens
                    };
                    foreach (var tool in tools)
                        options.Tools.Add(tool);

                    ChatCompletion completion = await chatClient.CompleteChatAsync(history, options);

                    _logger.LogInformation("[Tokens] Input:{In} Output:{Out} Total:{Total}",
                        completion.Usage.InputTokenCount,
                        completion.Usage.OutputTokenCount,
                        completion.Usage.TotalTokenCount);

                    // Modelo responde con texto → conversación completa
                    if (completion.FinishReason == ChatFinishReason.Stop)
                    {
                        var assistantText = completion.Content[0].Text;
                        history.Add(ChatMessage.CreateAssistantMessage(assistantText));
                        sw.Stop();
                        return new ChatResult(
                            assistantText,
                            completion.Usage.InputTokenCount,
                            completion.Usage.OutputTokenCount,
                            sw.ElapsedMilliseconds,
                            intentsList,
                            toolsList);
                    }

                    // Modelo quiere llamar una o más tools
                    if (completion.FinishReason == ChatFinishReason.ToolCalls)
                    {
                        history.Add(new AssistantChatMessage(completion));

                        foreach (var toolCall in completion.ToolCalls)
                        {
                            _logger.LogInformation("[Tool] Ejecutando: {Name} | Args: {Args}",
                                toolCall.FunctionName, toolCall.FunctionArguments);

                            toolsList.Add(toolCall.FunctionName);

                            var toolResult = await _toolExecutor.ExecuteAsync(
                                toolCall.FunctionName,
                                toolCall.FunctionArguments.ToString()
                            );

                            history.Add(new ToolChatMessage(toolCall.Id, toolResult));
                        }

                        continue;
                    }

                    // FinishReason inesperado (ContentFilter, Length, etc.)
                    break;
                }

                sw.Stop();
                return new ChatResult(
                    "Lo siento, no he podido completar tu solicitud. ¿Quieres que te transfiera con un compañero que pueda ayudarte?",
                    0, 0, sw.ElapsedMilliseconds, intentsList, toolsList,
                    Error: "Tool loop limit exceeded");
            }
            catch (Exception ex)
            {
                sw.Stop();
                _logger.LogError(ex, "[OpenAIService] Error en SendMessageWithStatsAsync");
                return new ChatResult(
                    "Lo siento, hubo un problema al procesar tu solicitud. Por favor, inténtalo de nuevo.",
                    0, 0, sw.ElapsedMilliseconds, intentsList, toolsList,
                    Error: ex.Message);
            }
        }

        // ── Streaming: tool loop completo, solo la respuesta final se streamea ──
        public async IAsyncEnumerable<string> StreamMessageAsync(string message, string sessionId)
        {
            // Sanitización + rate limiting (misma lógica que SendMessageWithStatsAsync)
            message = _preprocessor.Sanitize(message);
            if (string.IsNullOrEmpty(message))
            {
                yield return "No he recibido ningún mensaje. ¿En qué puedo ayudarte?";
                yield break;
            }

            if (!_rateLimiter.TryAcquire(sessionId))
            {
                yield return "Estás enviando mensajes muy rápido. Espera un momento, por favor.";
                yield break;
            }

            var staticResponse = _configService.TryGetStaticResponse(message);
            if (staticResponse != null)
            {
                yield return staticResponse;
                yield break;
            }

            var config = _configService.GetConfig();
            var chatClient = GetClient().GetChatClient(config.Model);

            var enabledModules = config.EnabledModules.Count > 0
                ? _modules.Where(m => config.EnabledModules.Contains(m.ModuleId)).ToList()
                : _modules.ToList();

            var detectedIntents = await _intentDetector.DetectIntentsAsync(message, enabledModules);
            if (detectedIntents.Count > 0)
                _rateLimiter.ResetOffTopic(sessionId);
            else
                _rateLimiter.IncrementOffTopic(sessionId);

            var modulesChanged = _moduleTracker.ActivateModules(sessionId, detectedIntents);
            var activeModuleIds = _moduleTracker.GetActiveModules(sessionId);

            var history = _historyService.GetHistory(sessionId);
            if (history.Count == 0 || modulesChanged)
            {
                var composedPrompt = _promptComposer.ComposePrompt(activeModuleIds);
                _historyService.UpdateSystemMessage(sessionId, composedPrompt);
            }

            history.Add(ChatMessage.CreateUserMessage(message));
            var tools = enabledModules.SelectMany(m => m.GetChatTools()).ToList();

            // Tool loop: execute tools synchronously, stream only the final text response
            int maxIterations = 5;
            while (maxIterations-- > 0)
            {
                var options = new ChatCompletionOptions
                {
                    Temperature = (float)config.Temperature,
                    MaxOutputTokenCount = config.MaxTokens
                };
                foreach (var tool in tools)
                    options.Tools.Add(tool);

                // Si estamos en la última iteración O no hay tools, intentar streaming
                // Pero si hay tool calls pendientes, necesitamos la respuesta completa
                ChatCompletion completion = await chatClient.CompleteChatAsync(history, options);

                if (completion.FinishReason == ChatFinishReason.ToolCalls)
                {
                    history.Add(new AssistantChatMessage(completion));
                    foreach (var toolCall in completion.ToolCalls)
                    {
                        var toolResult = await _toolExecutor.ExecuteAsync(
                            toolCall.FunctionName,
                            toolCall.FunctionArguments.ToString());
                        history.Add(new ToolChatMessage(toolCall.Id, toolResult));
                    }
                    continue;
                }

                if (completion.FinishReason == ChatFinishReason.Stop)
                {
                    // Ahora streamear la respuesta final usando streaming API
                    // Primero, quitar el último turno del historial (lo re-enviaremos con streaming)
                    var assistantText = completion.Content[0].Text;
                    history.Add(ChatMessage.CreateAssistantMessage(assistantText));

                    // Enviar por chunks (simular streaming dividiendo el texto)
                    // Para streaming real necesitaríamos CompleteChatStreamingAsync
                    // pero eso requiere una segunda llamada. Enviamos directamente.
                    yield return assistantText;
                    yield break;
                }

                break;
            }

            yield return "Lo siento, no he podido completar tu solicitud. ¿Quieres que te transfiera con un compañero que pueda ayudarte?";
        }

        public async Task<string> SpeechToTextAsync(byte[] audioData)
        {
            var client = GetClient().GetAudioClient("whisper-1");
            using var ms = new MemoryStream(audioData);
            AudioTranscription transcription = await client.TranscribeAudioAsync(ms, "audio.wav");
            return transcription.Text;
        }

        public async Task<byte[]> TextToSpeechAsync(string text)
        {
            var config = _configService.GetConfig();
            var client = GetClient().GetAudioClient("tts-1");
            GeneratedSpeechVoice voice = config.Voice.ToLower();
            BinaryData speech = await client.GenerateSpeechAsync(text, voice, new SpeechGenerationOptions
            {
                SpeedRatio = (float)config.Speed
            });
            return speech.ToArray();
        }
    }
}
