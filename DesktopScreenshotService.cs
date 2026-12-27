using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace QuickWhiteboard;

public static class DesktopScreenshotService
{
    public static async Task<Bitmap> CaptureAsync(Window parent)
    {
        if (OperatingSystem.IsWindows())
            return CaptureWindowsScreen();

        if (OperatingSystem.IsMacOS())
            return await CaptureWithScreencaptureAsync();

        if (OperatingSystem.IsLinux())
            return await CaptureWithPortalAsync(parent);

        throw new PlatformNotSupportedException("Desktop screenshots are not supported on this platform.");
    }

    private static Bitmap CaptureWindowsScreen()
    {
        const int SmXVirtualScreen = 76;
        const int SmYVirtualScreen = 77;
        const int SmCxVirtualScreen = 78;
        const int SmCyVirtualScreen = 79;
        const uint DibRgbColors = 0;
        const uint BiRgb = 0;
        const uint SrcCopy = 0x00CC0020;
        const uint CaptureBlend = 0x40000000;

        var left = GetSystemMetrics(SmXVirtualScreen);
        var top = GetSystemMetrics(SmYVirtualScreen);
        var width = GetSystemMetrics(SmCxVirtualScreen);
        var height = GetSystemMetrics(SmCyVirtualScreen);
        if (width <= 0 || height <= 0)
            throw new InvalidOperationException("The display size could not be read.");

        var screenDc = GetDC(IntPtr.Zero);
        if (screenDc == IntPtr.Zero)
            throw new InvalidOperationException("Could not access the desktop display.");

        var memoryDc = IntPtr.Zero;
        var bitmapHandle = IntPtr.Zero;
        var oldObject = IntPtr.Zero;
        try
        {
            memoryDc = CreateCompatibleDC(screenDc);
            if (memoryDc == IntPtr.Zero)
                throw new InvalidOperationException("Could not create a desktop capture buffer.");

            var info = new BitmapInfo
            {
                Header = new BitmapInfoHeader
                {
                    Size = (uint)Marshal.SizeOf<BitmapInfoHeader>(),
                    Width = width,
                    Height = -height,
                    Planes = 1,
                    BitCount = 32,
                    Compression = BiRgb,
                    SizeImage = checked((uint)(width * height * 4))
                }
            };
            bitmapHandle = CreateDIBSection(screenDc, ref info, DibRgbColors, out var bits, IntPtr.Zero, 0);
            if (bitmapHandle == IntPtr.Zero || bits == IntPtr.Zero)
                throw new InvalidOperationException("Could not allocate the screenshot image.");

            oldObject = SelectObject(memoryDc, bitmapHandle);
            if (!BitBlt(memoryDc, 0, 0, width, height, screenDc, left, top, SrcCopy | CaptureBlend))
                throw new InvalidOperationException("Windows could not capture the desktop.");

            var pixels = new byte[checked(width * height * 4)];
            Marshal.Copy(bits, pixels, 0, pixels.Length);
            for (var index = 3; index < pixels.Length; index += 4)
                pixels[index] = byte.MaxValue;

            var image = new WriteableBitmap(
                new PixelSize(width, height),
                new Vector(96, 96),
                PixelFormat.Bgra8888,
                AlphaFormat.Opaque);
            using (var frame = image.Lock())
            {
                var rowBytes = checked(width * 4);
                for (var row = 0; row < height; row++)
                    Marshal.Copy(pixels, row * rowBytes, IntPtr.Add(frame.Address, row * frame.RowBytes), rowBytes);
            }
            return image;
        }
        finally
        {
            if (oldObject != IntPtr.Zero && memoryDc != IntPtr.Zero)
                SelectObject(memoryDc, oldObject);
            if (bitmapHandle != IntPtr.Zero)
                DeleteObject(bitmapHandle);
            if (memoryDc != IntPtr.Zero)
                DeleteDC(memoryDc);
            ReleaseDC(IntPtr.Zero, screenDc);
        }
    }

    private static async Task<Bitmap> CaptureWithScreencaptureAsync()
    {
        var path = Path.Combine(Path.GetTempPath(), $"quick-whiteboard-{Guid.NewGuid():N}.png");
        try
        {
            var start = new ProcessStartInfo("/usr/sbin/screencapture")
            {
                UseShellExecute = false,
                RedirectStandardError = true
            };
            start.ArgumentList.Add("-x");
            start.ArgumentList.Add(path);
            using var process = Process.Start(start)
                ?? throw new InvalidOperationException("macOS screenshot utility could not be started.");
            var errorTask = process.StandardError.ReadToEndAsync();
            await process.WaitForExitAsync();
            var error = await errorTask;
            if (process.ExitCode != 0 || !File.Exists(path))
                throw new InvalidOperationException(string.IsNullOrWhiteSpace(error)
                    ? "macOS could not capture the screen. Check Screen Recording privacy settings."
                    : error.Trim());

            return new Bitmap(path);
        }
        finally
        {
            TryDelete(path);
        }
    }

    private static async Task<Bitmap> CaptureWithPortalAsync(Window parent)
    {
        using var monitor = StartPortalMonitor();
        var monitorErrorTask = monitor.StandardError.ReadToEndAsync();
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(2));
        try
        {
            var readyLine = await monitor.StandardOutput.ReadLineAsync(timeout.Token);
            if (readyLine is null)
            {
                var monitorError = await monitorErrorTask;
                throw new InvalidOperationException(string.IsNullOrWhiteSpace(monitorError)
                    ? "Could not connect to the Linux screenshot portal."
                    : monitorError.Trim());
            }

            var token = $"quick_whiteboard_{Guid.NewGuid():N}";
            var nativeHandle = parent.TryGetPlatformHandle();
            var parentWindow = nativeHandle is { HandleDescriptor: "XID" }
                ? $"x11:{nativeHandle.Handle.ToInt64():x}"
                : string.Empty;
            // target is only available in newer portal versions. Omitting it
            // keeps the request compatible with the Screenshot v2 interface.
            var options = $"{{'interactive': <false>, 'handle_token': <'{token}'>}}";
            var call = new ProcessStartInfo("gdbus")
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            foreach (var argument in new[]
            {
                "call", "--session", "--dest", "org.freedesktop.portal.Desktop",
                "--object-path", "/org/freedesktop/portal/desktop", "--method",
                "org.freedesktop.portal.Screenshot.Screenshot", parentWindow, options
            })
                call.ArgumentList.Add(argument);

            using var request = Process.Start(call)
                ?? throw new InvalidOperationException("Could not start gdbus for Linux screenshot capture.");
            string requestOutput;
            try
            {
                var requestOutputTask = request.StandardOutput.ReadToEndAsync(timeout.Token);
                var requestErrorTask = request.StandardError.ReadToEndAsync(timeout.Token);
                await request.WaitForExitAsync(timeout.Token);
                requestOutput = await requestOutputTask;
                var requestError = await requestErrorTask;
                if (request.ExitCode != 0)
                    throw new InvalidOperationException(string.IsNullOrWhiteSpace(requestError)
                        ? "The Linux screenshot portal rejected the request."
                        : requestError.Trim());
            }
            finally
            {
                StopProcess(request);
            }

            var requestPathMatch = Regex.Match(requestOutput, @"/org/freedesktop/portal/desktop/request/[A-Za-z0-9_/]+");
            if (!requestPathMatch.Success)
                throw new InvalidOperationException("The Linux screenshot portal returned an invalid request handle.");
            var requestPath = requestPathMatch.Value.TrimEnd('/');
            string? responseLine;
            do
            {
                responseLine = await monitor.StandardOutput.ReadLineAsync(timeout.Token);
            }
            while (responseLine is not null
                && (!responseLine.Contains(requestPath, StringComparison.Ordinal)
                    || !responseLine.Contains("Request.Response", StringComparison.Ordinal)));

            if (responseLine is null)
                throw new InvalidOperationException("The Linux screenshot portal closed without a response.");

            var statusMatch = Regex.Match(responseLine, @"uint32\s+(\d+)");
            if (!statusMatch.Success)
                throw new InvalidOperationException("The Linux screenshot portal returned an unreadable response.");
            if (statusMatch.Groups[1].Value == "1")
                throw new OperationCanceledException("Screenshot was cancelled in the desktop portal.");
            if (statusMatch.Groups[1].Value != "0")
                throw new InvalidOperationException("The Linux screenshot portal could not complete the capture.");

            var uriMatch = Regex.Match(responseLine, @"<'(?<uri>file:[^']+)'>");
            if (!uriMatch.Success || !Uri.TryCreate(uriMatch.Groups["uri"].Value, UriKind.Absolute, out var uri))
                throw new InvalidOperationException("The Linux screenshot portal did not return an image file.");

            var imagePath = uri.LocalPath;
            if (!File.Exists(imagePath))
                throw new FileNotFoundException("The screenshot portal image could not be found.", imagePath);

            try
            {
                return new Bitmap(imagePath);
            }
            finally
            {
                TryDelete(imagePath);
            }
        }
        finally
        {
            StopProcess(monitor);
            await monitorErrorTask;
        }
    }

    private static void StopProcess(Process process)
    {
        try
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
                process.WaitForExit();
            }
        }
        catch
        {
            // Cleanup must not replace the screenshot result or error.
        }
    }

    private static Process StartPortalMonitor()
    {
        var start = new ProcessStartInfo("gdbus")
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        foreach (var argument in new[]
        {
            "monitor", "--session", "--dest", "org.freedesktop.portal.Desktop"
        })
            start.ArgumentList.Add(argument);

        return Process.Start(start)
            ?? throw new InvalidOperationException("Could not start the Linux screenshot portal listener.");
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
                File.Delete(path);
        }
        catch
        {
            // A leftover temporary capture is safer than hiding the screenshot result.
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapInfoHeader
    {
        public uint Size;
        public int Width;
        public int Height;
        public ushort Planes;
        public ushort BitCount;
        public uint Compression;
        public uint SizeImage;
        public int XPelsPerMeter;
        public int YPelsPerMeter;
        public uint ClrUsed;
        public uint ClrImportant;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapInfo
    {
        public BitmapInfoHeader Header;
        public uint Colors;
    }

    [DllImport("user32.dll")]
    private static extern int GetSystemMetrics(int index);

    [DllImport("user32.dll")]
    private static extern IntPtr GetDC(IntPtr window);

    [DllImport("user32.dll")]
    private static extern int ReleaseDC(IntPtr window, IntPtr deviceContext);

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateCompatibleDC(IntPtr deviceContext);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteDC(IntPtr deviceContext);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteObject(IntPtr handle);

    [DllImport("gdi32.dll")]
    private static extern IntPtr SelectObject(IntPtr deviceContext, IntPtr handle);

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateDIBSection(
        IntPtr deviceContext,
        ref BitmapInfo info,
        uint usage,
        out IntPtr bits,
        IntPtr section,
        uint offset);

    [DllImport("gdi32.dll")]
    private static extern bool BitBlt(
        IntPtr destination,
        int x,
        int y,
        int width,
        int height,
        IntPtr source,
        int sourceX,
        int sourceY,
        uint operation);
}
