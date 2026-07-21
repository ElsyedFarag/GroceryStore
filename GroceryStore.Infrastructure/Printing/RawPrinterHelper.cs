using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace GroceryStore.Infrastructure.Printing;

/// <summary>
/// Spools a raw byte stream (ESC/POS commands) directly to a Windows printer queue by name,
/// bypassing the normal GDI print pipeline entirely. This is required for ESC/POS printers:
/// a normal Windows print job would try to re-render the bytes through a driver instead of
/// sending them to the printer verbatim. This is the standard "RAW" printing pattern documented
/// by Microsoft (winspool.drv / OpenPrinter+StartDocPrinter+WritePrinter).
/// </summary>
[SupportedOSPlatform("windows")]
internal static class RawPrinterHelper
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Ansi)]
    private struct DOCINFOA
    {
        [MarshalAs(UnmanagedType.LPStr)] public string pDocName;
        [MarshalAs(UnmanagedType.LPStr)] public string? pOutputFile;
        [MarshalAs(UnmanagedType.LPStr)] public string pDataType;
    }

    [DllImport("winspool.drv", EntryPoint = "OpenPrinterA", SetLastError = true, CharSet = CharSet.Ansi, ExactSpelling = true)]
    private static extern bool OpenPrinter(string szPrinter, out IntPtr hPrinter, IntPtr pd);

    [DllImport("winspool.drv", EntryPoint = "ClosePrinter", SetLastError = true)]
    private static extern bool ClosePrinter(IntPtr hPrinter);

    [DllImport("winspool.drv", EntryPoint = "StartDocPrinterA", SetLastError = true, CharSet = CharSet.Ansi)]
    private static extern bool StartDocPrinter(IntPtr hPrinter, int level, [In] ref DOCINFOA di);

    [DllImport("winspool.drv", EntryPoint = "EndDocPrinter", SetLastError = true)]
    private static extern bool EndDocPrinter(IntPtr hPrinter);

    [DllImport("winspool.drv", EntryPoint = "StartPagePrinter", SetLastError = true)]
    private static extern bool StartPagePrinter(IntPtr hPrinter);

    [DllImport("winspool.drv", EntryPoint = "EndPagePrinter", SetLastError = true)]
    private static extern bool EndPagePrinter(IntPtr hPrinter);

    [DllImport("winspool.drv", EntryPoint = "WritePrinter", SetLastError = true)]
    private static extern bool WritePrinter(IntPtr hPrinter, IntPtr pBytes, int dwCount, out int dwWritten);

    /// <summary>Opens the named Windows printer queue and writes <paramref name="bytes"/> to it as
    /// a single RAW print job. Throws <see cref="InvalidOperationException"/> with an Arabic message
    /// (surfaced to the cashier) on any failure — wrong printer name, printer offline/paused, etc.</summary>
    public static void SendBytes(string printerName, byte[] bytes)
    {
        if (string.IsNullOrWhiteSpace(printerName))
            throw new InvalidOperationException("اسم الطابعة غير محدد في الإعدادات.");

        if (!OpenPrinter(printerName, out var hPrinter, IntPtr.Zero))
            throw new InvalidOperationException(
                $"تعذر فتح الطابعة '{printerName}'. تأكد من الاسم (يجب أن يطابق اسمها في إعدادات Windows → الأجهزة والطابعات) ومن أنها متصلة وقيد التشغيل. (Win32 Error {Marshal.GetLastWin32Error()})");

        try
        {
            var di = new DOCINFOA { pDocName = "GroceryStore Receipt", pOutputFile = null, pDataType = "RAW" };
            if (!StartDocPrinter(hPrinter, 1, ref di))
                throw new InvalidOperationException($"تعذر بدء مهمة الطباعة. (Win32 Error {Marshal.GetLastWin32Error()})");

            try
            {
                if (!StartPagePrinter(hPrinter))
                    throw new InvalidOperationException($"تعذر بدء صفحة الطباعة. (Win32 Error {Marshal.GetLastWin32Error()})");

                var unmanaged = Marshal.AllocHGlobal(bytes.Length);
                try
                {
                    Marshal.Copy(bytes, 0, unmanaged, bytes.Length);
                    if (!WritePrinter(hPrinter, unmanaged, bytes.Length, out var written) || written != bytes.Length)
                        throw new InvalidOperationException($"فشل إرسال البيانات إلى الطابعة. (Win32 Error {Marshal.GetLastWin32Error()})");
                }
                finally
                {
                    Marshal.FreeHGlobal(unmanaged);
                }

                EndPagePrinter(hPrinter);
            }
            finally
            {
                EndDocPrinter(hPrinter);
            }
        }
        finally
        {
            ClosePrinter(hPrinter);
        }
    }
}
