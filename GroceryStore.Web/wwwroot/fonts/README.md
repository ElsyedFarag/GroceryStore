# Arabic font for PDF export (optional)

Report PDFs (GroceryStore.Infrastructure/Reporting/ReportExportService.cs) render using
"Tahoma" by default, which is bundled with every Windows install and reads Arabic fine.

If you'd like the exported PDFs to use the same "Cairo" font as the web UI:

1. Download the OFL-licensed Cairo font, e.g. from Google Fonts:
   https://fonts.google.com/specimen/Cairo
2. Place `Cairo-Regular.ttf` and `Cairo-Bold.ttf` in this folder.
3. In `GroceryStore.Infrastructure/DependencyInjection.cs`, uncomment the font
   registration block inside `AddInfrastructure(...)`.
4. In `ReportExportService.cs`, change `PdfFontFamily` from `"Tahoma"` to `"Cairo"`.

This step was left manual because this environment has no internet access to font CDNs.
