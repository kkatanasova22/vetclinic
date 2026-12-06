using WebApplication1.Models;

namespace WebApplication1.Services.Reports;

public interface IReportService
{
    Task<ReportsViewModel> BuildAsync(int? requestedYear, CancellationToken cancellationToken = default);
}
