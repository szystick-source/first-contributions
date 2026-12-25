using System.Globalization;
using Album.Media;
using Album.UI;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;

namespace Album;

public sealed class App : Application
{
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var w = new MainWindow();
            desktop.MainWindow = w;
            Program.Woken += () => Dispatcher.UIThread.Post(() => { if (w.WindowState == Avalonia.Controls.WindowState.Minimized) w.WindowState = Avalonia.Controls.WindowState.Normal; w.Activate(); });
            desktop.Exit += (_, _) => Film.WaitForAll();
        }
        base.OnFrameworkInitializationCompleted();
    }
}

public static class Program
{
    public static event Action? Woken;

    [STAThread]
    public static void Main(string[] args)
    {
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("pl-PL");
        // Dwa albumy naraz nadpisywałyby sobie podpisy, więc drugi tylko budzi pierwszy.
        using var one = new Mutex(true, "Album.jeden", out var mine);
        if (OperatingSystem.IsWindows())
        {
            var bell = new EventWaitHandle(false, EventResetMode.AutoReset, "Album.obudz");
            if (!mine) { bell.Set(); return; }
            new Thread(() => { while (bell.WaitOne()) Woken?.Invoke(); }) { IsBackground = true }.Start();
        }
        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>().UsePlatformDetect().With(new Win32PlatformOptions
    {
        // Najpierw karta graficzna, potem procesor. ALBUM_BEZ_KARTY=1 omija kartę, gdy sterownik rysuje czarne okno.
        RenderingMode = Environment.GetEnvironmentVariable("ALBUM_BEZ_KARTY") == "1" ? [Win32RenderingMode.Software] : [Win32RenderingMode.AngleEgl, Win32RenderingMode.Software],
        CompositionMode = Environment.GetEnvironmentVariable("ALBUM_BEZ_KARTY") == "1" ? [Win32CompositionMode.RedirectionSurface] : [Win32CompositionMode.WinUIComposition, Win32CompositionMode.DirectComposition, Win32CompositionMode.RedirectionSurface],
    });
}
