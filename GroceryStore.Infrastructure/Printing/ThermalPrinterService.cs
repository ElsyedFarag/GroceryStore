using System.Net.Sockets;
using GroceryStore.Application.Common;
using GroceryStore.Application.DTOs;
using GroceryStore.Application.Interfaces;
using Microsoft.Extensions.Logging;

namespace GroceryStore.Infrastructure.Printing;

/// <summary>
/// Implements <see cref="IThermalPrinterService"/>: renders the receipt with
/// <see cref="ThermalReceiptRenderer"/>, wraps it in ESC/POS init/feed/cut/drawer commands, and
/// sends the finished byte stream through whichever connection the Settings screen configured:
/// <list type="bullet">
/// <item><b>Windows</b> — spools raw bytes to a printer installed/shared in Windows by name
/// (USB printers, or a Windows-shared network printer). See <see cref="RawPrinterHelper"/>.</item>
/// <item><b>Network</b> — opens a raw TCP socket straight to the printer's own IP address, port
/// 9100 by default (the near-universal "JetDirect/raw" port almost every LAN/Wi-Fi thermal
/// printer listens on) — no driver installation needed, and works from any OS.</item>
/// </list>
/// Both the rendering step and the Windows connection mode require Windows (GDI+ / winspool.drv);
/// the Network connection mode works cross-platform except for the GDI+ rendering step itself.
/// </summary>
public class ThermalPrinterService : IThermalPrinterService
{
    private readonly IAppSettingsService _settingsService;
    private readonly string _webRootPath;
    private readonly ILogger<ThermalPrinterService> _logger;

    public ThermalPrinterService(IAppSettingsService settingsService, string webRootPath, ILogger<ThermalPrinterService> logger)
    {
        _settingsService = settingsService;
        _webRootPath = webRootPath;
        _logger = logger;
    }

    public async Task<Result> PrintReceiptAsync(SalesInvoiceDto invoice, string? cashierName = null, CancellationToken ct = default)
    {
        var store = await _settingsService.GetAsync(ct);
        if (!store.ThermalPrinterEnabled)
            return Result.Failure("الطابعة الحرارية غير مفعلة في الإعدادات.");

        if (!OperatingSystem.IsWindows())
            return Result.Failure("رسم الإيصالات للطباعة الحرارية مدعوم على أنظمة Windows فقط في هذه النسخة.");

        try
        {
            var raster = ThermalReceiptRenderer.RenderReceipt(invoice, store, cashierName, _webRootPath);
            var payload = BuildPayload(raster, store.PrinterCutPaper, store.PrinterOpenCashDrawer);
            await SendAsync(store.PrinterConnectionType, store.ThermalPrinterName, store.PrinterIpAddress, store.PrinterPort, payload, ct);

            _logger.LogInformation("Thermal receipt printed for invoice {InvoiceNumber} via {ConnectionType}.", invoice.InvoiceNumber, store.PrinterConnectionType);
            return Result.Success();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "فشلت طباعة الإيصال الحراري للفاتورة {InvoiceNumber}.", invoice.InvoiceNumber);
            return Result.Failure($"فشلت الطباعة: {ex.Message}");
        }
    }

    public async Task<Result> TestPrintAsync(CancellationToken ct = default)
    {
        var store = await _settingsService.GetAsync(ct);
        if (!store.ThermalPrinterEnabled)
            return Result.Failure("الطابعة الحرارية غير مفعلة في الإعدادات.");

        if (!OperatingSystem.IsWindows())
            return Result.Failure("رسم الإيصالات للطباعة الحرارية مدعوم على أنظمة Windows فقط في هذه النسخة.");

        try
        {
            var raster = ThermalReceiptRenderer.RenderTestSlip(store, _webRootPath);
            var payload = BuildPayload(raster, store.PrinterCutPaper, openDrawer: false);
            await SendAsync(store.PrinterConnectionType, store.ThermalPrinterName, store.PrinterIpAddress, store.PrinterPort, payload, ct);
            return Result.Success();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "فشلت الطباعة التجريبية.");
            return Result.Failure($"فشلت الطباعة التجريبية: {ex.Message}");
        }
    }

    public async Task<Result> OpenCashDrawerAsync(CancellationToken ct = default)
    {
        var store = await _settingsService.GetAsync(ct);
        if (!store.ThermalPrinterEnabled)
            return Result.Failure("الطابعة الحرارية غير مفعلة في الإعدادات.");

        try
        {
            await SendAsync(store.PrinterConnectionType, store.ThermalPrinterName, store.PrinterIpAddress, store.PrinterPort, EscPos.OpenCashDrawer(), ct);
            return Result.Success();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "فشل فتح درج النقدية.");
            return Result.Failure($"فشل فتح الدرج: {ex.Message}");
        }
    }

    private static byte[] BuildPayload(byte[] raster, bool cutPaper, bool openDrawer)
    {
        using var ms = new MemoryStream();
        void Write(byte[] b) => ms.Write(b, 0, b.Length);

        Write(EscPos.Init());
        Write(raster);
        Write(EscPos.FeedLines(3));
        if (cutPaper) Write(EscPos.CutPartial());
        if (openDrawer) Write(EscPos.OpenCashDrawer());

        return ms.ToArray();
    }

    private async Task SendAsync(string connectionType, string windowsPrinterName, string? ipAddress, int port, byte[] payload, CancellationToken ct)
    {
        if (string.Equals(connectionType, "Network", StringComparison.OrdinalIgnoreCase))
        {
            if (string.IsNullOrWhiteSpace(ipAddress))
                throw new InvalidOperationException("عنوان IP الخاص بالطابعة غير محدد في الإعدادات.");

            using var client = new TcpClient();
            var connectTask = client.ConnectAsync(ipAddress, port <= 0 ? 9100 : port, ct).AsTask();
            if (await Task.WhenAny(connectTask, Task.Delay(TimeSpan.FromSeconds(5), ct)) != connectTask)
                throw new InvalidOperationException($"تعذر الاتصال بالطابعة على {ipAddress}:{port} (انتهت المهلة). تأكد أن الطابعة متصلة بنفس الشبكة.");
            await connectTask; // observe any connection exception

            await using var stream = client.GetStream();
            await stream.WriteAsync(payload, ct);
            await stream.FlushAsync(ct);
        }
        else
        {
            // "Windows": spooled synchronously via winspool.drv, so it's dispatched to a background
            // thread to avoid blocking the request pipeline on a (usually fast, but blocking) Win32 call.
            if (!OperatingSystem.IsWindows())
                throw new InvalidOperationException("طباعة Windows المحلية غير مدعومة على هذا النظام.");

#pragma warning disable CA1416 // guarded by OperatingSystem.IsWindows() check above; the analyzer can't see through this lambda
            await Task.Run(() => RawPrinterHelper.SendBytes(windowsPrinterName, payload), ct);
#pragma warning restore CA1416
        }
    }
}
