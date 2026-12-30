global using System.Windows;
global using System.Windows.Controls;
global using System.Windows.Media;
global using System.Windows.Media.Animation;
global using System.Windows.Input;
global using System.Windows.Automation;
global using System.Windows.Threading;
global using System.IO;
global using Microsoft.Win32;
global using V = System.Windows.VerticalAlignment;
global using H = System.Windows.HorizontalAlignment;
global using UI = System.Windows.FrameworkElement;
global using static Hub.Widgets;
using System.Windows.Shell;
using System.Windows.Markup;
using System.Windows.Media.Imaging;
namespace Hub;

public static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        var test = args.Contains("--capture");
        using var gate = new Mutex(true, @"Local\JIT.HUB." + (test ? "Smoke" : "App"), out bool first);
        if (!first) return;
        var root = test ? Path.Combine(Environment.CurrentDirectory, "smoke") : Data.Base;
        var app = new Application();
        app.DispatcherUnhandledException += (s, e) => { new Store(root).Log("UI", e.Exception); if (test) { File.WriteAllText(Path.Combine(root, "fail.txt"), e.Exception.ToString()); Environment.Exit(3); } e.Handled = true; MessageBox.Show("JIT HUB · " + T(HubViewModel.Reason(e.Exception))); };
        try
        {
            var vm = new HubViewModel(root, args.Contains("--offline"));
            var window = new Shell(vm);
            window.Loaded += async (_, _) =>
            {
                if (args is ["--updated"])
                {
                    var parent = Directory.GetParent(Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory))!.FullName;
                    if (File.Exists(Trust.Child(parent, ".hub-pending"))) Store.Write(Trust.Child(parent, ".hub-ready"), "ok");
                }
                await vm.Refresh();
                if (test) await window.Capture(root);
            };
            app.Run(window);
        }
        catch (Exception e) { new Store(root).Log("startup", e); if (test) File.WriteAllText(Path.Combine(root, "fail.txt"), e.ToString()); Environment.ExitCode = 2; }
    }
}
public static class Widgets
{
    static T Read<T>(string f) => Data.Parse<T>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, f + ".json")));
    static readonly Dictionary<string, string[]> strings = Read<Dictionary<string, string[]>>("strings");
    static readonly Dictionary<string, string> icons = Read<Dictionary<string, string>>("icons");
    public static bool English, Dark, Animate;
    public static string T(string k) => strings.TryGetValue(k, out var a) ? a[English ? 1 : 0] : k;
    public static SolidColorBrush B(string hex) { var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex)); b.Freeze(); return b; }
    public static Brush Text => B(Dark ? "#F5F5F5" : "#181818");
    public static Brush Sub => B(Dark ? "#B7BCC2" : "#595F65");
    public static Brush Base => B(Dark ? "#101112" : "#FFFFFF");
    public static Brush PanelBg => B(Dark ? "#1B1C1E" : "#F5F5F5");
    public static Brush Line => B(Dark ? "#373A3E" : "#E3E5E7");
    public static string Accent = "#06B6D4";
    public static Brush Cyan => B(Accent);
    public static Brush FocusInk => B(Accent == "#06B6D4" ? (Dark ? "#50DDF6" : "#006D80") : Accent == "#A99CFC" ? (Dark ? "#CBBEFF" : "#5E45AC") : (Dark ? "#83EAC2" : "#00674A"));
    public static Thickness Gap(double x = 0, double y = 0, double r = 0, double b = 0) => new(x, y, r, b);
    public static TextBlock Label(string s, double size = 15, bool bold = false, Brush? ink = null) => new() { Text = s, FontSize = size, Foreground = ink ?? Text, FontWeight = bold ? FontWeights.Bold : FontWeights.Normal, VerticalAlignment = V.Center, TextTrimming = TextTrimming.CharacterEllipsis };
    public static TextBlock Paragraph(string s, double size = 15) { var t = Label(s, size, false, Sub); t.TextWrapping = TextWrapping.Wrap; t.LineHeight = size * 1.6; return t; }
    public static StackPanel Stack(params UI[] children) { var p = new StackPanel(); foreach (var e in children) p.Children.Add(e); return p; }
    public static StackPanel Row(params UI[] children) { var p = Stack(children); p.Orientation = Orientation.Horizontal; p.VerticalAlignment = V.Center; return p; }
    public static T Space<T>(this T e, double x = 0, double y = 0, double r = 0, double b = 0) where T : UI { e.Margin = Gap(x, y, r, b); return e; }
    public static Grid Split(UI a, UI b, bool fixedLeft = false)
    {
        var g = new Grid(); var star = new GridLength(1, GridUnitType.Star);
        g.ColumnDefinitions.Add(new() { Width = fixedLeft ? GridLength.Auto : star }); g.ColumnDefinitions.Add(new() { Width = fixedLeft ? star : GridLength.Auto });
        Grid.SetColumn(b, 1); g.Children.Add(a); g.Children.Add(b); return g;
    }
    public static Border Box(UI child, Brush? bg = null, double pad = 12, double radius = 12, bool outline = true) => new() { Child = child, Background = bg ?? Base, BorderBrush = Line, BorderThickness = new(outline ? 1 : 0), CornerRadius = new(radius), Padding = new(pad), SnapsToDevicePixels = true };
    public static UI Icon(string key, Brush? ink = null, double size = 18)
    {
        var c = new Canvas { Width = 18, Height = 18 }; c.Children.Add(new System.Windows.Shapes.Path { Data = Geometry.Parse(icons.GetValueOrDefault(key, icons["file"])), Stroke = ink ?? Sub, StrokeThickness = 1.5, StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round });
        return new Viewbox { Child = c, Width = size, Height = size, VerticalAlignment = V.Center };
    }
    public static Image Mark(double size, bool? dark = null) => new() { Width = size, Height = size, Source = new BitmapImage(new Uri("pack://application:,,,/Brand/hub-" + ((dark ?? Dark) ? "dark" : "light") + ".png")) };
    static readonly ControlTemplate template = (ControlTemplate)XamlReader.Parse("""
 <ControlTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" TargetType="Button">
 <Border x:Name="edge" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" CornerRadius="6" BorderBrush="{TemplateBinding BorderBrush}" BorderThickness="1" Background="{TemplateBinding Background}" Padding="{TemplateBinding Padding}">
 <Grid><ContentPresenter VerticalAlignment="Center" HorizontalAlignment="{TemplateBinding HorizontalContentAlignment}"/></Grid>
 </Border>
 <ControlTemplate.Triggers>
 <Trigger Property="IsMouseOver" Value="True"><Setter TargetName="edge" Property="BorderBrush" Value="#888F95"/></Trigger>
 <Trigger Property="IsKeyboardFocused" Value="True"><Setter TargetName="edge" Property="BorderBrush" Value="#06B6D4"/><Setter TargetName="edge" Property="BorderThickness" Value="2"/></Trigger>
 <Trigger Property="IsEnabled" Value="False"><Setter TargetName="edge" Property="Opacity" Value=".5"/></Trigger>
 </ControlTemplate.Triggers></ControlTemplate>
 """);
    public static void Tween(Animatable a, DependencyProperty prop, double start, double end, int ms)
    {
        if (!Animate) { a.SetValue(prop, end); return; }
        a.BeginAnimation(prop, new DoubleAnimationUsingKeyFrames { KeyFrames = { new DiscreteDoubleKeyFrame(start, KeyTime.FromTimeSpan(TimeSpan.Zero)), new SplineDoubleKeyFrame(end, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(ms)), new KeySpline(.2, 0, 0, 1)) } });
    }
    public static void Enter(UI e, int ms = 360)
    {
        if (!Animate) return; var move = new TranslateTransform(); e.RenderTransform = move; Tween(move, TranslateTransform.YProperty, 8, 0, ms); e.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(.3, 1, TimeSpan.FromMilliseconds(ms)));
    }
    public static Button Btn(string title, Action click, string? icon = null, string style = "normal", bool only = false)
    {
        var active = style == "active"; var primary = style == "primary"; var ghost = style is "ghost" or "nav";
        var ink = primary ? B("#080808") : active ? FocusInk : Text;
        var content = Row(); if (icon != null) content.Children.Add(Icon(icon, ink, 18).Space(r: only ? 0 : 9));
        if (!only) content.Children.Add(Label(title, 14, primary || active, ink));
        var scale = new ScaleTransform();
        var b = new Button
        {
            Content = content,
            Cursor = Cursors.Hand,
            MinWidth = 36,
            Height = style is "nav" or "active" ? 44 : 36,
            Padding = new(only ? 6 : 12, 0, only ? 6 : 12, 0),
            HorizontalContentAlignment = style is "nav" or "active" ? H.Left : H.Center,
            Template = template,
            Background = primary ? Cyan : active ? B(Accent == "#06B6D4" ? (Dark ? "#123D47" : "#DDF7FB") : Dark ? "#2A2C30" : "#ECEEF1") : ghost ? Brushes.Transparent : Base,
            BorderBrush = ghost || primary || active ? Brushes.Transparent : Line,
            RenderTransform = scale,
            RenderTransformOrigin = new(.5, .5)
        };
        AutomationProperties.SetName(b, title); if (only) b.ToolTip = title;
        b.Click += (_, _) => click();
        void Press(double value) { Tween(scale, ScaleTransform.ScaleXProperty, scale.ScaleX, value, 60); Tween(scale, ScaleTransform.ScaleYProperty, scale.ScaleY, value, 60); }
        b.PreviewMouseDown += (_, _) => Press(.96); b.PreviewMouseUp += (_, _) => Press(1);
        b.MouseLeave += (_, _) => { Press(1); if (Animate) b.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(120))); };
        b.MouseEnter += (_, _) => { if (Animate) b.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(.76, TimeSpan.FromMilliseconds(120))); };
        if (active) Enter(b, 180); return b;
    }
    public static string Size(long n) => n >= 1048576 ? $"{n / 1048576d:0.0} MB" : $"{n / 1024d:0.0} KB";
}
public partial class Shell : Window
{
    readonly HubViewModel vm;
    readonly DispatcherTimer timer = new(), toastTimer = new() { Interval = TimeSpan.FromSeconds(4) };
    readonly Grid root = new(); readonly Border notice = new() { VerticalAlignment = V.Bottom, HorizontalAlignment = H.Right, Margin = new(24), Visibility = Visibility.Collapsed };
    readonly string[] nav = ["home", "search", "library", "refresh", "download", "settings", "information"];
    int index; string? detail; string query = "", category = "filter"; bool captured, restarting;
    StackPanel body = new(); ScrollViewer scroll = new(); Settings S => vm.S;
    public Shell(HubViewModel model)
    {
        vm = model; DataContext = vm; Title = "JIT HUB"; Width = Math.Min(1200, SystemParameters.WorkArea.Width); Height = Math.Min(780, SystemParameters.WorkArea.Height); MinWidth = 840; MinHeight = 580;
        FontFamily = new(new Uri("pack://application:,,,/"), "./Fonts/#JIT Sans, Malgun Gothic, Segoe UI"); FontSize = 15;
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal); TextOptions.SetTextRenderingMode(this, TextRenderingMode.Grayscale);
        WindowStartupLocation = WindowStartupLocation.CenterScreen; UseLayoutRounding = true;
        WindowChrome.SetWindowChrome(this, new() { CaptionHeight = 36, CornerRadius = new(0), ResizeBorderThickness = new(6), GlassFrameThickness = new(0), UseAeroCaptionButtons = false });
        Content = root;
        vm.Changed += () => Draw(false); vm.Progress += MeterChanged; vm.Notice += Toast; vm.Quit += () => { restarting = true; Application.Current.Shutdown(); };
        vm.Confirm = j => Ask(T("ask") + "\n\n" + j.Item.P.Name + "   " + j.Release.Tag + "    " + Size(j.Asset.Size) + "\n" + j.Item.P.Repository + "\n\n" + (Trust.Keys.PublicKey == "" ? T("unsigned") : T("verified")) + "\n\n" + j.Asset.Digest);
        timer.Interval = TimeSpan.FromHours(Math.Clamp(S.Interval, 1, 168)); timer.Tick += async (_, _) => await vm.Refresh(); timer.Start();
        toastTimer.Tick += (_, _) => { notice.Visibility = Visibility.Collapsed; toastTimer.Stop(); };
        SystemEvents.UserPreferenceChanged += (_, _) => Dispatcher.InvokeAsync(() => Draw(false));
        Closing += (_, e) => { if (!restarting && vm.Jobs.Any(x => x.State is Stage.Installing or Stage.Validating)) { Toast("wait"); e.Cancel = true; } };
        PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape && detail != null) Go(index); if (e.Key == Key.F5) _ = vm.Refresh(); };
        Draw();
    }
    void Toast(string key)
    {
        notice.Child = Box(Label(T(key), 14, true, Base), Text, 16, 8, false); notice.Visibility = Visibility.Visible; Enter(notice, 180);
        AutomationProperties.SetLiveSetting(notice, System.Windows.Automation.AutomationLiveSetting.Polite); toastTimer.Stop(); toastTimer.Start();
    }
    bool Ask(string message)
    {
        var w = new Window { Owner = this, Title = "JIT HUB", Width = 520, SizeToContent = SizeToContent.Height, WindowStartupLocation = WindowStartupLocation.CenterOwner, Background = Base, FontFamily = FontFamily, ResizeMode = ResizeMode.NoResize };
        var yes = Btn(T("confirm"), () => w.DialogResult = true, null, "primary"); var no = Btn(T("cancel"), () => w.DialogResult = false); no.IsCancel = true;
        var buttons = Row(no.Space(r: 6), yes); buttons.HorizontalAlignment = H.Right;
        var p = Stack(Paragraph(message).Space(b: 24), buttons).Space(24, 24, 24, 24); w.Content = p; Enter(p, 300); return w.ShowDialog() == true;
    }
    void Go(int n, string? id = null) { index = n; detail = id; Draw(); }
    void Safe(Action a) { try { a(); } catch (Exception e) { Toast(HubViewModel.Reason(e)); } }
    async void Run(Func<Task> a) { try { await a(); } catch (Exception e) { Toast(HubViewModel.Reason(e)); } }
    void Open(string path) => Safe(() => Installation.Open(path));
    void Draw(bool transition = true)
    {
        English = S.Language == "en"; Dark = S.Theme == 2 || S.Theme == 0 && Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1) is 0;
        Animate = S.Motion && SystemParameters.ClientAreaAnimation;
        Accent = S.Accent switch { 1 => "#A99CFC", 2 => "#68DDB5", _ => "#06B6D4" };
        root.Background = Background = Base; Foreground = Text;
        var offset = transition ? 0 : scroll.VerticalOffset;
        root.Children.Clear(); var dock = new DockPanel(); root.Children.Add(dock); root.Children.Add(notice);
        var win = Row();
        void Control(string icon, Action click) { var b = Btn(T(icon), click, icon, "ghost", true); b.Width = 46; WindowChrome.SetIsHitTestVisibleInChrome(b, true); win.Children.Add(b); }
        Control("minimize", () => WindowState = WindowState.Minimized); Control("maximize", () => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized); Control("close", Close);
        var title = Split(Row(Mark(20).Space(16, 0, 9), Label("JIT HUB", 15, true)), win); title.Height = 36;
        var titleBar = Box(title, Base, 0, 0); titleBar.BorderThickness = Gap(b: 1); DockPanel.SetDock(titleBar, Dock.Top); dock.Children.Add(titleBar);
        var side = new DockPanel { Width = 216, Background = PanelBg }; dock.Children.Add(side);
        var bottom = Stack(); DockPanel.SetDock(bottom, Dock.Bottom); side.Children.Add(bottom);
        var top = Stack(Row(Mark(36), Label("JIT HUB", 23, true).Space(10)).Space(22, 28, 0, 32)); side.Children.Add(top);
        for (int k = 0; k < nav.Length; k++)
        {
            int n = k; var b = Btn(T(nav[n]), () => Go(n), nav[n], index == n ? "active" : "nav").Space(12, 0, 12, 4);
            if (n == 3 && vm.Pending > 0) ((StackPanel)b.Content).Children.Add(Label(vm.Pending.ToString(), 14, true, FocusInk).Space(12));
            (k < 5 ? top : bottom).Children.Add(b);
        }
        bottom.Children.Add(Stack(Label("v" + Data.Version, 12, false, Sub), Label(T("validation"), 12, false, Sub).Space(y: 4)).Space(24, 14, 0, 20));
        body = Stack().Space(30, 24, 30, 24); scroll = new ScrollViewer { Content = body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Focusable = false }; dock.Children.Add(scroll);
        var h = detail == null ? (UI)Label(T(nav[index]), 30, true) : Btn(T("back"), () => Go(index), "chevron", "ghost"); h.HorizontalAlignment = H.Left;
        var status = vm.Checking ? "Checking" : vm.Online ? "online" : "offline";
        var check = Btn(T("check"), () => Run(vm.Refresh), "refresh"); check.IsEnabled = !vm.Checking && !vm.Jobs.Any(j => j.Active);
        var msg = Label(T(status), 13, false, Sub); msg.ToolTip = vm.Issue == null ? null : T(vm.Issue);
        body.Children.Add(Split(h, Row(Icon(vm.Checking ? "refresh" : vm.Online ? "success" : "warning", vm.Online ? FocusInk : Sub, 16), msg.Space(6, 0, 16), check)).Space(b: 20));
        meters.Clear();
        if (detail != null && vm.Items.FirstOrDefault(i => i.P.Id == detail) is { } i) Details(i);
        else switch (index) { case 0: Home(); break; case 1: Discover(); break; case 2: Library(); break; case 3: Updates(); break; case 4: Transfers(); break; case 5: Preferences(); break; case 6: About(); break; }
        scroll.ScrollToVerticalOffset(offset); if (transition) Enter(body);
    }
}
