using System.Windows.Controls.Primitives;
using System.Windows.Shapes;
using Path = System.IO.Path;
namespace Hub;

public partial class Shell
{
    void Add(UI e) => body.Children.Add(e);
    void Section(string key, UI? more = null) => Add(Split(Label(T(key), 20, true), more ?? new Border()).Space(0, 20, 0, 12));
    Button Link(string title, string url) => Btn(title, () => Open(url), "external", "ghost");
    Button View(Item i) => Btn(T("details"), () => Go(index, i.P.Id), "chevron", "ghost", true);
    UI Badge(Item i, int size = 48)
    {
        var icon = Icon(i.P.Icon, Text, size * .54); icon.HorizontalAlignment = H.Center;
        var b = Box(icon, Dark ? B("#242629") : PanelBg, 0, 10, false); b.HorizontalAlignment = H.Left; b.Width = b.Height = size; b.VerticalAlignment = V.Center; return b;
    }
    string Version(Item i) => i.Remote?.Tag ?? (i.Fresh ? T("noRelease") : "—");
    Button ActionFor(Item i, bool export = false)
    {
        var p = i.P;
        if (vm.Jobs.FirstOrDefault(j => j.Item.P.Id == p.Id && j.Active) is { } j) return Btn(T(j.State.ToString()), () => Go(4), "download");
        if (!export && i.Local != null && (!i.Update || !i.Installable) && p.Can("launch")) return Btn(T("launch"), () => Run(() => vm.Launch(i)), "play", "primary");
        if (!export && i.Installable && i.Asset != null) return Btn(T(i.Update ? "update" : "install"), () => { vm.Queue(i); Go(4); }, "download", "primary");
        if (p.Can("download") && i.Asset != null && i.Fresh) return Btn(T("save"), () => { vm.Queue(i, true); Go(4); }, "download");
        return Link(T("docs"), p.Web());
    }
    UI ProductRow(Item i, bool lib = false, bool notes = false)
    {
        var p = i.P; var local = i.Local;
        var line = lib && local != null ? local.Folder : p.Description[S.Language];
        var info = Stack(Row(Label(p.Name, 17, true), Label(lib && local != null ? (local.Version == "Unknown" ? T("unknown") : local.Version) + (i.Update ? "  →  " + Version(i) : "") : Version(i), 13, false, Sub).Space(10)),
          Label(line, 14, false, Sub).Space(y: 6));
        info.ToolTip = line; info.VerticalAlignment = V.Center;
        if (lib && local != null) info.Children.Add(Label(T(local.Managed ? "managed" : "external"), 12, false, FocusInk).Space(y: 5));
        var actions = Row(ActionFor(i), View(i).Space(6));
        if (lib && local != null)
        {
            actions.Children.Insert(0, Btn(T("folder"), () => Open(local.Folder), "folder", "ghost", true).Space(r: 6));
            if (p.Can("remove")) actions.Children.Add(RemoveButton(i, true));
        }
        var content = Stack(Split(Split(Badge(i).Space(r: 14), info, true), actions.Space(12)));
        if (notes && i.Remote is { } r) content.Children.Add(Paragraph($"{r.Date:yyyy.MM.dd}   ·   {(i.Asset == null ? T("missing") : Size(i.Asset.Size))}\n{r.Notes}", 14).Space(y: 12));
        return Box(content, Base, 16).Space(b: 8);
    }
    Button RemoveButton(Item i, bool small) => Btn(T("remove"), () => { if (Ask(T("removeQ"))) Run(() => vm.Remove(i)); }, "delete", small ? "ghost" : "normal", small);
    UI Art()
    {
        var c = new Canvas { Width = 390, Height = 186, ClipToBounds = true, IsHitTestVisible = false };
        for (int x = 6; x < 400; x += 18) for (int y = 6; y < 190; y += 18) c.Children.Add(new Ellipse { Width = 2, Height = 2, Fill = B("#373A3E"), Margin = Gap(x, y) });
        Point PointAt(double angle, double r) => new(222 + Math.Cos(angle) * r * 1.6, 93 + Math.Sin(angle) * r * .86);
        for (int j = 0; j < 6; j++)
        {
            double a = Math.PI * j / 3;
            for (int k = 0; k < 4; k++)
            {
                var pa = PointAt(a, 62 + k * 19); var pb = PointAt(a + Math.PI / 3, 62 + k * 19);
                c.Children.Add(new Line { X1 = pa.X, Y1 = pa.Y, X2 = pb.X, Y2 = pb.Y, Stroke = B(k == 0 ? "#45646B" : "#30383D") });
            }
            var q = PointAt(a, 84); var t = PointAt(a, 42);
            c.Children.Add(new Line { X1 = q.X, Y1 = q.Y, X2 = t.X, Y2 = t.Y, Stroke = Cyan, StrokeThickness = 1.5 });
            c.Children.Add(new Polygon { Points = new(Enumerable.Range(0, 6).Select(n => new Point(q.X + Math.Cos(Math.PI * n / 3) * 7, q.Y + Math.Sin(Math.PI * n / 3) * 7))), Fill = B("#101112"), Stroke = Cyan, StrokeThickness = 2 });
        }
        c.Children.Add(Mark(96, true).Space(174, 45));
        return new Viewbox { Child = c, HorizontalAlignment = H.Right, StretchDirection = StretchDirection.DownOnly };
    }
    void Home()
    {
        var hero = new Grid { Height = 186, ClipToBounds = true };
        var art = Art(); hero.Children.Add(art); hero.SizeChanged += (_, _) => art.MaxWidth = Math.Max(0, hero.ActualWidth - 385);
        var cta = Btn(T("hero"), () => Go(1), "arrow", "primary"); cta.HorizontalAlignment = H.Left;
        var name = Label("ONE HUB. EVERY JIT.", 34, true, Brushes.White);
        hero.Children.Add(Stack(Label("JIT STUDIO", 13, true, Cyan), name.Space(y: 6), Label("Discover. Install. Update.", 16, false, B("#D8D8D8")).Space(y: 4), cta.Space(y: 17)).Space(26, 22));
        Add(Box(hero, B("#101112"), 0, 12, Dark));
        var stats = new UniformGrid { Columns = 3 };
        void Metric(string key, string icon, int? count, int target)
        {
            var line = Row(Icon(icon, FocusInk, 20).Space(r: 12), Label(T(key), 14, false, Sub));
            var stat = Split(line, Label(count?.ToString() ?? "—", 24, true));
            var b = Btn(T(key), () => Go(target), null, "ghost"); b.Height = 64; b.HorizontalContentAlignment = H.Stretch; b.Content = stat;
            stats.Children.Add(b);
        }
        Metric("installed", "library", vm.Items.Count(x => x.Local != null), 2);
        Metric("available", "refresh", vm.Items.Where(x => x.Local != null).Any(i => !i.Fresh) ? null : vm.Pending, 3);
        Metric("transfers", "download", vm.Jobs.Count(j => j.Active), 4);
        Add(Box(stats, PanelBg, 3, 12, false).Space(y: 12));
        foreach (var j in vm.Jobs.Where(x => x.Busy)) Add(MeterView(j));
        var installed = vm.Items.Where(i => i.Local != null).OrderByDescending(i => i.Local!.Date).Take(2).ToList();

        Section("featured", Btn(T("all"), () => Go(1), "arrow", "ghost"));
        var cards = new UniformGrid { Columns = 3 }; int k = 0;
        foreach (var i in vm.Items.Take(3))
        {
            var heading = Split(Badge(i), View(i));
            var desc = Paragraph(i.P.Description[S.Language], 14); desc.Height = 46; desc.VerticalAlignment = V.Top;
            var card = Stack(heading, Label(i.P.Name, 19, true).Space(y: 14), desc.Space(0, 5, 0, 10), Split(Label(Version(i), 13, false, Sub), ActionFor(i)));
            cards.Children.Add(Box(card, Base, 18).Space(k == 0 ? 0 : 6, 0, k == 2 ? 0 : 6)); k++;
        }
        Add(cards);
        if (installed.Count > 0) { Section("recentInstall"); foreach (var i in installed) Add(ProductRow(i, true)); }
        Section("recent");
        foreach (var i in vm.Items.Where(i => i.Remote != null).OrderByDescending(i => i.Remote!.Date).Take(4))
        {
            Add(Split(Row(Icon(i.P.Icon).Space(r: 12), Label(i.P.Name, 15, true), Label(Version(i), 14, false, Sub).Space(12)), Row(Label(i.Remote!.Date.ToLocalTime().ToString("yyyy.MM.dd"), 14, false, Sub).Space(r: 8), View(i))).Space(b: 6));
        }
        Add(Row(Link(T("website"), Data.Studio), Link("GitHub", "https://github.com/jinjiofficial")));
    }
    void Discover()
    {
        var entry = new TextBox { Text = query, FontFamily = FontFamily, FontSize = 15, VerticalContentAlignment = V.Center, Height = 36, Padding = new(10, 2, 10, 2), Background = Base, Foreground = Text, CaretBrush = Text, BorderBrush = Widgets.Line };
        AutomationProperties.SetName(entry, T("find"));
        var filters = new WrapPanel(); var list = new ListBox { Background = Base, BorderThickness = new(0), HorizontalContentAlignment = H.Stretch, Focusable = false };
        ScrollViewer.SetHorizontalScrollBarVisibility(list, ScrollBarVisibility.Disabled);
        VirtualizingPanel.SetIsVirtualizing(list, true); VirtualizingPanel.SetVirtualizationMode(list, VirtualizationMode.Recycling);
        void ResizeList() => list.MaxHeight = Math.Max(230, ActualHeight - 255);
        list.Loaded += (_, _) => ResizeList(); scroll.SizeChanged += (_, _) => ResizeList();
        void Fill()
        {
            filters.Children.Clear(); list.Items.Clear();
            foreach (var key in vm.Items.Select(i => i.P.Category).Prepend("filter").Distinct())
            {
                var b = Btn(T(key), () => { category = key; Fill(); }, null, key == category ? "active" : "ghost"); b.Height = 36;
                filters.Children.Add(b.Space(r: 6));
            }
            var found = vm.Items.Where(i => (category == "filter" || category == i.P.Category) &&
             (i.P.Name + " " + string.Join(" ", i.P.Description.Values)).Contains(query, StringComparison.OrdinalIgnoreCase)).ToList();
            if (found.Count == 0) list.Items.Add(Paragraph(T("none")));
            foreach (var i in found) list.Items.Add(ProductRow(i));
        }
        entry.TextChanged += (_, _) => { query = entry.Text; Fill(); };
        Add(Split(Row(Icon("search"), Label(T("find"), 14).Space(9, 0, 16)), entry, true)); Add(filters.Space(0, 12, 0, 16)); Add(list); Fill();
    }
    void Library()
    {
        var installed = vm.Items.Where(i => i.Local != null).ToList();
        if (installed.Count == 0) { Add(Paragraph(T("empty"))); Add(Row(Btn(T("hero"), () => Go(1), "search", "primary")).Space(y: 18)); }
        foreach (var i in installed) Add(ProductRow(i, true));
    }
    void Details(Item i)
    {
        var p = i.P;
        Add(Split(Row(Badge(i, 60).Space(r: 16), Stack(Label(p.Name, 26, true), Label(T(p.Category) + "  /  " + p.License, 14, false, Sub).Space(y: 6))), ActionFor(i)));
        Add(Paragraph(p.Description[S.Language], 17).Space(y: 18));
        if (!p.Compatible()) Add(Paragraph(T("unsupported")));
        if (i.Fresh && i.Asset != null && p.Can("install") && i.Local == null && !i.Installable) Add(Paragraph(T("lockInfo")).Space(y: 12));
        if (p.DistributionType == "font") Add(Paragraph("Light   Regular   Medium   SemiBold   Bold   Black\n" + T("fontNote")).Space(y: 12));
        if (i.Local is { } x)
        {
            Section("installed"); Add(Paragraph(x.Version + "   ·   " + T(x.Managed ? "managed" : "external") + "\n" + x.Folder));
            var actions = Row(Btn(T("folder"), () => Open(x.Folder), "folder"));
            if (p.Can("remove")) actions.Children.Add(RemoveButton(i, false).Space(8)); Add(actions.Space(y: 12));
        }
        var links = Row(Link(T("docs"), p.Web()), Link(T("release"), p.Web() + "/releases"));
        if (i.Local != null && p.Can("launch") && i.Update && i.Installable) links.Children.Add(Btn(T("launch"), () => Run(() => vm.Launch(i)), "play"));
        if ((i.Installable || i.Local != null) && i.Fresh && i.Asset != null) links.Children.Add(ActionFor(i, true));
        Add(links.Space(y: 18)); Add(Paragraph(T("manual"), 13));
        if (i.Remote is { } r)
        {
            Section("release"); Add(Label($"{r.Name}   ·   {r.Date:yyyy.MM.dd}", 16, true));
            if (i.Asset is { } a) Add(Paragraph($"{a.Name}   ·   {Size(a.Size)}\n{a.Digest}", 13).Space(y: 8));
            else Add(Paragraph(T("missing")));
            Section("notes"); Add(Paragraph(r.Notes));
        }
    }
    void Updates()
    {
        var available = vm.Items.Where(i => i.Update).ToList();
        var managed = available.Where(i => i.Installable && i.Asset != null).ToList();
        if (managed.Count > 0) Add(Row(Btn(T("updateAll"), () => { foreach (var i in managed) vm.Queue(i); Go(4); }, "download", "primary")).Space(b: 16));
        if (!vm.Checking && (!vm.Online || vm.Items.Any(i => i.Local != null && (Sem.Read(i.Local.Version) == null || !i.Fresh || i.Remote == null)))) Add(Paragraph(T("partial") + "  " + T(vm.Issue ?? "")).Space(b: 12));
        else if (available.Count == 0) Add(Box(Row(Icon(vm.Checking ? "refresh" : "success", FocusInk, 24), Label(T(vm.Checking ? "Checking" : "ready"), 18, true).Space(12)), PanelBg, 24, 12, false));
        foreach (var i in available) Add(ProductRow(i, true, true));
        History();
    }
    void History()
    {
        if (vm.History.Count == 0) return; Section("history");
        foreach (var h in vm.History.Take(30)) Add(Split(Label($"{h.Name}    {h.From}  →  {h.To}", 14), Label($"{T(h.State.ToString())}    {h.Date:MM.dd HH:mm}", 14, false, Sub)).Space(b: 12));
    }
    readonly Dictionary<Job, (ProgressBar bar, TextBlock text)> meters = [];
    void MeterChanged(Job j)
    {
        if (!meters.TryGetValue(j, out var pair) || j.Meter is not { } m) return;
        var percent = 100d * m.Bytes / m.Total;
        if (Animate) pair.bar.BeginAnimation(RangeBase.ValueProperty, new DoubleAnimation(percent, TimeSpan.FromMilliseconds(180))); else pair.bar.Value = percent;
        pair.text.Text = $"{percent:0}%    {Size(m.Bytes)} / {Size(m.Total)}    ·    {Size((long)m.Speed)}/s    ·    {(m.Total - m.Bytes) / Math.Max(m.Speed, 1):0} {T("left")}";
    }
    UI MeterView(Job j)
    {
        var bar = new ProgressBar { Height = 6, Background = Widgets.Line, Foreground = Cyan, BorderThickness = new(0) };
        AutomationProperties.SetName(bar, j.Item.P.Name);
        var label = Label("", 13, false, Sub); meters[j] = (bar, label); MeterChanged(j);
        return Stack(bar, label.Space(y: 8)).Space(y: 12);
    }
    void Transfers()
    {
        if (vm.Jobs.Count == 0) Add(Paragraph(T("noJobs")));
        foreach (var j in vm.Jobs)
        {
            var buttons = Row();
            void Act(string key, Action a) => buttons.Children.Add(Btn(T(key), a).Space(6));
            if (j.State == Stage.Downloading) Act("pause", () => vm.Pause(j, false));
            if (j.State == Stage.Paused) Act("resume", () => vm.Resume(j));
            if (j.State is Stage.Downloading or Stage.Queued or Stage.Paused) Act("cancel", () => vm.Pause(j, true));
            if (j.State is Stage.Failed or Stage.Cancelled or Stage.RecoveryRequired) Act("retry", () => { var i = vm.Items.Append(vm.Self).First(x => x.P.Id == j.Item.P.Id); if (i.Fresh) vm.Queue(i, j.Download); else Toast("network"); });
            if (j.Output != null) Act("folder", () => Open(Directory.Exists(j.Output) ? j.Output : Path.GetDirectoryName(j.Output)!));
            var content = Stack(Split(Stack(Label(j.Item.P.Name + "   " + j.Release.Tag, 17, true), Paragraph(T(j.State.ToString())).Space(y: 6)), buttons));
            if (j.State is Stage.Downloading or Stage.Paused) content.Children.Add(MeterView(j));
            if (j.Error != null) content.Children.Add(Paragraph(T(j.Error)));
            if (j.Download) content.Children.Add(Paragraph(T("manual"), 13));
            Add(Box(content, Base, 18).Space(b: 12));
        }
        History();
    }
}

