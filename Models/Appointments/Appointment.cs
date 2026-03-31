namespace OpenAIWeb.Models.Appointments;

public class Appointment
{
    public string Id { get; set; } = string.Empty;
    public string PatientName { get; set; } = string.Empty;
    public string PatientPhone { get; set; } = string.Empty;
    public string Specialty { get; set; } = string.Empty;
    public string Date { get; set; } = string.Empty;   // "YYYY-MM-DD"
    public string Time { get; set; } = string.Empty;   // "HH:MM"
    public string Status { get; set; } = "confirmed";
}
