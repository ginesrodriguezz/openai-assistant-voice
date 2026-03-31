namespace OpenAIWeb.Models.Config
{
    public class OpenAIConfig
    {
        public string ApiKey { get; set; } = string.Empty;
        public string Model { get; set; } = "gpt-4o";
        public string Voice { get; set; } = "alloy";
        public double Speed { get; set; } = 1.0;
        public double Temperature { get; set; } = 0.7;
        public int MaxTokens { get; set; } = 1000;
        public string Language { get; set; } = "es-ES";
        public string SystemPrompt { get; set; } = "Eres un asistente útil.";
        public string RealtimeModel { get; set; } = "gpt-4o-realtime-preview";
        public string BotName { get; set; } = "Asistente";
        
        // Tab 1
        public string Tone { get; set; } = "Amable y Profesional";
        public string CommunicationStyle { get; set; } = "Directo y conciso";
        
        // Tab 2
        public string WelcomeMessage { get; set; } = "Hola, ¿en qué puedo ayudarte?";
        public string welcomeMessageVoice { get; set; } = "Hola, soy tu asistente virtual. ¿Cómo puedo ayudarte hoy?";
        public string GeneralInfo { get; set; } = "";
        public string ContactInfo { get; set; } = "";
        public string Disclaimer { get; set; } = "Este es un asistente de IA.";
        public string PrivacyUrl { get; set; } = "";

        // Datos estructurados del centro (usados por respuestas estáticas y módulos)
        public string Phone { get; set; } = "";
        public string WebUrl { get; set; } = "";
        public string Address { get; set; } = "";
        public string Schedule { get; set; } = "";
        public List<string> Services { get; set; } = new();
        public List<string> Team { get; set; } = new();

        // Habilitación de módulos por cliente (vacío = todos habilitados)
        public List<string> EnabledModules { get; set; } = new();
    }
}
