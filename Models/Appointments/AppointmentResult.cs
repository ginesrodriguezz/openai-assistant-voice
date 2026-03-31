namespace OpenAIWeb.Models.Appointments;

public class AppointmentResult
{
    public bool Success { get; set; }
    public string? AppointmentId { get; set; }
    public string Message { get; set; } = string.Empty;
    public Appointment? Appointment { get; set; }
}
