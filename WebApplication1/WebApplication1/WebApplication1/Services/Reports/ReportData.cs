namespace WebApplication1.Services.Reports;

public sealed record MonthlyAppointmentData(int Month, int Count, int CompletedCount);

public sealed record MonthlyTreatmentData(int Month, int Count, decimal Value);

public sealed record ServiceUsageData(string Name, int Count, decimal Value);

public sealed record AnnualReportData(
    IReadOnlyList<MonthlyAppointmentData> AppointmentsByMonth,
    IReadOnlyList<MonthlyTreatmentData> TreatmentsByMonth,
    IReadOnlyList<ServiceUsageData> Services);
