using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using System.Windows.Media.Imaging;

namespace Zephrys;

// Coordinates are client pixels normalized by game height. The right-hand
// card is on top in the overlapping part of the fan.
internal static class HandLayout
{
    public static double Center(int count, int position) =>
        -.035 + (position - (count + 1) / 2.0) * Math.Min(.127, .48 / count);

    public static int Hit(int count, double width, double height, double x, double y)
    {
        if (count < 1 || height <= 0 || x < 0 || x >= width || y < .845 * height || y >= height) return 0;
        for (int i = count; i >= 1; --i)
        {
            double cx = Center(count, i);
            double bend = count < 4 ? 0 : (i - 1 - count / 2) / (double)count;
            double dx = (x - width / 2) / height - cx;
            double dy = y / height - .95 - .026 * count * bend * bend;
            var (sin, cos) = Math.SinCos(bend * .86);
            if (Math.Abs(dx * cos + dy * sin) <= .0625 && Math.Abs(dy * cos - dx * sin) <= .094)
                return i;
        }
        return 0;
    }
}

internal sealed class Hover : IDisposable
{
    [StructLayout(LayoutKind.Sequential)] struct PointPx { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] struct RectPx { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll")] static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(nint hwnd, out int pid);
    [DllImport("user32.dll")] static extern bool GetClientRect(nint hwnd, out RectPx rect);
    [DllImport("user32.dll")] static extern bool ClientToScreen(nint hwnd, ref PointPx point);
    [DllImport("user32.dll")] static extern bool GetCursorPos(out PointPx point);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] static extern int GetWindowLongW(nint hwnd, int index);
    [DllImport("user32.dll")] static extern int SetWindowLongW(nint hwnd, int index, int value);
    [DllImport("user32.dll")] static extern bool SetWindowPos(nint hwnd, nint after, int x, int y, int w, int h, uint flags);

    readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(50) };
    Preview[] previews = [];
    Preview? shown;
    int lastPid;
    bool hearthstone;
    Window? window;
    nint handle;

    public Hover()
    {
        timer.Tick += Tick;
        timer.Start();
    }

    public void Update(Preview[] input) => previews = input;
    public void Dispose()
    {
        timer.Stop();
        timer.Tick -= Tick;
        window?.Close();
    }

    void Tick(object? sender, EventArgs args)
    {
        try
        {
            if (!TryShow() && window?.IsVisible == true) window.Hide();
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or System.ComponentModel.Win32Exception)
        {
            // Foreground processes and HWNDs can disappear between samples.
            window?.Hide();
        }
    }

    bool TryShow()
    {
        var hwnd = GetForegroundWindow();
        if (hwnd == 0 || GetWindowThreadProcessId(hwnd, out int pid) == 0 || previews.Length == 0) return false;
        if (pid != lastPid)
        {
            using var process = Process.GetProcessById(pid);
            hearthstone = process.ProcessName.Equals("Hearthstone", StringComparison.OrdinalIgnoreCase);
            lastPid = pid;
        }
        PointPx origin = default;
        if (!hearthstone || GetAsyncKeyState(1) < 0 || !GetClientRect(hwnd, out var rect) ||
            !ClientToScreen(hwnd, ref origin) || !GetCursorPos(out var cursor)) return false;
        int count = previews[0].HandSize;
        int slot = HandLayout.Hit(count, rect.Right, rect.Bottom, cursor.X - origin.X, cursor.Y - origin.Y);
        var match = previews.FirstOrDefault(p => p.Position == slot);
        if (match == null) return false;
        if (window == null)
        {
            window = new Window
            {
                WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize,
                ShowActivated = false, ShowInTaskbar = false, Topmost = true,
                AllowsTransparency = true, Background = Brushes.Transparent, IsHitTestVisible = false,
                Width = PanelWidth, Height = PanelHeight, Focusable = false
            };
            handle = new WindowInteropHelper(window).EnsureHandle();
            const int extendedStyle = -20, transparent = 0x20, noActivate = 0x08000000, tool = 0x80;
            SetWindowLongW(handle, extendedStyle, GetWindowLongW(handle, extendedStyle) | transparent | noActivate | tool);
        }
        if (!ReferenceEquals(shown, match))
        {
            window.Content = new Viewbox { Child = Panel(match) };
            shown = match;
        }
        int width = Math.Min(rect.Right, (int)Math.Clamp(.56 * rect.Bottom, 360, 960));
        int height = (int)Math.Round(width * PanelHeight / PanelWidth);
        int x = (int)(rect.Right * .5 + rect.Bottom * HandLayout.Center(count, slot)) - width / 2;
        int y = Math.Max(0, (int)(rect.Bottom * .596) - height);
        if (!window.IsVisible) window.Show();
        const uint noActivateFlag = 0x10;
        return SetWindowPos(handle, -1, origin.X + Math.Clamp(x, 0, rect.Right - width),
            origin.Y + y, width, height, noActivateFlag);
    }

    internal const double PanelWidth = 3 * 256, PanelHeight = 388;
    static readonly Dictionary<string, BitmapImage> cache = [];

    internal static BitmapImage CardImage(string id)
    {
        if (cache.TryGetValue(id, out var cached)) return cached;
        using var stream = typeof(Hover).Assembly.GetManifestResourceStream($"Cards.{id}.png")
            ?? throw new InvalidOperationException($"Missing card image: {id}");
        var image = new BitmapImage();
        image.BeginInit();
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.StreamSource = stream;
        image.EndInit();
        image.Freeze();
        return cache[id] = image;
    }

    internal static StackPanel Panel(Preview preview)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        foreach (var wish in Predictor.Rank(preview.After))
        {
            var image = new Image
            {
                Source = CardImage(wish.Id), Width = 256, Height = PanelHeight, Stretch = Stretch.Uniform
            };
            RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
            row.Children.Add(image);
        }
        return row;
    }
}
