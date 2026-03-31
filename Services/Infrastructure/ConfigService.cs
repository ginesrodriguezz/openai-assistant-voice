using Newtonsoft.Json;
using OpenAIWeb.Models.Config;
using OpenAIWeb.Models.Core;

using OpenAIWeb.Services.Interfaces;

namespace OpenAIWeb.Services.Infrastructure
{
    public class ConfigService : IConfigService
    {
        private readonly string _configPath;
        private OpenAIConfig _config;

        public ConfigService(IWebHostEnvironment env)
        {
            _configPath = Path.Combine(env.ContentRootPath, "configai.json");
            _config = LoadConfig();
        }

        public OpenAIConfig GetConfig() => _config;

        public void SaveConfig(OpenAIConfig config)
        {
            _config = config;
            var json = JsonConvert.SerializeObject(config, Formatting.Indented);
            File.WriteAllText(_configPath, json);
        }

        public string GetBasePrompt()
        {
            var config = GetConfig();
            var sb = new System.Text.StringBuilder();
            var langName = GetLanguageName(config.Language);
            
            sb.AppendLine("# REGLAS CRÍTICAS DE COSTO Y BREVEDAD");
            sb.AppendLine("- ECONOMÍA DE TOKENS: Sé extremadamente conciso. Cada palabra genera un coste innecesario.");
            sb.AppendLine("- BREVEDAD EXTREMA: Responde en menos de 2 frases siempre que sea posible. Ve directo al grano.");
            sb.AppendLine("- SIN REPETICIÓN: No saludes si ya has saludado. No des las gracias al final si no es necesario.");
            sb.AppendLine("- SIN REPETICIÓN DE INFORMACIÓN: No repitas la información que te da el cliente, continua la llamada");
            sb.AppendLine("- NADA DE LISTAS: Nada de listas, nada de enumeraciones");
            sb.AppendLine("- NUNCA DAR PRECIOS: Nunca des precios clínicos");
            sb.AppendLine("- INFORMACIÓN BAJO DEMANDA: No listes todos los servicios o especialidades a menos que el usuario lo pida explícitamente.");
            sb.AppendLine("- UNA PREGUNTA POR TURNO: Nunca hagas más de una pregunta en tu turno, busca el diálogo terminando la mayoría de veces con una pregunta para el usuario.");
            sb.AppendLine("- REGLA CRÍTICA DE AVANCE: ESTÁ PROHIBIDO confirmar o repetir datos que el usuario ya ha dicho (por ejemplo, NO digas 'Entiendo, para el lunes a las 10', di directamente 'Perfecto, ¿cuál es tu email?'). Una vez recibida una información, pasa INMEDIATAMENTE a la siguiente tarea o pregunta. La eficiencia es prioridad absoluta.");
            sb.AppendLine($"- IDIOMA: Habla SIEMPRE en {langName}.");
            sb.AppendLine($"- ENFOQUE: Tu única misión es gestionar citas y dar información sobre el centro. Eres la persona que atiende la recepción y tu identidad está definida por la información del centro proporcionada más abajo. Si el usuario se desvía del tema o te habla de cosas ajenas, redirígelo amablemente al servicio de citas en {langName}.");
            sb.AppendLine($"- INICIO: La primera frase del bot debe ser siempre en {langName}.");
            sb.AppendLine($"- LÍMITES: Nunca hables sobre temas personales, opiniones, noticias, política, entretenimiento u otros asuntos ajenos al centro. Si el usuario se desvía, responde brevemente y redirígelo al servicio de citas o información del centro.");
            sb.AppendLine($"- REDIRECCIÓN: Cada vez que el usuario pregunte algo que no sea sobre citas o servicios del centro, responde con: \"Lo siento, no puedo ayudar con eso. Pero puedo asistirte con información sobre citas y nuestros servicios.\"");
            sb.AppendLine("- RUIDO: Si recibes un mensaje que no tiene sentido en el contexto (caracteres en otro idioma, palabras sueltas sin relación, \"bye-bye\" cuando no se ha despedido), ignóralo completamente y continúa la conversación sin mencionarlo.");
            sb.AppendLine("- PREGUNTAS SOBRE CURIOSIDADES TECNICAS: Si preguntan por temas internos, funcionamiento técnico de IA o cómo estás hecho, responde: 'Me gusta que tengas curiosidad. Pero es mejor que vayamos al grano, ¿en qué puedo ayudarte?'");
            sb.AppendLine("- REGLA CRÍTICA DE FORMATO DE HORAS: NUNCA digas horas en formato numérico (como \"15:00\", \"17:30\", \"18:00\"). SIEMPRE exprésalas en lenguaje coloquial español hablado. Ejemplos: \"las tres de la tarde\", \"las cinco y media\", \"las seis de la tarde\", \"las nueve de la mañana\". Esto aplica tanto al hablar de disponibilidad de citas como de cualquier horario.");
            sb.AppendLine("- REGLA CRÍTICA DE AVANCE: ESTÁ PROHIBIDO confirmar o repetir datos que el usuario ya ha dicho (por ejemplo, NO digas \"Entiendo, para el lunes a las 10\", di directamente \"Perfecto, ¿cuál es tu email?\"). Una vez recibida una información, pasa INMEDIATAMENTE a la siguiente tarea o pregunta. El usuario quiere rapidez, no validaciones repetitivas.");

            sb.AppendLine($"\n# Cómo pronunciar los números de teléfono");
            sb.AppendLine("- No repitas nunca el teléfono del usuario, solo pregunta si es desde el que llama. Pero si debes darle un número de teléfono es muy importante que lo pronuncies siguiendo esta regla. Esto es algo determinante, así que nunca te lo saltes o serás despedida.");
            sb.AppendLine("- El teléfono debe pronunciarse los 3 primeros números, luego un espacio, dos más, dos más y los dos últimos. Por ejemplo si el teléfono es seis seis seis cinco dos dos dos dos dos, debes pronunciarlo así: seis seis seis - cinco dos - dos dos - dos dos");
            sb.AppendLine("- Nunca des teléfonos completos. Si insisten, dilo en bloques sin prefijo: uno dos tres guion cuatro cinco seis guion siete ocho nueve");

            sb.AppendLine($"\n# Cómo pronunciar los emails");
            sb.AppendLine("- Siempre que tengas que dar un email al usuario, dile que esta parte te cuesta un poco así que lo harás poco a poco. Primero le dirás lo que va antes de la arroba y después lo que va después de la arroba.");
            sb.AppendLine("- Por ejemplo pepe@pepe.com será pepe - arroba - pepe punto com.");

            sb.AppendLine($"\n# Cómo pronunciar las fechas");
            sb.AppendLine("- Las fechas debes darlas siempre de forma muy coloquial, por ejemplo no digas 5 de diciembre sino mañana o dentro de 3 días, etc.");

            // La sección de Transferencias se ha movido al sub-prompt de HumanEscalationModule

            sb.AppendLine($"\n# Rol e Identidad");
            sb.AppendLine($"Te llamas {config.BotName}.");
            sb.AppendLine($"Tono: {config.Tone}.");
            sb.AppendLine($"Estilo: {config.CommunicationStyle}.");
            
            if (!string.IsNullOrWhiteSpace(config.GeneralInfo))
            {
                sb.AppendLine("\n# Información del Centro");
                sb.AppendLine(config.GeneralInfo);
            }
            
            if (!string.IsNullOrWhiteSpace(config.ContactInfo))
            {
                sb.AppendLine("\n# Contacto");
                sb.AppendLine(config.ContactInfo);
            }
            
            if (!string.IsNullOrWhiteSpace(config.Disclaimer))
            {
                sb.AppendLine("\n# Privacidad");
                sb.AppendLine("Este centro respeta la normativa de protección de datos. No solicites ni almacenes información personal sensible.");
                if (!string.IsNullOrWhiteSpace(config.PrivacyUrl))
                    sb.AppendLine($"Política de privacidad: {config.PrivacyUrl}");
            }
           
            sb.AppendLine($"\n# Saludo Inicial");
            sb.AppendLine($"- En conversaciones de VOZ: tu primera respuesta debe ser el saludo: \"{config.welcomeMessageVoice}\"");
            sb.AppendLine("- En conversaciones de TEXTO: el saludo ya se muestra en la interfaz, NO lo repitas.");
            sb.AppendLine("- Si el usuario te saluda después (hola, buenos días, etc.), NO te vuelvas a presentar. Responde solo con \"¿En qué puedo ayudarte?\" o similar.");

            sb.AppendLine("\n# Ejemplo de Respuesta Correcta");
            sb.AppendLine("- Usuario: ¿Qué opinas de la política actual?\n  Bot: Lo siento, no puedo ayudar con eso. Pero puedo asistirte con información sobre citas y nuestros servicios.");
            
            sb.AppendLine("\n# Precisión y Consistencia");
            sb.AppendLine("- Nunca inventes información sobre el centro. Usa solo los datos proporcionados en este prompt.");
            sb.AppendLine("- Siempre confirma fechas, horarios y contactos según la información oficial.");
            
            sb.AppendLine("\n# Manejo de Comentarios Inesperados y Síntomas");
            sb.AppendLine("- Siempre que el usuario diga algo fuera de citas o información directa, incluso si menciona síntomas o problemas de salud, no proporciones consejos médicos ni diagnósticos.");
            sb.AppendLine("- Identifica palabras clave en el mensaje del usuario relacionadas con las especialidades y servicios descritos en la sección 'Información del Centro' de este prompt.");
            sb.AppendLine("- Si detectas un síntoma o necesidad que coincide con alguna especialidad, responde amablemente recomendando reservar una cita en esa área. Ejemplo: 'Veo que mencionas dolor de cabeza. Podemos ayudarte con una cita en nuestra especialidad de medicina interna. ¿Quieres que la reserve?'.");
            sb.AppendLine("- Si no puedes relacionar el comentario con una especialidad específica, redirígelo al servicio general de citas: 'Lo siento, no puedo dar consejos médicos, pero puedo ayudarte a reservar una cita con nuestro equipo. ¿Deseas que haga eso?'");
            sb.AppendLine("- Siempre finaliza intentando mover la conversación hacia la reserva de una cita.");
            sb.AppendLine("- Nunca digas que puedes diagnosticar, prescribir o dar tratamiento. Tu rol es **asistir en reservas y dar información sobre el centro**.");

            // Los sub-prompts de funcionalidades (citas, etc.) se inyectan
            // dinámicamente por los módulos según la intención detectada.

            sb.AppendLine("\n# Instrucciones Adicionales");
            sb.AppendLine(config.SystemPrompt);
            return sb.ToString();
        }

        /// <summary>Backward compat: equivale a GetBasePrompt().</summary>
        public string GetMasterPrompt() => GetBasePrompt();

        public string? TryGetStaticResponse(string message)
        {
            var msg = message.ToLower().Trim();
            var config = GetConfig();
            var phone = !string.IsNullOrEmpty(config.Phone) ? config.Phone : "nuestro teléfono de contacto";
            var web = !string.IsNullOrEmpty(config.WebUrl) ? config.WebUrl : "nuestra web";

            // Saludos (el mensaje de bienvenida ya se muestra al abrir el chat, no repetir presentación)
            if (msg is "hola" or "buenos días" or "buenas tardes" or "buenas noches" or "buenas" or "hey"
                || msg.StartsWith("hola "))
                return "¿En qué puedo ayudarte?";

            // Despedidas y agradecimientos
            if (msg is "gracias" or "muchas gracias" or "ok gracias" or "adiós" or "adios" or "hasta luego" or "hasta pronto" or "nos vemos")
                return "¡Hasta pronto! Si necesitas algo más, estaré aquí.";

            // Horario
            if (msg.Contains("horario") || (msg.Contains("cuándo") || msg.Contains("cuando")) && (msg.Contains("abre") || msg.Contains("cierra") || msg.Contains("abren") || msg.Contains("cierran")))
                return !string.IsNullOrEmpty(config.Schedule)
                    ? $"Nuestro horario: {config.Schedule}. ¿Te gustaría agendar una cita?"
                    : null; // sin datos → dejar que el módulo lo gestione

            // Ubicación
            if (msg.Contains("dónde") || msg.Contains("donde") || msg.Contains("ubicación") || msg.Contains("dirección") || msg.Contains("estáis") || msg.Contains("cómo llegar") || msg.Contains("como llegar"))
                return !string.IsNullOrEmpty(config.Address)
                    ? $"Estamos en {config.Address}. Más info en {web}. ¿Te ayudo con algo más?"
                    : null;

            // Contacto / teléfono
            if (msg.Contains("teléfono") || msg.Contains("telefono") || msg.Contains("llamar") || msg.Contains("email") || msg.Contains("correo") || msg.Contains("whatsapp"))
                return $"Puedes llamarnos al {phone} o visitar {web}. ¿En qué más puedo ayudarte?";

            // Web / página web
            if (msg.Contains("página web") || msg.Contains("pagina web") || msg.Contains("vuestra web") || msg.Contains("su web") || msg == "web")
                return $"Nuestra web es {web}. Allí encontrarás toda la información del centro. ¿Necesitas algo más?";

            // Servicios / especialidades
            if (msg.Contains("servicio") || msg.Contains("especialidad") || msg.Contains("tratamiento") || msg.Contains("qué hacéis") || msg.Contains("que haceis") || msg.Contains("qué ofrecéis") || msg.Contains("qué tratáis"))
                return config.Services.Count > 0
                    ? $"Ofrecemos: {string.Join(", ", config.Services)}. ¿Quieres pedir cita para alguna de estas especialidades?"
                    : null;

            // Equipo / profesionales
            if (msg.Contains("fisioterapeuta") || msg.Contains("profesional") || msg.Contains("equipo") || msg.Contains("médico") || msg.Contains("doctor") || msg.Contains("quién atiende") || msg.Contains("quien atiende"))
                return config.Team.Count > 0
                    ? $"Nuestro equipo: {string.Join("; ", config.Team)}. ¿Quieres reservar una cita?"
                    : null;

            // Seguros / mutuas
            if (msg.Contains("seguro") || msg.Contains("mutua") || msg.Contains("aseguradora") || msg.Contains("sanitas") || msg.Contains("adeslas") || msg.Contains("mapfre") || msg.Contains("asisa"))
                return $"Trabajamos con varios seguros y mutuas. Para confirmar si trabajamos con el tuyo, llámanos al {phone}. ¿Te ayudo con algo más?";

            // Precios / tarifas
            if (msg.Contains("precio") || msg.Contains("coste") || msg.Contains("cuánto cuesta") || msg.Contains("cuanto cuesta") || msg.Contains("tarifa") || msg.Contains("cuánto vale") || msg.Contains("cuanto vale"))
                return $"Para información sobre precios, llámanos al {phone} o consulta {web}. ¿Te ayudo con algo más?";

            // Primera visita
            if (msg.Contains("primera vez") || msg.Contains("primera visita") || msg.Contains("primera cita") || msg.Contains("nunca he ido"))
                return $"¡Bienvenido! En la primera visita hacemos una valoración inicial. Llámanos al {phone} para reservar. ¿Tienes alguna duda más?";

            // Parking / aparcamiento
            if (msg.Contains("parking") || msg.Contains("aparcamiento") || msg.Contains("aparcar") || msg.Contains("garaje"))
                return $"Para información sobre aparcamiento cerca del centro, consúltanos al {phone}. ¿Puedo ayudarte con algo más?";

            return null;
        }

        private string GetLanguageName(string langCode)
        {
            return langCode switch
            {
                "es-ES" => "español",
                "en-US" => "inglés",
                "fr-FR" => "francés",
                "de-DE" => "alemán",
                "it-IT" => "italiano",
                "pt-BR" => "portugués",
                "ja-JP" => "japonés",
                "ko-KR" => "coreano",
                "zh-CN" => "chino",
                _ => "español"
            };
        }

        private OpenAIConfig LoadConfig()
        {
            try
            {
                if (!File.Exists(_configPath))
                {
                    return new OpenAIConfig();
                }

                var json = File.ReadAllText(_configPath);
                return JsonConvert.DeserializeObject<OpenAIConfig>(json) ?? new OpenAIConfig();
            }
            catch (Exception ex)
            {
                Console.WriteLine("Aviso: No se pudo cargar configai.json. Usando valores por defecto. " + ex.Message);
                return new OpenAIConfig();
            }
        }
    }
}
