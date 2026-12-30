using System.Windows.Media.Imaging;
using System.Diagnostics;
namespace Hub;

public partial class Shell
{
    void Preferences()
    {
        void LineItem(string key, UI choice) => Add(Split(Label(T(key), 15), choice).Space(b: 10));
        void Choose(string key, string[] values, int selection, Action<int> apply)
        {
            var group = Row();
            for (int k = 0; k < values.Length; k++)
            {
                int n = k; var b = Btn(T(values[k]), () => { apply(n); vm.Save(); Draw(false); }, null, n == selection ? "active" : "normal"); b.Height = 36; group.Children.Add(b.Space(6));
            }
            LineItem(key, group);
        }
        void Toggle(string key, bool value, Action<bool> apply, bool enabled = true)
        {
            var b = new CheckBox
            {
                IsChecked = value,
                IsEnabled = enabled,
                Width = 44,
                Height = 26,
                Cursor = Cursors.Hand,
                VerticalAlignment = V.Center
            };
            b.Template = (ControlTemplate)System.Windows.Markup.XamlReader.Parse("""
             <ControlTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" TargetType="CheckBox">
              <Border CornerRadius="12" BorderThickness="2" BorderBrush="{TemplateBinding BorderBrush}" Background="{TemplateBinding Background}">
               <ContentPresenter HorizontalAlignment="Left" VerticalAlignment="Center"/>
              </Border>
              <ControlTemplate.Triggers>
               <Trigger Property="IsKeyboardFocused" Value="True"><Setter Property="BorderBrush" Value="#06B6D4"/></Trigger>
               <Trigger Property="IsEnabled" Value="False"><Setter Property="Opacity" Value="0.55"/></Trigger>
              </ControlTemplate.Triggers>
             </ControlTemplate>
             """);
            var move = new TranslateTransform(value ? 18 : 0, 0);
            var knob = Box(value ? Icon("check", B("#101112"), 12) : new Border(), value ? Brushes.White : Base, 2, 9, false).Space(3);
            knob.Width = knob.Height = 16; knob.RenderTransform = move; b.Content = knob;
            b.Background = value ? Cyan : B("#858A90");
            b.BorderBrush = Brushes.Transparent;
            AutomationProperties.SetName(b, T(key));
            b.Click += async (_, _) =>
            {
                var next = b.IsChecked == true;
                Tween(move, TranslateTransform.XProperty, move.X, next ? 18 : 0, 180);
                b.Background = next ? Cyan : B("#858A90");
                if (Animate) await Task.Delay(180);
                Safe(() => { apply(next); vm.Save(); Draw(false); });
            };
            LineItem(key, b.Space(0, 5, 6, 5));
        }
        Section("prefs");
        Choose("language", ["한국어", "English"], English ? 1 : 0, n => S.Language = n == 0 ? "ko" : "en");
        Choose("theme", ["system", "light", "dark"], S.Theme, n => S.Theme = n);
        Choose("accent", ["Cyan", "Violet", "Mint"], S.Accent, n => S.Accent = n);
        Toggle("motion", S.Motion, x => S.Motion = x);
        Section("refresh");
        if (Trust.Keys.PublicKey == "") Add(Paragraph(T("autoInfo"), 14).Space(b: 12));
        Toggle("auto", S.Auto, x => S.Auto = x, Trust.Keys.PublicKey != "");
        Toggle("notify", S.Notify, x => S.Notify = x);
        Toggle("preview", S.Preview, x => { S.Preview = x; Run(vm.Refresh); }, !vm.Checking && !vm.Jobs.Any(j => j.Active));
        int[] hours = [1, 6, 12, 24, 48];
        Choose("interval", hours.Select(x => x.ToString()).ToArray(), Array.IndexOf(hours, S.Interval), n => timer.Interval = TimeSpan.FromHours(S.Interval = hours[n]));
        Section("autoEach");
        foreach (var i in vm.Items.Where(i => i.P.Can("update") && i.P.DistributionType != "installer"))
        {
            string id = i.P.Id; Toggle(i.P.Name, S.Automatic.Contains(id), x => { S.Automatic.Remove(id); if (x) S.Automatic.Add(id); }, S.Auto && Trust.Keys.PublicKey != "");
        }
        Section("paths");
        Toggle("startup", S.Startup, vm.StartWithWindows);
        void Folder(string key, string current, Action<string> set)
        {
            Add(Split(Stack(Label(T(key), 15), Paragraph(current, 13)), Btn(T("choose"), () => Safe(() =>
            {
                if (vm.Jobs.Any(j => j.Active)) { Toast("running"); return; }
                var dlg = new OpenFolderDialog { Title = T(key), InitialDirectory = current };
                if (dlg.ShowDialog(this) == true) { Trust.Normal(dlg.FolderName); set(dlg.FolderName); vm.Save(); Draw(false); }
            }), "folder")).Space(b: 12));
        }
        Folder("installPath", S.Install, x => S.Install = x); Folder("downloadPath", S.Downloads, x => S.Downloads = x);
        Add(Row(Btn(T("clear"), () => Safe(() => { if (vm.Jobs.Any(j => j.Active)) { Toast("running"); return; } vm.Clear(); Toast("Completed"); }), "delete").Space(r: 8), Btn(T("logs"), () => Open(vm.Logs), "folder")));
    }
    void About()
    {
        var mark = new System.Windows.Shapes.Path { Fill = Text, Data = Geometry.Parse("M0 0H54L44 12H15V22H37L27 34H15V54H0ZM30 38H46L54 54H38Z") };
        Add(Box(Row(mark.Space(r: 18), Stack(Label("JIT STUDIO", 22, true), Label("BUILT WITH AI. INSPIRED BY HUMANITY.", 15, false, Sub).Space(y: 6))), PanelBg, 26, 12, false));
        Section("JIT HUB   v" + Data.Version);
        Add(Paragraph("ONE HUB. EVERY JIT.    /    Discover. Install. Update."));
        Add(Row(Link("GitHub", "https://github.com/" + Data.Repo), Link(T("website"), Data.Studio)).Space(y: 14));
        Section("refresh"); Add(Paragraph(vm.Checking ? T("Checking") : !vm.Self.Fresh ? T("partial") : vm.Self.Remote == null ? T("noRelease") : Version(vm.Self)));
        if (vm.Self.Update && vm.Self.Installable && vm.Self.Asset != null) Add(Row(ActionFor(vm.Self)));
        if (Trust.Keys.PublicKey == "") Add(Paragraph(T("autoInfo")));
        Section("license"); Add(Paragraph(T("terms") + "\n.NET 10 · WPF  /  MIT     ·     JIT FORM 0.1.0  /  MIT     ·     JIT Sans 0.2.0  /  SIL OFL 1.1"));
        Add(Row(Link("JIT FORM", "https://github.com/jinjiofficial/JIT-Form"), Link("JIT Sans", "https://github.com/jinjiofficial/JIT-Sans"), Link(".NET", "https://github.com/dotnet/runtime")).Space(0, 12, 0, 12));
        Add(Paragraph(T("privacy")));
    }
    public async Task Capture(string folder)
    {
        if (captured) return; captured = true;
        var log = new List<string>();
        static IEnumerable<DependencyObject> Controls(DependencyObject p)
        {
            for (int k = 0; k < VisualTreeHelper.GetChildrenCount(p); k++)
            {
                var c = VisualTreeHelper.GetChild(p, k); yield return c;
                foreach (var node in Controls(c)) yield return node;
            }
        }
        async Task Shot(string name)
        {
            await Task.Delay(520); UpdateLayout();
            var controls = Controls(root).Where(x => x is Button or CheckBox or TextBox).ToArray();
            if (controls.Length < 7 || controls.Any(x => string.IsNullOrWhiteSpace(AutomationProperties.GetName(x)))) throw new InvalidDataException("Automation name");
            var dpi = name == "dpi150" ? 144 : 96;
            var bmp = new RenderTargetBitmap((int)(root.ActualWidth * dpi / 96), (int)(root.ActualHeight * dpi / 96), dpi, dpi, PixelFormats.Pbgra32); bmp.Render(root);
            var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(bmp));
            using var file = File.Create(Path.Combine(folder, name + ".png")); enc.Save(file);
            log.Add($"{name} {bmp.PixelWidth}x{bmp.PixelHeight} {VisualTreeHelper.GetDpi(root).PixelsPerDip} {Animate} {vm.Online} {vm.Issue} {vm.Items.Count(i => i.Remote != null)}");
        }
        S.Theme = 2; Go(0); await Shot(vm.Offline ? "offline" : "home-ko");
        if (!vm.Offline)
        {
            Go(1); await Shot("discover"); Go(1, vm.Items[0].P.Id); await Shot("details"); Go(2); Go(3); Go(4); Go(5); await Shot("settings"); Go(6); await Shot("dpi150");
            S.Language = "en"; S.Theme = 1; S.Motion = false; Go(0); await Shot("home-en");
            Width = 880; Height = 630; Go(1); await Shot("narrow"); Width = 1200; Height = 780; S.Language = "ko"; S.Theme = 2; Go(0);
            await Task.Delay(1200); GC.Collect(); var proc = Process.GetCurrentProcess(); var start = proc.TotalProcessorTime; var clock = Stopwatch.StartNew();
            await Task.Delay(5000); proc.Refresh();
            log.Add($"idle {(proc.TotalProcessorTime - start).TotalSeconds / clock.Elapsed.TotalSeconds / Environment.ProcessorCount * 100:0.000}% working set {proc.WorkingSet64 / 1048576d:0.0} MiB private {proc.PrivateMemorySize64 / 1048576d:0.0} MiB CPUs {Environment.ProcessorCount}");
        }
        File.WriteAllLines(Path.Combine(folder, vm.Offline ? "offline.txt" : "ui.txt"), log); Close();
    }
}
