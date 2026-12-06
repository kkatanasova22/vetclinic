using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WebApplication1.Services;
using WebApplication1.Services.Reports;

namespace WebApplication1.Controllers;

[Authorize(Roles = "Admin")]
public class ReportsController : Controller
{
    private readonly IReportService _reportService;

    public ReportsController(IReportService reportService) => _reportService = reportService;

    // Събира годишните показатели чрез LINQ към базата.
    public async Task<IActionResult> Index(int? year)
    {
        return View(await _reportService.BuildAsync(year, HttpContext.RequestAborted));
    }

    // Сваля справката като PDF.
    public async Task<IActionResult> ExportPdf(int? year)
    {
        var report = await _reportService.BuildAsync(year, HttpContext.RequestAborted);
        var file = ReportExportService.CreatePdf(report);
        return File(file, "application/pdf", $"vetclinic-report-{report.Year}.pdf");
    }

    // Сваля справката като Excel файл.
    public async Task<IActionResult> ExportExcel(int? year)
    {
        var report = await _reportService.BuildAsync(year, HttpContext.RequestAborted);
        var file = ReportExportService.CreateExcel(report);
        return File(file, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            $"vetclinic-report-{report.Year}.xlsx");
    }

}
