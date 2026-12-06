using Moq;
using WebApplication1.Services.Reports;
using Xunit;

namespace WebApplication1.Tests;

public sealed class ReportServiceTests
{
    [Fact]
    public async Task BuildAsync_UsesRequestedYearWhenAvailable()
    {
        var currentYear = DateTime.Today.Year;
        var repository = CreateRepository([currentYear - 1]);
        var service = new ReportService(repository.Object);

        var result = await service.BuildAsync(currentYear - 1, CancellationToken.None);

        Assert.Equal(currentYear - 1, result.Year);
        repository.Verify(item => item.GetAnnualDataAsync(currentYear - 1, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task BuildAsync_FallsBackToCurrentYearWhenRequestedYearIsUnavailable()
    {
        var currentYear = DateTime.Today.Year;
        var repository = CreateRepository([]);
        var service = new ReportService(repository.Object);

        var result = await service.BuildAsync(currentYear - 2, CancellationToken.None);

        Assert.Equal(currentYear, result.Year);
        repository.Verify(item => item.GetAnnualDataAsync(currentYear, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task BuildAsync_CreatesAllTwelveMonths()
    {
        var repository = CreateRepository([]);
        var service = new ReportService(repository.Object);

        var result = await service.BuildAsync(null, CancellationToken.None);

        Assert.Equal(12, result.Months.Count);
        Assert.Equal(Enumerable.Range(1, 12), result.Months.Select(month => month.Month));
    }

    [Fact]
    public async Task BuildAsync_SumsAppointmentAndTreatmentTotals()
    {
        var data = new AnnualReportData(
            [new MonthlyAppointmentData(2, 8, 3), new MonthlyAppointmentData(5, 4, 2)],
            [new MonthlyTreatmentData(2, 6, 125.50m), new MonthlyTreatmentData(5, 4, 80m)],
            []);
        var repository = CreateRepository([], data);
        var service = new ReportService(repository.Object);

        var result = await service.BuildAsync(null, CancellationToken.None);

        Assert.Equal(12, result.AppointmentCount);
        Assert.Equal(5, result.CompletedAppointmentCount);
        Assert.Equal(10, result.TreatmentCount);
        Assert.Equal(205.50m, result.TotalTreatmentValue);
    }

    [Fact]
    public async Task BuildAsync_FillsMonthsWithoutRowsWithZeroValues()
    {
        var repository = CreateRepository([], new AnnualReportData(
            [new MonthlyAppointmentData(4, 2, 1)],
            [],
            []));
        var service = new ReportService(repository.Object);

        var result = await service.BuildAsync(null, CancellationToken.None);

        var emptyMonth = result.Months.Single(month => month.Month == 3);
        Assert.Equal(0, emptyMonth.AppointmentCount);
        Assert.Equal(0, emptyMonth.TreatmentCount);
        Assert.Equal(0m, emptyMonth.TreatmentValue);
        Assert.Equal(0, emptyMonth.ValueBarWidth);
    }

    [Fact]
    public async Task BuildAsync_ScalesMonthlyBarsAgainstLargestValue()
    {
        var repository = CreateRepository([], new AnnualReportData(
            [],
            [new MonthlyTreatmentData(1, 1, 50m), new MonthlyTreatmentData(2, 1, 100m)],
            []));
        var service = new ReportService(repository.Object);

        var result = await service.BuildAsync(null, CancellationToken.None);

        Assert.Equal(50, result.Months.Single(month => month.Month == 1).ValueBarWidth);
        Assert.Equal(100, result.Months.Single(month => month.Month == 2).ValueBarWidth);
    }

    [Fact]
    public async Task BuildAsync_ReturnsFiveMostRequestedServicesInOrder()
    {
        var services = Enumerable.Range(1, 6)
            .Select(index => new ServiceUsageData($"Service {index}", index, index * 10m))
            .ToArray();
        var repository = CreateRepository([], new AnnualReportData([], [], services));
        var service = new ReportService(repository.Object);

        var result = await service.BuildAsync(null, CancellationToken.None);

        Assert.Equal(5, result.TopServices.Count);
        Assert.Equal("Service 6", result.TopServices[0].Name);
        Assert.Equal("Service 2", result.TopServices[^1].Name);
        Assert.Equal(100, result.TopServices[0].BarWidth);
    }

    [Fact]
    public async Task BuildAsync_HandlesEmptyServiceReport()
    {
        var repository = CreateRepository([], new AnnualReportData([], [], []));
        var service = new ReportService(repository.Object);

        var result = await service.BuildAsync(null, CancellationToken.None);

        Assert.Empty(result.TopServices);
        Assert.Equal(0m, result.TotalTreatmentValue);
        Assert.All(result.Months, month => Assert.Equal(0, month.ValueBarWidth));
    }

    private static Mock<IReportRepository> CreateRepository(
        IReadOnlyList<int> years,
        AnnualReportData? data = null)
    {
        var repository = new Mock<IReportRepository>();
        repository.Setup(item => item.GetAvailableYearsAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(years);
        repository.Setup(item => item.GetAnnualDataAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(data ?? new AnnualReportData([], [], []));
        return repository;
    }
}
