namespace OpenAIWeb.Services.Interfaces
{
    public interface IInputPreprocessor
    {
        /// <summary>Sanitiza la entrada del usuario: trim, control chars, longitud max.</summary>
        string Sanitize(string rawInput);
    }
}
