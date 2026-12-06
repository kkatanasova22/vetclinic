namespace WebApplication1.Services.Reports;

// Контрактът отделя заявките към базата от изчисленията за справката.
public interface IReportRepository
{
    Task<IReadOnlyList<int>> GetAvailableYearsAsync(int currentYear, CancellationToken cancellationToken);

    Task<AnnualReportData> GetAnnualDataAsync(int year, CancellationToken cancellationToken);
}
