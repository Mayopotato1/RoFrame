using System.Threading;
using System.Windows;
using System.Windows.Media;
using Wpf.Ui.Appearance;
using Wpf.Ui.Controls;

namespace RobloxFpsUnlocker;

public partial class App : Application
{
    private Mutex? instance;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        instance = new Mutex(true, @"Local\RobloxFpsUnlocker", out bool first);
        if (!first)
        {
            System.Windows.MessageBox.Show("RoFrame is already open.", "RoFrame");
            Shutdown();
            return;
        }

        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        ApplyTheme(this);
        MainWindow = new MainWindow(new Settings(localAppData));
        MainWindow.Show();
    }

    internal static void ApplyTheme(Application application)
    {
        ApplicationThemeManager.Apply(ApplicationTheme.Dark, WindowBackdropType.None, updateAccent: false);
        var accent = ((SolidColorBrush)application.FindResource("PurpleBrush")).Color;
        var hover = ((SolidColorBrush)application.FindResource("AccentHoverBrush")).Color;
        var pressed = ((SolidColorBrush)application.FindResource("AccentPressedBrush")).Color;
        ApplicationAccentColorManager.Apply(accent, accent, hover, pressed);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        instance?.Dispose();
        base.OnExit(e);
    }
}
