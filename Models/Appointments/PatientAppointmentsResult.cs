using System.Collections.Generic;

namespace OpenAIWeb.Models.Appointments;

public class PatientAppointmentsResult
{
    public string Message { get; set; } = string.Empty;

    public List<Appointment> Appointments { get; set; } = new();
}

