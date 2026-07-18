using GroceryStore.Application.DTOs;

namespace GroceryStore.Application.Interfaces;

/// <summary>
/// Renders the consolidated Reports/Index data set into downloadable files.
/// Implemented in GroceryStore.Infrastructure (QuestPDF / ClosedXML) so the Application
/// layer stays free of third-party document-generation dependencies.
/// </summary>
public interface IReportExportService
{
    byte[] ExportToPdf(ReportsExportDto data);
    byte[] ExportToExcel(ReportsExportDto data);
}
