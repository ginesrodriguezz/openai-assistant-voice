using OpenAIWeb.Models.Appointments;

namespace OpenAIWeb.Services.Appointments;

/// <summary>
/// Cliente HTTP para la API de gestión de citas.
/// </summary>
public class AppointmentApiClient : IAppointmentApiClient
{
    private readonly HttpClient _http;
    private readonly ILogger<AppointmentApiClient> _logger;

    public AppointmentApiClient(HttpClient http, ILogger<AppointmentApiClient> logger)
    {
        _http = http;
        _logger = logger;
    }

    public async Task<AppointmentResult> CreateAppointmentAsync(
        string patientName, string patientPhone, string specialty, string date, string time)
    {
        _logger.LogInformation("[API] CreateAppointment: {Name} | {Phone} | {Specialty} | {Date} {Time}",
            patientName, patientPhone, specialty, date, time);

        await Task.Delay(100);
        return new AppointmentResult
        {
            Success = true,
            AppointmentId = $"APT-{DateTime.UtcNow:yyyyMMddHHmmss}",
            Message = $"Cita confirmada para {patientName} el {date} a las {time}.",
            Appointment = new Appointment
            {
                PatientName = patientName,
                PatientPhone = patientPhone,
                Specialty = specialty,
                Date = date,
                Time = time,
                Status = "confirmed"
            }
        };
    }

    public async Task<AvailabilityResult> CheckAvailabilityAsync(string specialty, string date)
    {
        _logger.LogInformation("[API] CheckAvailability: {Specialty} | {Date}", specialty, date);

        await Task.Delay(50);
        return new AvailabilityResult
        {
            Available = true,
            Specialty = specialty,
            Date = date,
            AvailableSlots = new List<string> { "09:00", "10:30", "12:00", "16:00", "17:30" }
        };
    }

    public async Task<AppointmentResult> CancelAppointmentAsync(string patientName, string patientPhone)
    {
        _logger.LogInformation("[API] CancelAppointment: {Name} | {Phone}", patientName, patientPhone);

        await Task.Delay(50);
        return new AppointmentResult
        {
            Success = true,
            Message = $"La cita de {patientName} ha sido cancelada correctamente."
        };
    }

    public async Task<PatientAppointmentsResult> CheckPatientAppointmentsAsync(string patientName, string patientPhone)
    {
        _logger.LogInformation("[API] CheckPatientAppointments: {Name} | {Phone}", patientName, patientPhone);

        await Task.Delay(50);

        // Heurística simple para tener ejemplos distintos sin depender de una BD.
        var hasAppointment = !string.IsNullOrWhiteSpace(patientPhone) && patientPhone.Trim().Length >= 8;

        if (!hasAppointment)
        {
            return new PatientAppointmentsResult
            {
                Message = "No hemos encontrado citas para este paciente.",
                Appointments = new List<Appointment>()
            };
        }

        var today = DateTime.Today;
        var sampleDate = today.AddDays(1).ToString("yyyy-MM-dd");

        return new PatientAppointmentsResult
        {
            Message = "Citas encontradas.",
            Appointments = new List<Appointment>
            {
                new Appointment
                {
                    Id = "APT-SAMPLE-1",
                    PatientName = patientName,
                    PatientPhone = patientPhone,
                    Specialty = "Fisioterapia",
                    Date = sampleDate,
                    Time = "10:30",
                    Status = "confirmed"
                }
            }
        };
    }

    public async Task<AppointmentResult> ReprogramAppointmentAsync(
        string patientName,
        string patientPhone,
        string specialty,
        string oldDate,
        string oldTime,
        string newDate,
        string newTime)
    {
        _logger.LogInformation("[API] ReprogramAppointment: {Name} | {Phone} | {Specialty} | {Old} -> {New}",
            patientName, patientPhone, specialty, $"{oldDate} {oldTime}", $"{newDate} {newTime}");

        await Task.Delay(120);

        return new AppointmentResult
        {
            Success = true,
            AppointmentId = $"APT-{DateTime.UtcNow:yyyyMMddHHmmss}",
            Message = $"Perfecto, tu cita se ha reprogramado para el {newDate} a las {newTime}.",
            Appointment = new Appointment
            {
                Id = $"APT-{DateTime.UtcNow:yyyyMMddHHmmss}",
                PatientName = patientName,
                PatientPhone = patientPhone,
                Specialty = specialty,
                Date = newDate,
                Time = newTime,
                Status = "confirmed"
            }
        };
    }
}
