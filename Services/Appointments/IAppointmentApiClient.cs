using OpenAIWeb.Models.Appointments;

namespace OpenAIWeb.Services.Appointments;

public interface IAppointmentApiClient
{
    Task<AppointmentResult> CreateAppointmentAsync(string patientName, string patientPhone,
        string specialty, string date, string time);

    Task<AvailabilityResult> CheckAvailabilityAsync(string specialty, string date);

    Task<AppointmentResult> CancelAppointmentAsync(string patientName, string patientPhone);

    /// <summary>
    /// Devuelve las citas encontradas para un paciente (por nombre + teléfono).
    /// </summary>
    Task<PatientAppointmentsResult> CheckPatientAppointmentsAsync(string patientName, string patientPhone);

    /// <summary>
    /// Reprograma una cita existente a una nueva fecha/hora.
    /// </summary>
    Task<AppointmentResult> ReprogramAppointmentAsync(
        string patientName,
        string patientPhone,
        string specialty,
        string oldDate,
        string oldTime,
        string newDate,
        string newTime);
}
