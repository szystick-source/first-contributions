using System.Diagnostics;
using Album.Core;
using Album.UI;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;

[assembly: AvaloniaTestApplication(typeof(Album.Tests.TestApp))]
[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace Album.Tests;

public static class TestApp
{
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>().UseSkia().UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
}

public class WindowTests : WithFolders
{
    static async Task Until(Func<bool> ok, int ms = 15000)
    {
        var t = Stopwatch.StartNew();
        while (!ok()) { Assert.True(t.ElapsedMilliseconds < ms, "za długo"); AvaloniaHeadlessPlatform.ForceRenderTimerTick(); await Task.Delay(15); }
    }

    async Task<(MainWindow, UserData)> Open(int expect)
    {
        var u = new UserData(Data) { Folder = Photos }; var w = new MainWindow(u); w.Show();
        await Until(() => w.Items.Count == expect);
        return (w, u);
    }

    static void Key(Window w, Key k) => w.KeyPressQwerty(k switch { Avalonia.Input.Key.Escape => PhysicalKey.Escape, Avalonia.Input.Key.Right => PhysicalKey.ArrowRight, Avalonia.Input.Key.Left => PhysicalKey.ArrowLeft, Avalonia.Input.Key.Space => PhysicalKey.Space, _ => PhysicalKey.Home }, RawInputModifiers.None);
    static Button Btn(Window w, string text) => w.GetVisualDescendants().OfType<Button>().First(b => b.Content as string == text || Avalonia.Automation.AutomationProperties.GetName(b) == text);
    static void Click(Button b) => b.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));

    void Year() { for (var m = 1; m <= 12; m++) for (var k = 0; k < 3; k++) Make($"i{m:00}{k}.jpg", new(m < 7 ? 2022 : 2023, m, 3 + k, 12, 0, 0)); }

    [AvaloniaFact]
    public async Task New_file_appears_without_restart()
    {
        Make("a.jpg", new(2022, 1, 1)); var (w, _) = await Open(1);
        Make("b.jpg", new(2022, 2, 1));
        var t = Stopwatch.StartNew(); await Until(() => w.Items.Count == 2, 60000);
        Assert.True(t.Elapsed.TotalSeconds < 60);
        w.Close();
    }

    [AvaloniaFact]
    public async Task Jumps_to_month_and_flips_with_keys()
    {
        Year(); var (w, _) = await Open(36);
        // Klik w kreskę na osi czasu prowadzi do jej miesiąca.
        var line = w.GetVisualDescendants().OfType<Timeline>().Single(); var september = w.Spread.SpreadOf(2023, 9);
        await Until(() => line.Bounds.Width > 10 && line.Near(line.Bounds.Width) == w.Spread.SpreadCount - 1 && line.Near(0) == 0);
        var x = Enumerable.Range(0, (int)line.Bounds.Width).First(i => line.Near(i) == september);
        var at = line.TranslatePoint(new Point(x + 2, 30), w)!.Value; w.MouseDown(at, MouseButton.Left); w.MouseUp(at, MouseButton.Left);
        Assert.Contains(9, new[] { w.Spread.LeftPage?.Month, w.Spread.RightPage?.Month });
        await Until(() => w.FocusManager!.GetFocusedElement() is not null);
        var s = w.Spread.Spread; Key(w, Avalonia.Input.Key.Left); Assert.Equal(s - 1, w.Spread.Spread);
        Click(Btn(w, "Następna kartka")); Assert.Equal(s, w.Spread.Spread);
        Key(w, Avalonia.Input.Key.Home); Assert.Equal(0, w.Spread.Spread);
        w.Close();
    }

    [AvaloniaFact]
    public async Task Show_starts_with_one_click_advances_and_ends_on_escape()
    {
        Year(); Viewer.SlideTime = TimeSpan.FromMilliseconds(300);
        var (w, _) = await Open(36);
        Click(Btn(w, "Włącz pokaz"));
        Assert.True(w.OpenViewer!.IsShow); Assert.Equal(WindowState.FullScreen, w.WindowState);
        var first = w.OpenViewer.Current; await Until(() => w.OpenViewer.Current != first);
        Key(w, Avalonia.Input.Key.Escape);
        Assert.Null(w.OpenViewer); Assert.NotEqual(WindowState.FullScreen, w.WindowState);
        Viewer.SlideTime = TimeSpan.FromSeconds(5); w.Close();
    }

    [AvaloniaFact]
    public async Task Caption_and_heart_are_there_after_reopening()
    {
        Year(); var (w, _) = await Open(36);
        var card = w.GetVisualDescendants().OfType<PhotoCard>().First();
        card.Children.OfType<CaptionBox>().Single().Text = "Pierwszy raz na kajaku";
        card.Children.OfType<HeartButton>().Single().RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Avalonia.Input.Key.Space });
        w.Close();
        var (w2, _) = await Open(36);
        Assert.Contains(w2.GetVisualDescendants().OfType<CaptionBox>(), c => c.Text == "Pierwszy raz na kajaku");
        Click(Btn(w2, "Ulubione"));
        Assert.Single(w2.Spread.Pages.SelectMany(p => p.Photos));
        w2.Close();
    }

    [AvaloniaFact]
    public async Task Whole_session_leaves_originals_untouched()
    {
        Year(); File.WriteAllText(Path.Combine(Photos, "zly.jpg"), "x");
        var before = Sums();
        var (w, _) = await Open(37);
        for (var i = 0; i < 12; i++) { Key(w, Avalonia.Input.Key.Left); await Task.Delay(30); }
        foreach (var c in w.GetVisualDescendants().OfType<PhotoCard>().ToList()) { c.Children.OfType<CaptionBox>().Single().Text = "x"; c.Children.OfType<HeartButton>().Single().RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Avalonia.Input.Key.Enter }); }
        Click(Btn(w, "Włącz pokaz")); Key(w, Avalonia.Input.Key.Right); await Task.Delay(400); Key(w, Avalonia.Input.Key.Escape);
        w.Close();
        Assert.Equal(before, Sums());
    }
}
