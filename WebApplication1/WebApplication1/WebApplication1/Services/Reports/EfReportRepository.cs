using Microsoft.EntityFrameworkCore;
using WebApplication1.Data;

namespace WebApplication1.Services.Reports;

// Repository-ят изпълнява LINQ заявките към EF Core.
public sealed class EfReportRepository : IReportRepository
{
    private readonly VetClinicDbContext _context;

    public EfReportRepository(VetClinicDbContext context) => _context = context;

    public async Task<IReadOnlyList<int>> GetAvailableYearsAsync(int currentYear, CancellationToken cancellationToken)
    {
        return await _context.Appointments.AsNoTracking()
            .Select(appointment => appointment.AppointmentDate.Year)
            .Where(year => year <= currentYear)
            .Distinct()
            .ToListAsync(cancellationToken);
    }

    public async Task<AnnualReportData> GetAnnualDataAsync(int year, CancellationToken cancellationToken)
    {
        var start = new DateTime(year, 1, 1);
        var end = start.AddYears(1);

        var appointmentRows = await _context.Appointments.AsNoTracking()
            .Where(appointment => appointment.AppointmentDate >= start && appointment.AppointmentDate < end)
            .GroupBy(appointment => appointment.AppointmentDate.Month)
            .Select(group => new MonthlyAppointmentData(
                group.Key,
                group.Count(),
                group.Count(appointment => appointment.Status == "Completed")))
            .ToListAsync(cancellationToken);

        // Процедурите са наличните данни за стойността; отделни плащания не се пазят.
        var treatments = _context.Treatments.AsNoTracking()
            .Where(treatment => treatment.Appointment!.AppointmentDate >= start
                && treatment.Appointment.AppointmentDate < end
                && treatment.Appointment.Status != "Cancelled");
        var monthlyTreatmentRows = await treatments
            .GroupBy(treatment => treatment.Appointment!.AppointmentDate.Month)
            .Select(group => new MonthlyTreatmentData(
                group.Key,
                group.Count(),
                group.Sum(treatment => treatment.Price)))
            .ToListAsync(cancellationToken);
        var serviceRows = await treatments
            .GroupBy(treatment => treatment.TreatmentName)
            .Select(group => new ServiceUsageData(
                group.Key,
                group.Count(),
                group.Sum(treatment => treatment.Price)))
            .ToListAsync(cancellationToken);

        return new AnnualReportData(appointmentRows, monthlyTreatmentRows, serviceRows);
    }
}
