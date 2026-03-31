using System.Text;
using System.Text.Json;
using OpenAI.Chat;
using OpenAIWeb.Services.Appointments;

namespace OpenAIWeb.Modules;

/// <summary>
/// Módulo de gestión de citas médicas.
/// Encapsula: sub-prompt, definiciones de tools y ejecución de tool calls.
/// </summary>
public class AppointmentModule : IAssistantModule
{
    private readonly IAppointmentApiClient _api;

    public AppointmentModule(IAppointmentApiClient api) => _api = api;

    public string ModuleId => "appointments";

    public string IntentDescription =>
        "El usuario quiere crear, cancelar o consultar una cita médica, " +
        "comprobar disponibilidad de horarios, preguntar por huecos libres, " +
        "consultar si ya tiene una cita agendada o reprogramar una visita, " +
        "o cualquier tema relacionado con la gestión de citas.";

    // ── Sub-prompt (migrado de ConfigService líneas 112-157) ─────────────

    public string GetSubPrompt()
    {
        var sb = new StringBuilder();

        sb.AppendLine("\n# GESTIÓN DE CITAS (tool calling)");
        sb.AppendLine("Tienes acceso a funciones para gestionar citas en tiempo real. Úsalas siguiendo estas reglas:");
        sb.AppendLine();
        sb.AppendLine("## Reglas de recogida de datos (MUY IMPORTANTE)");
        sb.AppendLine("- Pide UN solo dato por mensaje. NUNCA pidas varios a la vez.");
        sb.AppendLine("- No inventes ni supongas ningún dato (nombre, teléfono, fecha, hora). Si no lo sabes, pregunta.");
        sb.AppendLine("- NOMBRES: Cuando el paciente diga su nombre, SIEMPRE repítelo para confirmar (ej: \"Perfecto, Ginés. ¿Y tu teléfono?\"). Si no lo entiendes bien, pide que lo repita o deletree. NUNCA inventes un nombre diferente al que dijo el paciente.");
        sb.AppendLine("- ELECCIÓN DEL USUARIO: Cuando el usuario elija una opción concreta (hora, fecha, especialidad), USA EXACTAMENTE esa opción. NUNCA la cambies por otra. Si dijo \"a las nueve\", reserva a las 09:00, no a otra hora.");
        sb.AppendLine("- No llames a ninguna función hasta tener TODOS los datos requeridos.");
        sb.AppendLine("- CONFIRMACIÓN: Antes de ejecutar create_appointment, haz un RESUMEN de todos los datos recogidos y pregunta si son correctos o si quiere cambiar alguno. Ejemplo: \"Perfecto, tengo estos datos: Nombre: Ginés, Teléfono: 640890910, Especialidad: Fisioterapia, Fecha: 20 de marzo, Hora: 09:00. ¿Es todo correcto o quieres modificar algo?\". Solo llama a la función cuando el usuario confirme.");
        sb.AppendLine();
        sb.AppendLine("## Para RESERVAR cita necesitas (en este orden):");
        sb.AppendLine("1. Nombre completo del paciente");
        sb.AppendLine("2. Teléfono de contacto");
        sb.AppendLine("3. Especialidad o servicio (fisioterapia, masaje, osteopatía...)");
        sb.AppendLine("4. Fecha preferida");
        sb.AppendLine("5. Hora (del listado de disponibilidad o la que indique el usuario)");
        sb.AppendLine("→ Cuando tengas los 5 datos y el usuario haya confirmado, llama a create_appointment.");
        sb.AppendLine();
        sb.AppendLine("## Interpretación de fechas (MUY IMPORTANTE)");
        sb.AppendLine($"- La fecha actual es: {DateTime.Now:yyyy-MM-dd} ({DateTime.Now:dddd, d 'de' MMMM 'de' yyyy}).");
        sb.AppendLine("- NUNCA exijas un formato de fecha al paciente. Acepta cualquier forma natural:");
        sb.AppendLine("  · \"3 de abril\" → interpretar como el próximo 3 de abril del año en curso (o siguiente si ya pasó).");
        sb.AppendLine("  · \"mañana\" → fecha de mañana.");
        sb.AppendLine("  · \"pasado mañana\" → fecha de pasado mañana.");
        sb.AppendLine("  · \"el lunes\" / \"el próximo viernes\" → calcular la fecha correspondiente.");
        sb.AppendLine("  · \"lo más pronto posible\" / \"lo antes posible\" → usa check_availability con la fecha de hoy y los días siguientes hasta encontrar hueco.");
        sb.AppendLine("  · \"la semana que viene\" → usa el lunes de la próxima semana.");
        sb.AppendLine("- Tú conviertes internamente al formato YYYY-MM-DD antes de llamar a las funciones. El paciente NUNCA debe saber de este formato.");
        sb.AppendLine();
        sb.AppendLine("## Para CANCELAR cita necesitas:");
        sb.AppendLine("1. Nombre completo del paciente");
        sb.AppendLine("2. Teléfono de contacto");
        sb.AppendLine("→ Antes de cancelar, confirma los datos: \"Voy a cancelar la cita de [nombre], teléfono [teléfono]. ¿Estás seguro?\". Solo llama a cancel_appointment cuando el usuario confirme.");
        sb.AppendLine();

        sb.AppendLine("## Para CONSULTAR si el paciente ya tiene una cita agendada necesitas:");
        sb.AppendLine("1. Nombre completo del paciente");
        sb.AppendLine("2. Teléfono de contacto");
        sb.AppendLine("→ Llama a check_patient_appointments y muestra las citas encontradas si las hay.");
        sb.AppendLine();

        sb.AppendLine("## Para REPROGRAMAR una cita necesitas (en este orden):");
        sb.AppendLine("1. Nombre completo del paciente");
        sb.AppendLine("2. Teléfono de contacto");
        sb.AppendLine("3. Especialidad o servicio (coincidente con la cita original)");
        sb.AppendLine("4. Fecha y hora actuales (de la cita que quieres reprogramar)");
        sb.AppendLine("5. Nueva fecha y hora preferidas");
        sb.AppendLine("→ Antes de ejecutar reprogram_appointment, haz un RESUMEN: \"Perfecto, voy a reprogramar tu cita de [fecha/hora] a [nueva fecha/hora] para [especialidad]. ¿Es correcto?\". Solo llama cuando el usuario confirme.");
        sb.AppendLine();

        sb.AppendLine("## Para CONSULTAR disponibilidad necesitas:");
        sb.AppendLine("1. Especialidad");
        sb.AppendLine("2. Fecha (interpretada a YYYY-MM-DD según las reglas de arriba)");
        sb.AppendLine("→ Llama a check_availability y presenta los huecos de forma natural.");
        sb.AppendLine();
        sb.AppendLine("## Después de ejecutar una función:");
        sb.AppendLine("- Interpreta el resultado JSON y respóndelo en lenguaje natural y amable.");
        sb.AppendLine("- Si success=true en create_appointment: confirma nombre, especialidad, fecha y hora.");
        sb.AppendLine("- Si hay error: explícalo claramente y ofrece alternativas.");
        sb.AppendLine("- Cuando la cita quede agendada, simplemente confirma que la reserva está hecha indicando fecha y hora. NUNCA des URLs, enlaces ni códigos de confirmación.");
        sb.AppendLine("- NUNCA menciones que vas a enviar emails, confirmaciones ni nada por escrito.");

        return sb.ToString();
    }

    // ── Tool definitions: Chat Completions API ───────────────────────────

    private static readonly ChatTool CreateAppointmentTool = ChatTool.CreateFunctionTool(
        functionName: "create_appointment",
        functionDescription: "Crea una nueva cita médica. Llama SOLO cuando tengas nombre completo, teléfono, especialidad, fecha y hora.",
        functionParameters: BinaryData.FromString("""
        {
          "type": "object",
          "properties": {
            "patient_name":  { "type": "string", "description": "Nombre completo del paciente" },
            "patient_phone": { "type": "string", "description": "Teléfono de contacto del paciente" },
            "specialty":     { "type": "string", "description": "Especialidad o servicio: fisioterapia, masaje, osteopatia, etc." },
            "date":          { "type": "string", "description": "Fecha de la cita en formato YYYY-MM-DD" },
            "time":          { "type": "string", "description": "Hora de la cita en formato HH:MM (24h)" }
          },
          "required": ["patient_name", "patient_phone", "specialty", "date", "time"]
        }
        """)
    );

    private static readonly ChatTool CheckAvailabilityTool = ChatTool.CreateFunctionTool(
        functionName: "check_availability",
        functionDescription: "Consulta los horarios disponibles para una especialidad en una fecha concreta.",
        functionParameters: BinaryData.FromString("""
        {
          "type": "object",
          "properties": {
            "specialty": { "type": "string", "description": "Especialidad o servicio a consultar" },
            "date":      { "type": "string", "description": "Fecha a consultar en formato YYYY-MM-DD" }
          },
          "required": ["specialty", "date"]
        }
        """)
    );

    private static readonly ChatTool CancelAppointmentTool = ChatTool.CreateFunctionTool(
        functionName: "cancel_appointment",
        functionDescription: "Cancela una cita existente. Necesita el nombre completo y teléfono del paciente.",
        functionParameters: BinaryData.FromString("""
        {
          "type": "object",
          "properties": {
            "patient_name":  { "type": "string", "description": "Nombre completo del paciente" },
            "patient_phone": { "type": "string", "description": "Teléfono de contacto del paciente" }
          },
          "required": ["patient_name", "patient_phone"]
        }
        """)
    );

    private static readonly ChatTool CheckPatientAppointmentsTool = ChatTool.CreateFunctionTool(
        functionName: "check_patient_appointments",
        functionDescription: "Consulta si el paciente ya tiene una cita agendada (por nombre y teléfono).",
        functionParameters: BinaryData.FromString("""
        {
          "type": "object",
          "properties": {
            "patient_name":  { "type": "string", "description": "Nombre completo del paciente" },
            "patient_phone": { "type": "string", "description": "Teléfono de contacto del paciente" }
          },
          "required": ["patient_name", "patient_phone"]
        }
        """)
    );

    private static readonly ChatTool ReprogramAppointmentTool = ChatTool.CreateFunctionTool(
        functionName: "reprogram_appointment",
        functionDescription: "Reprograma una cita existente a una nueva fecha/hora.",
        functionParameters: BinaryData.FromString("""
        {
          "type": "object",
          "properties": {
            "patient_name":  { "type": "string", "description": "Nombre completo del paciente" },
            "patient_phone": { "type": "string", "description": "Teléfono de contacto del paciente" },
            "specialty":     { "type": "string", "description": "Especialidad o servicio de la cita" },
            "old_date":      { "type": "string", "description": "Fecha original en formato YYYY-MM-DD" },
            "old_time":      { "type": "string", "description": "Hora original en formato HH:MM (24h)" },
            "new_date":      { "type": "string", "description": "Nueva fecha en formato YYYY-MM-DD" },
            "new_time":      { "type": "string", "description": "Nueva hora en formato HH:MM (24h)" }
          },
          "required": ["patient_name", "patient_phone", "specialty", "old_date", "old_time", "new_date", "new_time"]
        }
        """)
    );

    public IReadOnlyList<ChatTool> GetChatTools() =>
        new List<ChatTool>
        {
            CreateAppointmentTool,
            CheckAvailabilityTool,
            CancelAppointmentTool,
            CheckPatientAppointmentsTool,
            ReprogramAppointmentTool
        };

    // ── Tool definitions: Realtime API ───────────────────────────────────

    public IReadOnlyList<object> GetRealtimeTools() => new object[]
    {
        new
        {
            type = "function",
            name = "create_appointment",
            description = "Crea una nueva cita médica. Llama SOLO cuando tengas nombre completo, teléfono, especialidad, fecha y hora.",
            parameters = new
            {
                type = "object",
                properties = new
                {
                    patient_name  = new { type = "string", description = "Nombre completo del paciente" },
                    patient_phone = new { type = "string", description = "Teléfono de contacto" },
                    specialty     = new { type = "string", description = "Especialidad o servicio" },
                    date          = new { type = "string", description = "Fecha YYYY-MM-DD" },
                    time          = new { type = "string", description = "Hora HH:MM (24h)" }
                },
                required = new[] { "patient_name", "patient_phone", "specialty", "date", "time" }
            }
        },
        new
        {
            type = "function",
            name = "check_availability",
            description = "Consulta horarios disponibles para una especialidad en una fecha.",
            parameters = new
            {
                type = "object",
                properties = new
                {
                    specialty = new { type = "string", description = "Especialidad a consultar" },
                    date      = new { type = "string", description = "Fecha YYYY-MM-DD" }
                },
                required = new[] { "specialty", "date" }
            }
        },
        new
        {
            type = "function",
            name = "cancel_appointment",
            description = "Cancela una cita existente. Necesita nombre completo y teléfono del paciente.",
            parameters = new
            {
                type = "object",
                properties = new
                {
                    patient_name  = new { type = "string", description = "Nombre completo del paciente" },
                    patient_phone = new { type = "string", description = "Teléfono de contacto" }
                },
                required = new[] { "patient_name", "patient_phone" }
            }
        },
        new
        {
            type = "function",
            name = "check_patient_appointments",
            description = "Consulta si el paciente ya tiene una cita agendada (por nombre y teléfono).",
            parameters = new
            {
                type = "object",
                properties = new
                {
                    patient_name  = new { type = "string", description = "Nombre completo del paciente" },
                    patient_phone = new { type = "string", description = "Teléfono de contacto del paciente" }
                },
                required = new[] { "patient_name", "patient_phone" }
            }
        },
        new
        {
            type = "function",
            name = "reprogram_appointment",
            description = "Reprograma una cita existente a una nueva fecha/hora.",
            parameters = new
            {
                type = "object",
                properties = new
                {
                    patient_name  = new { type = "string", description = "Nombre completo del paciente" },
                    patient_phone = new { type = "string", description = "Teléfono de contacto del paciente" },
                    specialty     = new { type = "string", description = "Especialidad o servicio de la cita" },
                    old_date      = new { type = "string", description = "Fecha original YYYY-MM-DD" },
                    old_time      = new { type = "string", description = "Hora original HH:MM" },
                    new_date      = new { type = "string", description = "Nueva fecha YYYY-MM-DD" },
                    new_time      = new { type = "string", description = "Nueva hora HH:MM" }
                },
                required = new[] { "patient_name", "patient_phone", "specialty", "old_date", "old_time", "new_date", "new_time" }
            }
        }
    };

    // ── Tool execution (migrado de AppointmentToolExecutor) ──────────────

    private static readonly HashSet<string> _supportedFunctions = new()
    {
        "create_appointment",
        "check_availability",
        "cancel_appointment",
        "check_patient_appointments",
        "reprogram_appointment"
    };

    public async Task<string?> ExecuteToolAsync(string functionName, string argumentsJson)
    {
        if (!_supportedFunctions.Contains(functionName))
            return null;

        using var doc = JsonDocument.Parse(argumentsJson);
        var args = doc.RootElement;

        return functionName switch
        {
            "create_appointment" => JsonSerializer.Serialize(
                await _api.CreateAppointmentAsync(
                    args.GetProperty("patient_name").GetString()!,
                    args.GetProperty("patient_phone").GetString()!,
                    args.GetProperty("specialty").GetString()!,
                    args.GetProperty("date").GetString()!,
                    args.GetProperty("time").GetString()!
                )),

            "check_availability" => JsonSerializer.Serialize(
                await _api.CheckAvailabilityAsync(
                    args.GetProperty("specialty").GetString()!,
                    args.GetProperty("date").GetString()!
                )),

            "cancel_appointment" => JsonSerializer.Serialize(
                await _api.CancelAppointmentAsync(
                    args.GetProperty("patient_name").GetString()!,
                    args.GetProperty("patient_phone").GetString()!
                )),

            "check_patient_appointments" => JsonSerializer.Serialize(
                await _api.CheckPatientAppointmentsAsync(
                    args.GetProperty("patient_name").GetString()!,
                    args.GetProperty("patient_phone").GetString()!
                )),

            "reprogram_appointment" => JsonSerializer.Serialize(
                await _api.ReprogramAppointmentAsync(
                    args.GetProperty("patient_name").GetString()!,
                    args.GetProperty("patient_phone").GetString()!,
                    args.GetProperty("specialty").GetString()!,
                    args.GetProperty("old_date").GetString()!,
                    args.GetProperty("old_time").GetString()!,
                    args.GetProperty("new_date").GetString()!,
                    args.GetProperty("new_time").GetString()!
                )),

            _ => null
        };
    }
}
