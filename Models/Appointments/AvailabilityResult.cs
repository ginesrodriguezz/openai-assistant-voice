namespace OpenAIWeb.Models.Appointments;

public class AvailabilityResult
{
    public bool Available { get; set; }
    public string Specialty { get; set; } = string.Empty;
    public string Date { get; set; } = string.Empty;
    public List<string> AvailableSlots { get; set; } = new();
}
