using System.Text.RegularExpressions;

namespace OpenAIWeb.Services.Interfaces
{
    public class InputPreprocessor : IInputPreprocessor
    {
        private const int MaxLength = 2000;

        public string Sanitize(string rawInput)
        {
            if (string.IsNullOrWhiteSpace(rawInput))
                return string.Empty;

            // Eliminar caracteres de control y null bytes (preservar newlines)
            var text = new string(rawInput.Where(c => !char.IsControl(c) || c == '\n').ToArray());

            // Limitar longitud
            if (text.Length > MaxLength)
                text = text[..MaxLength];

            // Normalizar espacios múltiples
            text = Regex.Replace(text, @"\s+", " ").Trim();

            return text;
        }
    }
}
