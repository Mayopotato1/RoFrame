using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Xml;
using Wpf.Ui.Controls;

namespace RobloxFpsUnlocker;

public partial class MainWindow : FluentWindow
{
    private readonly Settings settings;
    private readonly Dictionary<string, RadioButton> presets = new();
    private string selectedPreset = "60";

    internal MainWindow(Settings settings)
    {
        this.settings = settings;
        InitializeComponent();

        VersionLabel.Text = $"v{typeof(App).Assembly.GetName().Version!.ToString(3)}";
        presets.Add("Custom", CustomPreset);
        foreach (string value in Preferences.Presets.Where(value => value != "Custom"))
        {
            var button = new RadioButton
            {
                Content = value,
                GroupName = CustomPreset.GroupName,
                Style = (Style)FindResource("PresetOption"),
                Margin = new Thickness(0, 0, 8, 8)
            };
            AutomationProperties.SetName(button, value == "Unlimited" ? value : $"{value} FPS");
            if (value == "Unlimited")
                button.ToolTip = "Saves a 9999 FPS cap";

            button.Checked += Preset_Checked;
            presets.Add(value, button);
            PresetPanel.Children.Add(button);
        }

        try
        {
            SetSelection(settings.Load());
        }
        catch (Exception error) when (CanShow(error))
        {
            SetSelection(new Preferences());
            ApplyButton.IsEnabled = false;
            RefreshState(("ErrorBrush", SymbolRegular.ErrorCircle20, Explain(error)));
            return;
        }

        RefreshState();
    }

    private void SetSelection(Preferences preferences)
    {
        presets[preferences.Preset].IsChecked = true;
        CustomInput.Text = preferences.Custom;
        EnableToggle.IsChecked = preferences.Enabled;
    }

    private void Preset_Checked(object sender, RoutedEventArgs e) =>
        selectedPreset = (string)((RadioButton)sender).Content;

    private void Apply_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            bool enable = EnableToggle.IsChecked == true;
            bool writesCap = enable || settings.Load().Enabled;
            string result = settings.Apply(new Preferences(selectedPreset, CustomInput.Text), enable);
            SetSelection(settings.Load());
            if (writesCap)
                result += " Reopen Roblox to use it.";

            RefreshState(("SuccessBrush", SymbolRegular.CheckmarkCircle20, result));
        }
        catch (Exception error) when (CanShow(error))
        {
            RefreshState(error is InvalidOperationException && settings.Running
                ? ("WarningBrush", SymbolRegular.ArrowClockwise20, Explain(error))
                : ("ErrorBrush", SymbolRegular.ErrorCircle20, Explain(error)));
        }
    }

    private void Refresh_Click(object sender, RoutedEventArgs e) => RefreshState();

    private void RefreshState((string Brush, SymbolRegular Icon, string Text)? action = null)
    {
        CapFile? cap = null;
        var notice = ("MutedBrush", SymbolRegular.Info20, "Close Roblox before applying a cap.");
        try
        {
            cap = settings.ReadCap();
            SetDetection("Roblox detected", "SuccessBrush");

            var preferences = settings.Load();
            if (!ApplyButton.IsEnabled)
            {
                SetSelection(preferences);
                ApplyButton.IsEnabled = true;
            }
            if (preferences.Enabled && cap.Value != preferences.DesiredCap)
                notice = ("WarningBrush", SymbolRegular.Info20, "The configured cap differs from your saved selection. Apply to write it again.");

            if (settings.Running)
                notice = ("WarningBrush", SymbolRegular.ArrowClockwise20, "Roblox is running. Close it, apply the change, then reopen Roblox.");
        }
        catch (Exception error) when (CanShow(error))
        {
            if (cap is null)
                RefreshDetectionAfterReadError();
            notice = ("ErrorBrush", SymbolRegular.ErrorCircle20, Explain(error));
        }

        CurrentCap.Text = cap is null ? "Unavailable" : $"{cap.Value} FPS";
        var (brush, icon, text) = action ?? notice;
        if (action.HasValue && notice.Item1 != "MutedBrush" && notice.Item3 != text)
            text += Environment.NewLine + notice.Item3;

        ShowNotice(brush, icon, text, animate: action.HasValue);
    }

    private void RefreshDetectionAfterReadError()
    {
        try
        {
            if (settings.IsInstalled())
                SetDetection("Roblox detected", "SuccessBrush");
            else
                SetDetection("Roblox not found", "WarningBrush");
        }
        catch (Exception error) when (CanShow(error))
        {
            SetDetection("Detection unavailable", "WarningBrush");
        }
    }

    private void SetDetection(string text, string brush)
    {
        DetectionLabel.Text = text;
        DetectionDot.Fill = (Brush)FindResource(brush);
    }

    private void ShowNotice(string brush, SymbolRegular icon, string text, bool animate)
    {
        NoticeIcon.Foreground = (Brush)FindResource(brush);
        NoticeIcon.Symbol = icon;
        NoticeText.Text = text;
        UIElementAutomationPeer.FromElement(NoticeText)?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);

        if (animate && SystemParameters.ClientAreaAnimation)
            Notice.BeginAnimation(OpacityProperty, new DoubleAnimation(0.65, 1, TimeSpan.FromMilliseconds(180))
            {
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
            });
    }

    private static bool CanShow(Exception error) =>
        error is IOException or UnauthorizedAccessException or InvalidDataException
            or InvalidOperationException or XmlException or JsonException or DecoderFallbackException;

    private static string Explain(Exception error) => error switch
    {
        XmlException => "The Roblox settings XML is malformed.",
        JsonException => "Saved preferences are unreadable. The original-cap record is still on disk.",
        DecoderFallbackException => "The Roblox settings file uses an unsupported encoding.",
        _ => error.Message
    };
}
