using System.Globalization;
using WebApplication1.Models;

namespace WebApplication1.Services.Reports;

// Сервизът подготвя показателите отделно от контролера и базата.
public sealed class ReportService : IReportService
{
    private readonly IReportRepository _repository;

    public ReportService(IReportRepository repository) => _repository = repository;

    public async Task<ReportsViewModel> BuildAsync(int? requestedYear, CancellationToken cancellationToken = default)
    {
        var currentYear = DateTime.Today.Year;
        var storedYears = await _repository.GetAvailableYearsAsync(currentYear, cancellationToken);
        var years = storedYears
            .Where(year => year <= currentYear)
            .Append(currentYear)
            .Distinct()
            .OrderByDescending(year => year)
            .ToArray();
        var selectedYear = requestedYear.HasValue && years.Contains(requestedYear.Value)
            ? requestedYear.Value
            : currentYear;
        var data = await _repository.GetAnnualDataAsync(selectedYear, cancellationToken);

        var appointmentsByMonth = data.AppointmentsByMonth.ToDictionary(row => row.Month);
        var treatmentsByMonth = data.TreatmentsByMonth.ToDictionary(row => row.Month);
        var maxMonthlyValue = data.TreatmentsByMonth.Count == 0 ? 0m : data.TreatmentsByMonth.Max(row => row.Value);
        var months = Enumerable.Range(1, 12).Select(month =>
        {
            appointmentsByMonth.TryGetValue(month, out var appointmentRow);
            treatmentsByMonth.TryGetValue(month, out var treatmentRow);
            var value = treatmentRow?.Value ?? 0m;
            return new MonthlyReportItem
            {
                Month = month,
                MonthName = CultureInfo.InvariantCulture.DateTimeFormat.GetAbbreviatedMonthName(month),
                AppointmentCount = appointmentRow?.Count ?? 0,
                CompletedAppointmentCount = appointmentRow?.CompletedCount ?? 0,
                TreatmentCount = treatmentRow?.Count ?? 0,
                TreatmentValue = value,
                ValueBarWidth = maxMonthlyValue <= 0
                    ? 0
                    : Math.Max(3, (int)Math.Round(value / maxMonthlyValue * 100))
            };
        }).ToArray();

        var topServices = data.Services
            .OrderByDescending(service => service.Count)
            .ThenByDescending(service => service.Value)
            .ThenBy(service => service.Name, StringComparer.OrdinalIgnoreCase)
            .Take(5)
            .ToArray();
        var maxServiceCount = topServices.Length == 0 ? 0 : topServices.Max(service => service.Count);

        return new ReportsViewModel
        {
            Year = selectedYear,
            AvailableYears = years,
            AppointmentCount = months.Sum(row => row.AppointmentCount),
            CompletedAppointmentCount = months.Sum(row => row.CompletedAppointmentCount),
            TreatmentCount = data.TreatmentsByMonth.Sum(row => row.Count),
            TotalTreatmentValue = data.TreatmentsByMonth.Sum(row => row.Value),
            Months = months,
            TopServices = topServices.Select(service => new ServiceReportItem
            {
                Name = service.Name,
                RequestCount = service.Count,
                TotalValue = service.Value,
                BarWidth = maxServiceCount == 0
                    ? 0
                    : Math.Max(3, (int)Math.Round(service.Count / (double)maxServiceCount * 100))
            }).ToArray()
        };
    }
}
