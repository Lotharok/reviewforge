using CodeReview.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;

namespace CodeReview.Tests.Services;

public class ReportServiceTests
{
    private readonly Mock<IConfiguration> _configuration = new();
    private readonly Mock<ILogger<ReportService>> _logger = new();

    private ReportService CreateSut()
    {
        _configuration.Setup(c => c["Reports:Directory"])
                .Returns(Path.Combine(Path.GetTempPath(), "test-reports"));
        return new ReportService(_configuration.Object, _logger.Object);
    }

    [Fact]
    public void ParseSummary_WithValidReport_ReturnsCorrectCounts()
    {
        var sut = CreateSut();

        var report = """
            # Code Review Report

            ## Summary
            | 🔴 Bloqueantes | 3 |
            | 🟡 Mejoras Recomendadas | 5 |
            | 🔵 Sugerencias Menores | 2 |

            ## Decision
            **Requiere Cambios**
            """;

        var (blockers, improvements, minor, decision) = sut.ParseSummary(report);

        Assert.Equal(3, blockers);
        Assert.Equal(5, improvements);
        Assert.Equal(2, minor);
        Assert.Equal("Requires Changes", decision);
    }

    [Fact]
    public void ParseSummary_WithApprovedDecision_ReturnsApproved()
    {
        var sut = CreateSut();

        var report = """
            # Code Review Report

            | **Aprobado** | 
            """;

        var (_, _, _, decision) = sut.ParseSummary(report);

        Assert.Equal("Approved", decision);
    }

    [Fact]
    public void ParseSummary_WithEmptyReport_ReturnsDefaults()
    {
        var sut = CreateSut();

        var (blockers, improvements, minor, decision) = sut.ParseSummary("");

        Assert.Equal(0, blockers);
        Assert.Equal(0, improvements);
        Assert.Equal(0, minor);
        Assert.Equal("Requires Changes", decision);
    }

    [Fact]
    public void GetNextIteration_WhenNoReports_ReturnsOne()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "test-reports-nonexistent-" + Guid.NewGuid());
        _configuration.Setup(c => c["Reports:Directory"]).Returns(tempDir);
        var sut = new ReportService(_configuration.Object, _logger.Object);

        var iteration = sut.GetNextIteration("proj", "repo", "feature/x");

        Assert.Equal(1, iteration);

        // Cleanup
        if (Directory.Exists(tempDir))
        {
            Directory.Delete(tempDir, true);
        }
    }

    [Fact]
    public void SaveReport_CreatesFileAndReturnsPath()
    {
        var sut = CreateSut();

        var tempDir = Path.Combine(Path.GetTempPath(), "test-reports-save-" + Guid.NewGuid());
        _configuration.Setup(c => c["Reports:Directory"]).Returns(tempDir);

        var path = sut.SaveReport("proj", "repo", "feature/x", "# Test Report", 1);

        Assert.True(File.Exists(path));
        Assert.Contains("iteration_1", path);

        // Cleanup
        if (Directory.Exists(tempDir))
        {
            Directory.Delete(tempDir, true);
        }
    }

    [Fact]
    public void ReadReport_WhenFileExists_ReturnsContent()
    {
        var sut = CreateSut();

        var tempDir = Path.Combine(Path.GetTempPath(), "test-reports-read-" + Guid.NewGuid());
        _configuration.Setup(c => c["Reports:Directory"]).Returns(tempDir);

        var testFile = Path.Combine(tempDir, "test.md");
        Directory.CreateDirectory(tempDir);
        File.WriteAllText(testFile, "# Test Content");

        var content = sut.ReadReport(testFile);

        Assert.Equal("# Test Content", content);

        // Cleanup
        if (Directory.Exists(tempDir))
        {
            Directory.Delete(tempDir, true);
        }
    }

    [Fact]
    public void ReadReport_WhenFileDoesNotExist_ReturnsNull()
    {
        var sut = CreateSut();

        var content = sut.ReadReport("nonexistent/file.md");

        Assert.Null(content);
    }

    [Fact]
    public void SaveInsightsReport_TeamScope_CreatesFileWithCorrectName()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "test-insights-" + Guid.NewGuid());
        _configuration.Setup(c => c["Reports:Directory"]).Returns(tempDir);
        var sut = new ReportService(_configuration.Object, _logger.Object);

        var from = new DateTime(2026, 1, 1);
        var to = new DateTime(2026, 1, 31);

        var path = sut.SaveInsightsReport("team", from, to, "# Insights");

        Assert.True(File.Exists(path));
        Assert.Contains("insights_team_20260101_20260131", path);

        if (Directory.Exists(tempDir))
        {
            Directory.Delete(tempDir, true);
        }
    }

    [Fact]
    public void SaveInsightsReport_DeveloperScope_SanitizesEmail()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "test-insights-" + Guid.NewGuid());
        _configuration.Setup(c => c["Reports:Directory"]).Returns(tempDir);
        var sut = new ReportService(_configuration.Object, _logger.Object);

        var from = new DateTime(2026, 1, 1);
        var to = new DateTime(2026, 1, 31);

        var path = sut.SaveInsightsReport("juan@example.com", from, to, "# Insights");

        Assert.DoesNotContain("@", Path.GetFileName(path));
        Assert.Contains("juan", Path.GetFileName(path));

        if (Directory.Exists(tempDir))
        {
            Directory.Delete(tempDir, true);
        }
    }

    [Fact]
    public void SaveInsightsReport_CreatesDirectoryIfNotExists()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "test-insights-" + Guid.NewGuid());
        _configuration.Setup(c => c["Reports:Directory"]).Returns(tempDir);
        var sut = new ReportService(_configuration.Object, _logger.Object);

        var from = new DateTime(2026, 1, 1);
        var to = new DateTime(2026, 1, 31);

        Assert.False(Directory.Exists(tempDir));

        var path = sut.SaveInsightsReport("team", from, to, "# Insights");

        Assert.True(Directory.Exists(tempDir));
        Assert.True(File.Exists(path));

        if (Directory.Exists(tempDir))
        {
            Directory.Delete(tempDir, true);
        }
    }
}
