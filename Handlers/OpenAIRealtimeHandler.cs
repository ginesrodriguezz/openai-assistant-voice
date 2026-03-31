using System.Net.WebSockets;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using OpenAIWeb.Models.Config;
using OpenAIWeb.Models.Core;
using OpenAIWeb.Modules;
using OpenAIWeb.Services.Interfaces;
using OpenAIWeb.Services.Infrastructure;
using OpenAIWeb.Tools;

namespace OpenAIWeb.Handlers
{
    public class OpenAIRealtimeHandler
    {
        private readonly IConfigService _configService;
        private readonly IServiceScopeFactory _scopeFactory;
        private const string OpenAIRealtimeUrl = "wss://api.openai.com/v1/realtime?model=";
        private static readonly TimeSpan RealtimeSessionTimeout = TimeSpan.FromMinutes(30);

        public OpenAIRealtimeHandler(IConfigService configService, IServiceScopeFactory scopeFactory)
        {
            _configService = configService;
            _scopeFactory = scopeFactory;
        }

        public async Task HandleWebSocketAsync(HttpContext context, WebSocket clientWebSocket)
        {
            var config = _configService.GetConfig();
            if (string.IsNullOrEmpty(config.ApiKey))
            {
                await clientWebSocket.CloseAsync(WebSocketCloseStatus.InternalServerError, "API Key missing", CancellationToken.None);
                return;
            }

            // Recuperar historial previo ANTES de crear la nueva conversación
            var sessionId = context.Session.Id;
            using var scope = _scopeFactory.CreateScope();
            var logService = scope.ServiceProvider.GetRequiredService<IConversationLogService>();
            var previousMessages = logService.GetRecentMessagesBySessionId(sessionId, TimeSpan.FromMinutes(30));

            // Iniciar registro de conversación voice
            var convId = logService.StartConversation(sessionId, "voice");

            using var serverWebSocket = new ClientWebSocket();
            serverWebSocket.Options.SetRequestHeader("Authorization", $"Bearer {config.ApiKey}");
            serverWebSocket.Options.SetRequestHeader("OpenAI-Beta", "realtime=v1");

            try
            {
                await serverWebSocket.ConnectAsync(new Uri(OpenAIRealtimeUrl + config.RealtimeModel), CancellationToken.None);

                // Configurar sesión con instrucciones, voz, VAD y tools
                // El saludo inicial se dispara cuando OpenAI confirme con session.updated (en BridgeServerToClient)
                await SendSessionUpdate(serverWebSocket, config, scope);

                var intentDetector = scope.ServiceProvider.GetRequiredService<IIntentDetector>();
                var allModules = scope.ServiceProvider.GetRequiredService<IEnumerable<IAssistantModule>>();
                var modules = config.EnabledModules.Count > 0
                    ? allModules.Where(m => config.EnabledModules.Contains(m.ModuleId)).ToList()
                    : allModules.ToList();

                using var timeoutCts = new CancellationTokenSource(RealtimeSessionTimeout);
                var clientReceiveTask = BridgeClientToServer(clientWebSocket, serverWebSocket, timeoutCts.Token);
                var serverReceiveTask = BridgeServerToClient(serverWebSocket, clientWebSocket, timeoutCts.Token, logService, convId, config.RealtimeModel, previousMessages, intentDetector, modules);

                await Task.WhenAll(clientReceiveTask, serverReceiveTask);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[REALTIME] Error en el Bridge: {ex.Message}");
            }
            finally
            {
                logService.EndConversation(convId);

                if (clientWebSocket.State == WebSocketState.Open)
                    await clientWebSocket.CloseAsync(WebSocketCloseStatus.NormalClosure, "Closed", CancellationToken.None);
                if (serverWebSocket.State == WebSocketState.Open)
                    await serverWebSocket.CloseAsync(WebSocketCloseStatus.NormalClosure, "Closed", CancellationToken.None);
            }
        }

        private async Task SendSessionUpdate(ClientWebSocket serverWS, Models.Config.OpenAIConfig config, IServiceScope scope)
        {
            // Voz: usar prompt completo (base + módulos habilitados) y sus tools
            var promptComposer = scope.ServiceProvider.GetRequiredService<IPromptComposer>();
            var allModules = scope.ServiceProvider.GetRequiredService<IEnumerable<IAssistantModule>>();
            var modules = config.EnabledModules.Count > 0
                ? allModules.Where(m => config.EnabledModules.Contains(m.ModuleId))
                : allModules;
            var realtimeTools = modules.SelectMany(m => m.GetRealtimeTools()).ToArray();

            var sessionUpdate = new
            {
                type = "session.update",
                session = new
                {
                    instructions = promptComposer.ComposeFullPrompt(),
                    voice = config.Voice,
                    modalities = new[] { "text", "audio" },
                    temperature = config.Temperature,
                    max_response_output_tokens = Math.Max(config.MaxTokens, 500),
                    input_audio_format = "pcm16",
                    output_audio_format = "pcm16",
                    turn_detection = new
                    {
                        type = "server_vad",
                        threshold = 0.9,
                        prefix_padding_ms = 300,
                        silence_duration_ms = 1000
                    },
                    input_audio_transcription = new { model = "whisper-1" },
                    tools = realtimeTools,
                    tool_choice = "auto"
                }
            };
            var json = JsonConvert.SerializeObject(sessionUpdate);
            await serverWS.SendAsync(Encoding.UTF8.GetBytes(json), WebSocketMessageType.Text, true, CancellationToken.None);
        }

        private async Task BridgeClientToServer(WebSocket clientWS, ClientWebSocket serverWS, CancellationToken ct)
        {
            var buffer = new byte[1024 * 64];
            var messageBuffer = new List<byte>();

            try
            {
                while (clientWS.State == WebSocketState.Open && serverWS.State == WebSocketState.Open && !ct.IsCancellationRequested)
                {
                    var result = await clientWS.ReceiveAsync(new ArraySegment<byte>(buffer), ct);
                    if (result.MessageType == WebSocketMessageType.Close) break;

                    messageBuffer.AddRange(buffer.Take(result.Count));

                    if (result.EndOfMessage)
                    {
                        var completeMessage = messageBuffer.ToArray();
                        await serverWS.SendAsync(new ArraySegment<byte>(completeMessage), result.MessageType, true, ct);
                        messageBuffer.Clear();
                    }
                }
            }
            catch (OperationCanceledException)
            {
                Console.WriteLine("[REALTIME] Sesión terminada por timeout (5 min).");
            }
        }

        private async Task BridgeServerToClient(
            ClientWebSocket serverWS,
            WebSocket clientWS,
            CancellationToken ct,
            IConversationLogService logService,
            string convId,
            string model,
            List<MessageLog> previousMessages,
            IIntentDetector intentDetector,
            IEnumerable<IAssistantModule> modules)
        {
            var buffer = new byte[1024 * 64];
            var messageBuffer = new List<byte>();

            // Contexto de la sesión para acumular transcripciones y herramientas
            var rtContext = new RealtimeContext();
            bool greetingSent = false;

            try
            {
                while (clientWS.State == WebSocketState.Open && serverWS.State == WebSocketState.Open && !ct.IsCancellationRequested)
                {
                    var result = await serverWS.ReceiveAsync(new ArraySegment<byte>(buffer), ct);
                    if (result.MessageType == WebSocketMessageType.Close) break;

                    messageBuffer.AddRange(buffer.Take(result.Count));

                    if (result.EndOfMessage)
                    {
                        if (result.MessageType != WebSocketMessageType.Text)
                        {
                            // Nuestro bridge espera eventos JSON (text). Si llega otro tipo, ignoramos
                            // para evitar romper el loop.
                            messageBuffer.Clear();
                            continue;
                        }

                        var completeMessage = messageBuffer.ToArray();
                        var json = Encoding.UTF8.GetString(completeMessage);

                        // Cuando OpenAI confirma que la sesión está configurada, disparar el saludo
                        if (!greetingSent && json.Contains("\"session.updated\""))
                        {
                            greetingSent = true;
                            Console.WriteLine("[REALTIME] session.updated recibido → disparando saludo inicial");

                            // Inyectar historial de conversaciones previas (si existe)
                            if (previousMessages.Count > 0)
                            {
                                Console.WriteLine($"[REALTIME] Inyectando {previousMessages.Count} mensajes de contexto previo");
                                foreach (var msg in previousMessages)
                                {
                                    if (string.IsNullOrWhiteSpace(msg.Content)) continue;
                                    var contentType = msg.Role == "user" ? "input_text" : "text";
                                    var historyItem = JsonConvert.SerializeObject(new
                                    {
                                        type = "conversation.item.create",
                                        item = new
                                        {
                                            type = "message",
                                            role = msg.Role,
                                            content = new object[] { new { type = contentType, text = msg.Content } }
                                        }
                                    });
                                    await serverWS.SendAsync(Encoding.UTF8.GetBytes(historyItem),
                                        WebSocketMessageType.Text, true, ct);
                                }
                            }

                            // Crear un item de usuario vacío para que el modelo inicie el diálogo con el saludo
                            var userItem = JsonConvert.SerializeObject(new
                            {
                                type = "conversation.item.create",
                                item = new
                                {
                                    type = "message",
                                    role = "user",
                                    content = new object[] { new { type = "input_text", text = "" } }
                                }
                            });
                            await serverWS.SendAsync(Encoding.UTF8.GetBytes(userItem),
                                WebSocketMessageType.Text, true, ct);

                            // Ahora solicitar que genere la respuesta (que será el saludo)
                            var responseCreate = JsonConvert.SerializeObject(new { type = "response.create" });
                            await serverWS.SendAsync(Encoding.UTF8.GetBytes(responseCreate),
                                WebSocketMessageType.Text, true, ct);
                        }

                        // Interceptar para logging de historial
                        await TryLogRealtimeEventAsync(json, logService, convId, model, rtContext, intentDetector, modules);

                        // Interceptar tool calls (no queremos romper el bridge si algo falla)
                        bool handledToolCall = false;
                        try
                        {
                            handledToolCall = await TryHandleToolCallAsync(json, serverWS, ct, rtContext.CurrentResponseTools);
                        }
                        catch (Exception ex)
                        {
                            Console.WriteLine($"[REALTIME] Error manejando tool: {ex.Message}");
                            handledToolCall = false;
                        }

                        if (handledToolCall)
                        {
                            messageBuffer.Clear();
                            continue;
                        }

                        // Reenviar al navegador
                        await clientWS.SendAsync(new ArraySegment<byte>(completeMessage), result.MessageType, true, ct);
                        messageBuffer.Clear();
                    }
                }
            }
            catch (OperationCanceledException)
            {
                Console.WriteLine("[REALTIME] Sesión terminada por timeout (5 min).");
            }
        }

        private async Task TryLogRealtimeEventAsync(
            string json,
            IConversationLogService logService,
            string convId,
            string model,
            RealtimeContext rtContext,
            IIntentDetector intentDetector,
            IEnumerable<IAssistantModule> modules)
        {
            try
            {
                var evt = JObject.Parse(json);
                var type = evt["type"]?.ToString();

                // Transcripción del usuario (input de audio)
                if (type == "conversation.item.input_audio_transcription.completed")
                {
                    rtContext.PendingUserTranscript = evt["transcript"]?.ToString() ?? string.Empty;
                    if (!string.IsNullOrWhiteSpace(rtContext.PendingUserTranscript))
                    {
                        // Detección de intención
                        var intents = await intentDetector.DetectIntentsAsync(rtContext.PendingUserTranscript, modules.ToList());
                        
                        // Guardar para el siguiente mensaje del asistente (necesario para vista de Transferencias)
                        rtContext.CurrentIntents.Clear();
                        rtContext.CurrentIntents.AddRange(intents);

                        logService.AddMessage(convId, new MessageLog
                        {
                            Role = "user",
                            Content = rtContext.PendingUserTranscript,
                            Timestamp = DateTime.Now,
                            DetectedIntents = intents.ToList()
                        });
                    }
                    return;
                }

                // Transcripción del asistente (output de audio)
                if (type == "response.audio_transcript.done")
                {
                    rtContext.PendingAssistantTranscript = evt["transcript"]?.ToString() ?? string.Empty;
                    return;
                }

                // Modelo responde con tokens de uso y finaliza el turno
                if (type == "response.done")
                {
                    var usage = evt["response"]?["usage"];
                    int inputTokens = usage?["input_tokens"]?.Value<int>() ?? 0;
                    int outputTokens = usage?["output_tokens"]?.Value<int>() ?? 0;

                    var chatCost = logService.CalculateChatCost(inputTokens, outputTokens, model);
                    var transcript = rtContext.PendingAssistantTranscript ?? string.Empty;
                    var ttsChars = transcript.Length;
                    var ttsCost = ttsChars > 0 ? logService.CalculateTtsCost(ttsChars) : 0m;

                    if (!string.IsNullOrWhiteSpace(transcript))
                    {
                        logService.AddMessage(convId, new MessageLog
                        {
                            Role = "assistant",
                            Content = transcript,
                            Timestamp = DateTime.Now,
                            InputTokens = inputTokens,
                            OutputTokens = outputTokens,
                            ChatCost = chatCost,
                            TtsChars = ttsChars,
                            TtsCost = ttsCost,
                            ToolsExecuted = new List<string>(rtContext.CurrentResponseTools),
                            DetectedIntents = new List<string>(rtContext.CurrentIntents)
                        });
                    }

                    rtContext.PendingAssistantTranscript = null;
                }

                // Modelo empieza una respuesta -> Limpiar lista de tools del turno anterior
                if (type == "response.created")
                {
                    rtContext.CurrentResponseTools.Clear();
                    rtContext.CurrentIntents.Clear();
                    return;
                }
            }
            catch { /* no interrumpir el bridge por errores de logging */ }
        }

        /// <summary>
        /// Detecta el evento response.function_call_arguments.done de la Realtime API,
        /// ejecuta la tool en el backend y envía el resultado de vuelta a OpenAI.
        /// Devuelve true si el evento fue una tool call (y por tanto no debe reenviarse al cliente).
        /// </summary>
        private async Task<bool> TryHandleToolCallAsync(string json, ClientWebSocket serverWS, CancellationToken ct, List<string> currentResponseTools)
        {
            dynamic? evt;
            try
            {
                evt = JsonConvert.DeserializeObject(json);
            }
            catch
            {
                return false;
            }

            if (evt?.type?.ToString() != "response.function_call_arguments.done")
                return false;

            string callId    = evt!.call_id?.ToString() ?? "";
            string funcName  = evt!.name?.ToString() ?? "";
            string arguments = evt!.arguments?.ToString() ?? "{}";

            Console.WriteLine($"[REALTIME TOOL] {funcName} | args: {arguments}");

            if (!string.IsNullOrEmpty(funcName))
                currentResponseTools.Add(funcName);

            // Filler: indicar al usuario que estamos procesando (reduce latencia percibida)
            var fillerItem = JsonConvert.SerializeObject(new
            {
                type = "conversation.item.create",
                item = new
                {
                    type = "message",
                    role = "assistant",
                    content = new object[] { new { type = "text", text = "Un momento, déjame comprobarlo." } }
                }
            });
            await serverWS.SendAsync(Encoding.UTF8.GetBytes(fillerItem), WebSocketMessageType.Text, true, ct);
            var fillerResponse = JsonConvert.SerializeObject(new { type = "response.create" });
            await serverWS.SendAsync(Encoding.UTF8.GetBytes(fillerResponse), WebSocketMessageType.Text, true, ct);

            string toolResult;
            try
            {
                // IToolExecutor es Scoped → crear scope para cada ejecución
                using var scope = _scopeFactory.CreateScope();
                var executor = scope.ServiceProvider.GetRequiredService<IToolExecutor>();
                toolResult = await executor.ExecuteAsync(funcName, arguments);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[REALTIME TOOL] Error ejecutando {funcName}: {ex.Message}");
                toolResult = JsonConvert.SerializeObject(new { error = ex.Message });
            }

            // 1. Enviar el resultado de la función a OpenAI como conversation item
            var outputItem = JsonConvert.SerializeObject(new
            {
                type = "conversation.item.create",
                item = new
                {
                    type = "function_call_output",
                    call_id = callId,
                    output = toolResult
                }
            });
            await serverWS.SendAsync(Encoding.UTF8.GetBytes(outputItem), WebSocketMessageType.Text, true, ct);

            // 2. Pedir al modelo que genere la respuesta de voz con el resultado de la tool
            var responseCreate = JsonConvert.SerializeObject(new { type = "response.create" });
            await serverWS.SendAsync(Encoding.UTF8.GetBytes(responseCreate), WebSocketMessageType.Text, true, ct);

            return true;
        }
        private class RealtimeContext
        {
            public string? PendingUserTranscript { get; set; }
            public string? PendingAssistantTranscript { get; set; }
            public List<string> CurrentResponseTools { get; } = new();
            public List<string> CurrentIntents { get; } = new();
        }
    }
}
