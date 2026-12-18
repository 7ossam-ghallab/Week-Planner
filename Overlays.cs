using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Xml.Linq;
using Microsoft.EntityFrameworkCore;
namespace WeekPlanner;

// Shared category / subcategory picker for the island's block forms and the
// full-screen "Start now" creation popup.
static class BlockFormUi
{
    public static void AddChoice(Panel host, string text, bool selected, Action onClick, string? color = null)
    {
        Brush bg = Ui.Soft; Color c = Ui.AccentC; bool hasColor = false;
        if (selected) bg = Ui.Accent;
        if (color != null)
        {
            try
            {
                c = (Color)ColorConverter.ConvertFromString(color)!; hasColor = true;
                if (selected) bg = new SolidColorBrush(c);
            }
            catch { }
        }
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        if (hasColor && !selected)
            row.Children.Add(new Border { Width = 9, Height = 9, CornerRadius = new CornerRadius(5), Background = new SolidColorBrush(c), Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center });
        row.Children.Add(Ui.Text(text, 12, selected ? Ui.On(c) : Ui.Fg, selected));
        var b = new Button
        {
            Content = row, Style = Ui.ButtonStyle, Padding = new Thickness(10, 6, 10, 6), Margin = new Thickness(0, 0, 6, 6),
            Background = bg, BorderBrush = selected ? Brushes.Transparent : Ui.Edge, BorderThickness = new Thickness(1)
        };
        b.Click += (_, _) => onClick();
        host.Children.Add(b);
    }

    public static (StackPanel ui, Func<int> typeId, Func<int> subId) Picker(bool ar)
    {
        using var db = new AppDb();
        var types = db.BlockTypes.AsNoTracking().OrderBy(t => t.Id).ToList();
        var subs = db.BlockSubcategories.AsNoTracking().ToList();
        int selType = types.FirstOrDefault()?.Id ?? 0, selSub = 0;
        var typeWrap = new WrapPanel();
        var subWrap = new WrapPanel();
        var root = new StackPanel();
        void PaintSubs()
        {
            subWrap.Children.Clear();
            var list = subs.Where(s => s.TypeId == selType).ToList();
            if (list.Count == 0) { subWrap.Children.Add(Ui.Text(ar ? "مفيش تصنيفات فرعية" : "No subcategories", 11, Ui.Dim)); return; }
            AddChoice(subWrap, ar ? "بدون" : "None", selSub == 0, () => { selSub = 0; PaintSubs(); });
            foreach (var s in list)
            {
                int id = s.Id;
                AddChoice(subWrap, s.Name, id == selSub, () => { selSub = id; PaintSubs(); });
            }
        }
        void PaintTypes()
        {
            typeWrap.Children.Clear();
            if (types.Count == 0) { typeWrap.Children.Add(Ui.Text(ar ? "ضيف نوع بلوك الأول" : "Add a block type first", 12, Ui.Hex("#E5484D"))); return; }
            foreach (var t in types)
            {
                int id = t.Id;
                AddChoice(typeWrap, Ui.TypeName(t.Name), id == selType, () => { selType = id; selSub = 0; PaintTypes(); PaintSubs(); }, t.Color);
            }
        }
        var h1 = Ui.Text(ar ? "التصنيف" : "Category", 12, Ui.Dim); h1.Margin = new Thickness(3, 8, 3, 4); root.Children.Add(h1);
        root.Children.Add(typeWrap);
        var h2 = Ui.Text(ar ? "تصنيف فرعي" : "Subcategory", 12, Ui.Dim); h2.Margin = new Thickness(3, 6, 3, 4); root.Children.Add(h2);
        root.Children.Add(subWrap);
        PaintTypes(); PaintSubs();
        return (root, () => selType, () => selSub);
    }
}

// A full-screen modal creation card. It grabs a snapshot of the desktop, blurs it
// as a backdrop, then centres the block form above every other window.
sealed class StartNowWindow : Window
{
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr hObject);

    static ImageSource? CaptureScreen()
    {
        try
        {
            var screen = System.Windows.Forms.Screen.PrimaryScreen;
            if (screen == null) return null;
            var b = screen.Bounds;
            using var bmp = new System.Drawing.Bitmap(b.Width, b.Height, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            using (var g = System.Drawing.Graphics.FromImage(bmp))
                g.CopyFromScreen(b.Left, b.Top, 0, 0, b.Size, System.Drawing.CopyPixelOperation.SourceCopy);
            var h = bmp.GetHbitmap();
            try { return System.Windows.Interop.Imaging.CreateBitmapSourceFromHBitmap(h, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions()); }
            finally { DeleteObject(h); }
        }
        catch { return null; }
    }

    public bool Created { get; private set; }

    public StartNowWindow()
    {
        bool ar = AppSettings.Lang() == "ar";
        WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent;
        ResizeMode = ResizeMode.NoResize; Topmost = true; ShowInTaskbar = false;
        WindowStartupLocation = WindowStartupLocation.Manual;
        Left = 0; Top = 0; Width = SystemParameters.PrimaryScreenWidth; Height = SystemParameters.PrimaryScreenHeight;
        FontFamily = new FontFamily("Segoe UI");
        FlowDirection = ar ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        Title = ar ? "ابدأ دلوقتي" : "Start now";

        var layer = new Grid { ClipToBounds = true };
        var shot = CaptureScreen();
        if (shot != null)
        {
            layer.Children.Add(new Image
            {
                Source = shot, Stretch = Stretch.UniformToFill, Margin = new Thickness(-50), IsHitTestVisible = false,
                Effect = new BlurEffect { Radius = 28, KernelType = KernelType.Gaussian, RenderingBias = RenderingBias.Performance }
            });
        }
        else layer.Children.Add(new Border { Background = Ui.Panel });
        layer.Children.Add(new Border
        {
            Background = new SolidColorBrush(Ui.Light ? Color.FromArgb(150, 246, 248, 252) : Color.FromArgb(155, 5, 8, 14)),
            IsHitTestVisible = false
        });

        var form = new StackPanel();
        var head = new Grid { Margin = new Thickness(0, 0, 0, 6) };
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Auto) });
        var headText = new StackPanel();
        headText.Children.Add(Ui.Text(ar ? "ابدأ دلوقتي" : "Start now", 20, Ui.Fg, true));
        headText.Children.Add(Ui.Text(ar ? "اختار التصنيف واسم البلوك وابدأ فورًا" : "Pick a category, name the block and start it now", 12, Ui.Dim));
        head.Children.Add(headText);
        var closeBtn = new Button
        {
            Content = Ui.Icon("\uE711", 12, Ui.Dim), Style = Ui.ButtonStyle, Background = Brushes.Transparent,
            Padding = new Thickness(8, 6, 8, 6), Margin = new Thickness(0), VerticalAlignment = VerticalAlignment.Top, Cursor = Cursors.Hand
        };
        closeBtn.Click += (_, _) => Close();
        Grid.SetColumn(closeBtn, 1); head.Children.Add(closeBtn);
        form.Children.Add(head);

        var pick = BlockFormUi.Picker(ar);
        form.Children.Add(pick.ui);
        TextBox Field(string label, string value)
        {
            var l = Ui.Text(label, 12, Ui.Dim); l.Margin = new Thickness(3, 8, 3, 4); form.Children.Add(l);
            var box = new TextBox { Text = value, Style = Ui.BoxStyle, Background = Ui.Soft, Foreground = Ui.Fg, CaretBrush = Ui.Fg };
            form.Children.Add(box); return box;
        }
        TextBox Memo(string label)
        {
            var l = Ui.Text(label, 12, Ui.Dim); l.Margin = new Thickness(3, 8, 3, 4); form.Children.Add(l);
            var box = new TextBox
            {
                AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, MinHeight = 78, MaxHeight = 140,
                Style = Ui.BoxStyle, Background = Ui.Soft, Foreground = Ui.Fg, CaretBrush = Ui.Fg,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto
            };
            form.Children.Add(box); return box;
        }
        var name = Field(ar ? "الاسم (اختياري)" : "Name (optional)", "");
        var notes = Memo(ar ? "ملاحظات (اختياري)" : "Notes (optional)");
        var err = Ui.Text("", 12, Ui.Hex("#E5484D")); err.Margin = new Thickness(3, 2, 3, 4); form.Children.Add(err);
        var row = new UniformGrid { Columns = 2, Margin = new Thickness(0, 6, 0, 0) };
        var save = Ui.Btn(Ui.Play, ar ? "ابدأ دلوقتي" : "Start now", () =>
        {
            int typeId = pick.typeId();
            if (typeId == 0) { err.Text = ar ? "ضيف نوع بلوك الأول" : "Add a block type first"; return; }
            var now = DateTime.Now; int start = now.Hour * 60 + now.Minute;
            var b = new Block
            {
                TypeId = typeId, Title = name.Text.Trim(), Notes = notes.Text.Trim(),
                Date = now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                StartMin = start, EndMin = Math.Min(1440, start + 1), Status = "Doing", Live = true
            };
            using (var db = new AppDb())
            {
                int sub = pick.subId();
                b.SubId = db.BlockSubcategories.Any(s => s.Id == sub && s.TypeId == typeId) ? sub : 0;
                db.Blocks.Add(b); db.SaveChanges();
            }
            Created = true; Close();
        }, Ui.AccentHex);
        save.IsDefault = true;
        row.Children.Add(save);
        row.Children.Add(Ui.Btn("\uE711", ar ? "إلغاء" : "Cancel", Close));
        form.Children.Add(row);

        var cardMax = Math.Max(340, Height * 0.88);
        var scroll = new ScrollViewer
        {
            Content = form, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            MaxHeight = Math.Max(260, cardMax - 52), Padding = new Thickness(0)
        };
        var card = new Border
        {
            Child = scroll, Width = 520, MaxHeight = cardMax, Background = Ui.Panel, BorderBrush = Ui.Edge, BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(Math.Max(12, Ui.R + 2)), Padding = new Thickness(26, 24, 26, 24),
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(24),
            Effect = new DropShadowEffect { BlurRadius = 36, ShadowDepth = 8, Direction = 270, Opacity = 0.45, Color = Ui.AccentC }
        };
        layer.Children.Add(card);
        Content = layer;
        Loaded += (_, _) => { Activate(); name.Focus(); };
        KeyDown += (_, e) => { if (e.Key == Key.Escape) { Close(); e.Handled = true; } };
    }
}

// A dedicated, minimal reader/quick-edit window for one note. It shows the whole
// note (formatted Markdown/rich text included) in a card styled with the note's
// own colour, with a slim custom scrollbar and inline editing.
sealed class NoteViewerWindow : Window
{
    static readonly Dictionary<int, NoteViewerWindow> open = new();
    public static bool AnyOpen => open.Count > 0;

    public static void Open(Note note)
    {
        if (open.TryGetValue(note.Id, out var existing) && existing.IsVisible) { existing.Activate(); return; }
        var w = new NoteViewerWindow(note);
        open[note.Id] = w;
        w.Closed += (_, _) => open.Remove(note.Id);
        w.Show();
        w.Activate();
    }

    static Color Blend(Color a, double p, Color b) => Color.FromRgb(
        (byte)Math.Round(a.R * p + b.R * (1 - p)),
        (byte)Math.Round(a.G * p + b.G * (1 - p)),
        (byte)Math.Round(a.B * p + b.B * (1 - p)));

    static Color ResolveColor(string? hex)
    {
        var clean = NotesService.CleanColor(hex);
        if (clean != "") { try { return (Color)ColorConverter.ConvertFromString(clean)!; } catch { } }
        return Ui.AccentC;
    }

    readonly bool ar;
    readonly Style sbStyle = Ui.ScrollBarStyle;
    Note note;
    Color noteColor;
    SolidColorBrush noteBrush;
    Border card = null!, iconBorder = null!, viewBox = null!, editBox = null!;
    TextBlock titleText = null!;
    TextBox titleBox = null!, bodyEdit = null!;
    FlowDocumentScrollViewer viewer = null!;
    UniformGrid swatches = null!;
    Button editBtn = null!;
    string editColor = "";
    bool editing;

    string DisplayTitle => string.IsNullOrWhiteSpace(note.Title) ? (ar ? "ملاحظة" : "Note") : note.Title;

    NoteViewerWindow(Note note)
    {
        this.note = note;
        ar = AppSettings.Lang() == "ar";
        noteColor = ResolveColor(note.Color);
        noteBrush = new SolidColorBrush(noteColor);

        WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent;
        ResizeMode = ResizeMode.NoResize; Topmost = true; ShowInTaskbar = false;
        SizeToContent = SizeToContent.Height; Width = 580; MaxHeight = Math.Max(300, SystemParameters.WorkArea.Height - 24);
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        FontFamily = new FontFamily("Segoe UI");
        FlowDirection = ar ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        Title = DisplayTitle;
        Resources[typeof(ScrollBar)] = sbStyle;

        var head = new Grid { Margin = new Thickness(0, 0, 0, 16) };
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Auto) });
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Auto) });
        iconBorder = new Border
        {
            Width = 40, Height = 40, CornerRadius = new CornerRadius(Math.Max(8, Ui.R * 0.65)), Background = noteBrush,
            VerticalAlignment = VerticalAlignment.Center,
            Child = new Grid { Children = { Ui.PaperIcon(Ui.On(noteColor), 18) } }
        };
        head.Children.Add(iconBorder);
        var titleHost = new Grid { Margin = new Thickness(12, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center };
        titleText = Ui.Text(DisplayTitle, 22, Ui.Fg, true); titleText.VerticalAlignment = VerticalAlignment.Center;
        titleBox = new TextBox
        {
            Style = Ui.BoxStyle, Background = Ui.Soft, Foreground = Ui.Fg, CaretBrush = Ui.Fg,
            FontSize = 18, FontWeight = FontWeights.SemiBold, Visibility = Visibility.Collapsed
        };
        titleHost.Children.Add(titleText); titleHost.Children.Add(titleBox);
        Grid.SetColumn(titleHost, 1); head.Children.Add(titleHost);
        var btnRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Top };
        editBtn = new Button
        {
            Content = Ui.Icon("\uE70F", 12, Ui.Dim), Style = Ui.ButtonStyle, Background = Brushes.Transparent,
            Padding = new Thickness(8, 6, 8, 6), Margin = new Thickness(0, 0, 2, 0), Cursor = Cursors.Hand,
            ToolTip = ar ? "تعديل سريع" : "Quick edit"
        };
        editBtn.Click += (_, _) => ShowEdit();
        var close = new Button
        {
            Content = Ui.Icon("\uE711", 12, Ui.Dim), Style = Ui.ButtonStyle, Background = Brushes.Transparent,
            Padding = new Thickness(8, 6, 8, 6), Margin = new Thickness(0), Cursor = Cursors.Hand
        };
        close.Click += (_, _) => Close();
        btnRow.Children.Add(editBtn); btnRow.Children.Add(close);
        Grid.SetColumn(btnRow, 2); head.Children.Add(btnRow);
        head.MouseLeftButtonDown += (_, e) => { if (!editing && e.ButtonState == MouseButtonState.Pressed) DragMove(); };

        viewer = new FlowDocumentScrollViewer
        {
            IsToolBarVisible = false, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Background = Brushes.Transparent,
            BorderThickness = new Thickness(0), Padding = new Thickness(0),
            MaxHeight = Math.Max(180, SystemParameters.WorkArea.Height - 250)
        };
        viewBox = new Border
        {
            Child = viewer, Background = Ui.Soft, BorderBrush = new SolidColorBrush(Color.FromArgb(70, noteColor.R, noteColor.G, noteColor.B)),
            BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(Math.Max(8, Ui.R * 0.9)), Padding = new Thickness(18, 16, 18, 16)
        };

        bodyEdit = new TextBox
        {
            AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, MinHeight = 170, MaxHeight = Math.Max(200, SystemParameters.WorkArea.Height - 330),
            Style = Ui.BoxStyle, Background = Ui.Soft, Foreground = Ui.Fg, CaretBrush = Ui.Fg, FontSize = 14,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto
        };
        var editPanel = new StackPanel();
        var bodyLbl = Ui.Text(ar ? "الملاحظة (ماركداون مدعوم)" : "Note (Markdown supported)", 12, Ui.Dim);
        bodyLbl.Margin = new Thickness(2, 0, 2, 6); editPanel.Children.Add(bodyLbl); editPanel.Children.Add(bodyEdit);
        var colorLbl = Ui.Text(ar ? "اللون" : "Color", 12, Ui.Dim); colorLbl.Margin = new Thickness(2, 12, 2, 6); editPanel.Children.Add(colorLbl);
        swatches = new UniformGrid { Columns = NotesService.Palette.Length };
        editPanel.Children.Add(swatches);
        var editBtns = new UniformGrid { Columns = 2, Margin = new Thickness(0, 14, 0, 0) };
        editBtns.Children.Add(Ui.Btn(Ui.Check, ar ? "حفظ" : "Save", SaveEdit, Ui.AccentHex));
        editBtns.Children.Add(Ui.Btn("\uE711", ar ? "إلغاء" : "Cancel", ShowView));
        editPanel.Children.Add(editBtns);
        editBox = new Border
        {
            Child = editPanel, Background = Ui.Soft, BorderBrush = new SolidColorBrush(Color.FromArgb(70, noteColor.R, noteColor.G, noteColor.B)),
            BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(Math.Max(8, Ui.R * 0.9)),
            Padding = new Thickness(16, 14, 16, 16), Visibility = Visibility.Collapsed
        };

        var body = new StackPanel();
        body.Children.Add(head);
        body.Children.Add(viewBox);
        body.Children.Add(editBox);
        card = new Border
        {
            Child = body, Background = new SolidColorBrush(Blend(noteColor, 0.07, Ui.Panel.Color)), BorderBrush = noteBrush, BorderThickness = new Thickness(2),
            CornerRadius = new CornerRadius(Math.Max(14, Ui.R + 6)), Padding = new Thickness(24, 22, 24, 24), Margin = new Thickness(22),
            Effect = new DropShadowEffect { BlurRadius = 38, ShadowDepth = 8, Direction = 270, Opacity = 0.42, Color = noteColor }
        };
        Content = card;
        ShowView();
        Loaded += (_, _) => { Activate(); Focus(); StyleScrollBars(); };
        KeyDown += (_, e) =>
        {
            if (e.Key != Key.Escape) return;
            e.Handled = true;
            if (editing) ShowView(); else Close();
        };
    }

    void ApplyNoteColor()
    {
        noteBrush = new SolidColorBrush(noteColor);
        iconBorder.Background = noteBrush;
        iconBorder.Child = new Grid { Children = { Ui.PaperIcon(Ui.On(noteColor), 18) } };
        var edge = new SolidColorBrush(Color.FromArgb(70, noteColor.R, noteColor.G, noteColor.B));
        viewBox.BorderBrush = edge; editBox.BorderBrush = edge;
        card.Background = new SolidColorBrush(Blend(noteColor, 0.07, Ui.Panel.Color));
        card.BorderBrush = noteBrush;
        card.Effect = new DropShadowEffect { BlurRadius = 38, ShadowDepth = 8, Direction = 270, Opacity = 0.42, Color = noteColor };
    }

    void DrawSwatches()
    {
        swatches.Children.Clear();
        foreach (var hex in NotesService.Palette)
        {
            bool on = string.Equals(hex, editColor, StringComparison.OrdinalIgnoreCase);
            var sw = new Border
            {
                Width = 24, Height = 24, CornerRadius = new CornerRadius(12), Background = Ui.Hex(hex),
                BorderBrush = on ? Ui.Fg : Brushes.Transparent, BorderThickness = new Thickness(2),
                Cursor = Cursors.Hand, HorizontalAlignment = HorizontalAlignment.Center, ToolTip = hex
            };
            var picked = hex;
            sw.MouseLeftButtonUp += (_, _) => { editColor = picked; DrawSwatches(); };
            swatches.Children.Add(sw);
        }
    }

    void ShowView()
    {
        editing = false;
        titleBox.Visibility = Visibility.Collapsed;
        titleText.Text = DisplayTitle;
        titleText.Visibility = Visibility.Visible;
        Title = DisplayTitle;
        editBtn.Visibility = Visibility.Visible;
        editBox.Visibility = Visibility.Collapsed;
        ApplyNoteColor();
        viewer.Document = NoteFlow.Build(note.Body, ar, Ui.Fg, Ui.Dim, noteBrush);
        viewBox.Visibility = string.IsNullOrWhiteSpace(note.Body) ? Visibility.Collapsed : Visibility.Visible;
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(StyleScrollBars));
    }

    void ShowEdit()
    {
        editing = true;
        noteColor = ResolveColor(note.Color);
        titleText.Visibility = Visibility.Collapsed;
        titleBox.Text = note.Title;
        titleBox.Visibility = Visibility.Visible;
        bodyEdit.Text = NoteMarkdown.ToMarkdown(note.Body);
        editColor = NotesService.CleanColor(note.Color);
        DrawSwatches();
        editBtn.Visibility = Visibility.Collapsed;
        viewBox.Visibility = Visibility.Collapsed;
        editBox.Visibility = Visibility.Visible;
        Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() => { StyleScrollBars(); bodyEdit.Focus(); }));
    }

    void SaveEdit()
    {
        var updated = NotesService.Update(note.Id, titleBox.Text.Trim(), bodyEdit.Text.Trim(), color: editColor);
        if (updated != null) { note = updated; noteColor = ResolveColor(note.Color); }
        ShowView();
    }

    void StyleScrollBars()
    {
        void Walk(DependencyObject d)
        {
            int n = VisualTreeHelper.GetChildrenCount(d);
            for (int i = 0; i < n; i++)
            {
                var child = VisualTreeHelper.GetChild(d, i);
                if (child is ScrollBar sb) sb.Style = sbStyle;
                Walk(child);
            }
        }
        Walk(this);
    }
}

// Shared Markdown -> HTML parser (mirrors markdownToHtml in wwwroot/rte.js).
// Raw Markdown/plain text notes are converted before rendering, while already
// sanitized HTML notes keep working as before.
static class NoteMarkdown
{
    public static readonly Regex HtmlHint = new(@"(</?(p|div|br|h2|h3|ul|ol|li|b|i|u|s|strong|em|a|blockquote|del|strike)(\s|>|/))", RegexOptions.IgnoreCase);
    static readonly Regex SafeUrl = new(@"^(https?://|mailto:)", RegexOptions.IgnoreCase);
    static readonly Regex Scheme = new(@"^[a-z][a-z0-9+.-]*:", RegexOptions.IgnoreCase);
    static readonly Regex Domain = new(@"^[\w.-]+\.[a-z]{2,}", RegexOptions.IgnoreCase);
    static readonly Regex Heading = new(@"^\s{0,3}(#{1,3})\s+(.+?)\s*#*\s*$");
    static readonly Regex Quote = new(@"^\s{0,3}>\s?");
    static readonly Regex Ul = new(@"^\s*[-*+]\s+");
    static readonly Regex Ol = new(@"^\s*\d+[.)]\s+");
    static readonly Regex Link = new(@"\[([^\]]+)\]\(([^)\s]+)\)");
    static readonly Regex TripleStar = new(@"\*\*\*([^\n*]+?)\*\*\*");
    static readonly Regex TripleUnder = new(@"(^|[^\w])___([^\n_]+?)___(?!\w)");
    static readonly Regex BoldStar = new(@"\*\*([^\n*]+?)\*\*");
    static readonly Regex BoldUnder = new(@"(^|[^\w])__([^\n_]+?)__(?!\w)");
    static readonly Regex Strike = new(@"~~([^\n~]+?)~~");
    static readonly Regex ItalStar = new(@"\*([^\n*]+?)\*");
    static readonly Regex ItalUnder = new(@"(^|[^\w])_([^\n_]+?)_(?!\w)");
    static readonly Regex Placeholder = new("\u0001(\\d+)\u0002");
    static readonly Regex BlockEnd = new(@"</(?:p|div|h2|h3|li|blockquote|ul|ol)>", RegexOptions.IgnoreCase);
    static readonly Regex BrTag = new(@"<br\s*/?>", RegexOptions.IgnoreCase);

    static string Esc(string s) => s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;").Replace("'", "&#39;");

    static string Url(string raw)
    {
        var u = (raw ?? "").Trim();
        if (u.Length == 0) return "";
        if (Scheme.IsMatch(u)) return SafeUrl.IsMatch(u) ? u : "";
        if (u.Contains('@') && !u.Contains('/')) return "mailto:" + u;
        if (Domain.IsMatch(u)) return "https://" + u;
        return "";
    }

    static bool Emphasizable(string t) => t.Length > 0 && !char.IsWhiteSpace(t[0]) && !char.IsWhiteSpace(t[^1]);

    static string Inline(string s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        var tokens = new List<string>();
        s = Link.Replace(s, m =>
        {
            var u = Url(m.Groups[2].Value);
            if (u.Length == 0) return m.Value;
            tokens.Add("<a href=\"" + Esc(u) + "\">" + Inline(m.Groups[1].Value) + "</a>");
            return "\u0001" + (tokens.Count - 1) + "\u0002";
        });
        var o = Esc(s);
        o = TripleStar.Replace(o, "<strong><em>$1</em></strong>");
        o = TripleUnder.Replace(o, "$1<strong><em>$2</em></strong>");
        o = BoldStar.Replace(o, "<strong>$1</strong>");
        o = BoldUnder.Replace(o, "$1<strong>$2</strong>");
        o = Strike.Replace(o, "<s>$1</s>");
        o = ItalStar.Replace(o, m => Emphasizable(m.Groups[1].Value) ? "<em>" + m.Groups[1].Value + "</em>" : m.Value);
        o = ItalUnder.Replace(o, m => Emphasizable(m.Groups[2].Value) ? m.Groups[1].Value + "<em>" + m.Groups[2].Value + "</em>" : m.Value);
        return Placeholder.Replace(o, m =>
        {
            return int.TryParse(m.Groups[1].Value, out int idx) && idx >= 0 && idx < tokens.Count ? tokens[idx] : "";
        });
    }

    public static string ToHtml(string? src)
    {
        var lines = (src ?? "").Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        var sb = new StringBuilder();
        var para = new List<string>();
        void Flush()
        {
            if (para.Count == 0) return;
            sb.Append("<p>").Append(string.Join("<br>", para.Select(Inline))).Append("</p>");
            para.Clear();
        }
        int i = 0;
        while (i < lines.Length)
        {
            var line = lines[i];
            if (string.IsNullOrWhiteSpace(line)) { Flush(); i++; continue; }
            var hm = Heading.Match(line);
            if (hm.Success)
            {
                Flush();
                var tag = hm.Groups[1].Value.Length == 1 ? "h2" : "h3";
                sb.Append('<').Append(tag).Append('>').Append(Inline(hm.Groups[2].Value)).Append("</").Append(tag).Append('>');
                i++; continue;
            }
            if (Quote.IsMatch(line))
            {
                Flush();
                var q = new List<string>();
                while (i < lines.Length && Quote.IsMatch(lines[i])) { q.Add(Quote.Replace(lines[i], "", 1)); i++; }
                sb.Append("<blockquote>").Append(string.Join("<br>", q.Select(Inline))).Append("</blockquote>");
                continue;
            }
            if (Ul.IsMatch(line))
            {
                Flush();
                var items = new List<string>();
                while (i < lines.Length && Ul.IsMatch(lines[i])) { items.Add(Ul.Replace(lines[i], "", 1)); i++; }
                sb.Append("<ul>");
                foreach (var it in items) sb.Append("<li>").Append(Inline(it)).Append("</li>");
                sb.Append("</ul>");
                continue;
            }
            if (Ol.IsMatch(line))
            {
                Flush();
                var items = new List<string>();
                while (i < lines.Length && Ol.IsMatch(lines[i])) { items.Add(Ol.Replace(lines[i], "", 1)); i++; }
                sb.Append("<ol>");
                foreach (var it in items) sb.Append("<li>").Append(Inline(it)).Append("</li>");
                sb.Append("</ol>");
                continue;
            }
            para.Add(line); i++;
        }
        Flush();
        return sb.ToString();
    }

    // Plain text for snippets/cards. Markdown markers and HTML tags are stripped,
    // while line breaks are kept (used to decide whether a note is "long").
    public static string Plain(string? body)
    {
        if (string.IsNullOrWhiteSpace(body)) return "";
        var html = HtmlHint.IsMatch(body) ? body : ToHtml(body);
        html = BrTag.Replace(html, "\n");
        html = BlockEnd.Replace(html, "\n");
        var text = Regex.Replace(html, @"<[^>]+>", "");
        text = System.Net.WebUtility.HtmlDecode(text).Replace('\u00a0', ' ');
        var lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n')
            .Select(l => Regex.Replace(l, @"[ \t]+", " ").Trim());
        return string.Join("\n", lines).Trim();
    }

    // Converts stored rich HTML back to Markdown for quick editing in the note window.
    public static string ToMarkdown(string? body)
    {
        if (string.IsNullOrWhiteSpace(body)) return "";
        if (!HtmlHint.IsMatch(body)) return body!;
        try
        {
            var normalized = BrTag.Replace(body!, "<br/>").Replace("&nbsp;", "&#160;");
            var x = XDocument.Parse("<root>" + normalized + "</root>", LoadOptions.PreserveWhitespace);
            var sb = new StringBuilder();
            BlocksToMd(sb, x.Root!);
            return Regex.Replace(sb.ToString(), @"\n{3,}", "\n\n").Trim();
        }
        catch { return body!; }
    }

    static bool IsBlockTag(string n) => n is "p" or "div" or "h2" or "h3" or "ul" or "ol" or "blockquote";

    static void BlocksToMd(StringBuilder sb, XElement container)
    {
        foreach (var node in container.Nodes())
        {
            if (node is XText txt)
            {
                var s = Regex.Replace(txt.Value, @"\s+", " ");
                if (s.Trim().Length > 0) sb.Append(s);
                continue;
            }
            if (node is not XElement el) continue;
            var name = el.Name.LocalName.ToLowerInvariant();
            switch (name)
            {
                case "h2": sb.Append("# ").Append(InlineMd(el)).Append("\n\n"); break;
                case "h3": sb.Append("## ").Append(InlineMd(el)).Append("\n\n"); break;
                case "p":
                case "div":
                    if (el.Elements().Any(e => IsBlockTag(e.Name.LocalName.ToLowerInvariant()))) { BlocksToMd(sb, el); sb.Append('\n'); }
                    else { var s = InlineMd(el).Trim(); if (s.Length > 0) sb.Append(s).Append("\n\n"); }
                    break;
                case "ul":
                case "ol":
                    int n = 1;
                    foreach (var li in el.Elements().Where(e => e.Name.LocalName.Equals("li", StringComparison.OrdinalIgnoreCase)))
                        sb.Append(name == "ol" ? $"{n++}. " : "- ").Append(InlineMd(li).Trim()).Append('\n');
                    sb.Append('\n'); break;
                case "blockquote":
                    sb.Append("> ").Append(InlineMd(el).Trim().Replace("\n", "\n> ")).Append("\n\n"); break;
                case "br": sb.Append('\n'); break;
                default: sb.Append(InlineMd(el)); break;
            }
        }
    }

    static string InlineMd(XElement el)
    {
        var sb = new StringBuilder();
        foreach (var node in el.Nodes())
        {
            if (node is XText t) { sb.Append(t.Value); continue; }
            if (node is not XElement e) continue;
            var name = e.Name.LocalName.ToLowerInvariant();
            if (name == "br") { sb.Append('\n'); continue; }
            var inner = InlineMd(e);
            switch (name)
            {
                case "b": case "strong": sb.Append("**").Append(inner).Append("**"); break;
                case "i": case "em": sb.Append('*').Append(inner).Append('*'); break;
                case "s": case "strike": case "del": sb.Append("~~").Append(inner).Append("~~"); break;
                case "a":
                    var href = (e.Attribute("href")?.Value ?? "").Trim();
                    if (href.Length > 0) sb.Append('[').Append(inner).Append("](").Append(href).Append(')'); else sb.Append(inner);
                    break;
                default: sb.Append(inner); break;
            }
        }
        return sb.ToString();
    }
}

// Renders a note's stored rich-text HTML or raw Markdown into a WPF FlowDocument.
static class NoteFlow
{
    static readonly Regex TagBr = new(@"<br\s*/?>", RegexOptions.IgnoreCase);
    static readonly Regex Ws = new(@"\s+");

    sealed class Style
    {
        public bool Bold, Italic, Underline, Strike;
        public Style Clone() => (Style)MemberwiseClone();
    }

    public static FlowDocument Build(string? body, bool ar, Brush fg, Brush dim, Brush accent)
    {
        var doc = new FlowDocument
        {
            PagePadding = new Thickness(0), FontFamily = new FontFamily("Segoe UI"), FontSize = 15, Foreground = fg,
            Background = Brushes.Transparent, FlowDirection = ar ? FlowDirection.RightToLeft : FlowDirection.LeftToRight
        };
        body ??= "";
        if (string.IsNullOrWhiteSpace(body)) return doc;
        var html = NoteMarkdown.HtmlHint.IsMatch(body) ? body : NoteMarkdown.ToHtml(body);
        try
        {
            var normalized = TagBr.Replace(html, "<br/>").Replace("&nbsp;", "&#160;");
            var x = XDocument.Parse("<root>" + normalized + "</root>", LoadOptions.PreserveWhitespace);
            ProcessBlocks(doc, x.Root!, new Style(), ar, fg, dim, accent);
        }
        catch
        {
            doc.Blocks.Clear(); AddPlain(doc, body, fg);
        }
        return doc;
    }

    static void AddPlain(FlowDocument doc, string text, Brush fg)
    {
        var p = NewPara(new Style(), fg, 15);
        var lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            if (i > 0) p.Inlines.Add(new LineBreak());
            p.Inlines.Add(new Run(lines[i]) { Foreground = fg });
        }
        doc.Blocks.Add(p);
    }

    static Paragraph NewPara(Style style, Brush fg, double size = 15, Brush? brush = null) => new()
    {
        Margin = new Thickness(0, 0, 0, 10), LineHeight = size * 1.7, LineStackingStrategy = LineStackingStrategy.BlockLineHeight,
        FontSize = size, FontWeight = style.Bold ? FontWeights.SemiBold : FontWeights.Normal,
        FontStyle = style.Italic ? FontStyles.Italic : FontStyles.Normal, Foreground = brush ?? fg
    };

    static bool IsBlock(XElement el)
    {
        var n = el.Name.LocalName.ToLowerInvariant();
        return n is "p" or "div" or "h2" or "h3" or "ul" or "ol" or "blockquote";
    }

    static void ProcessBlocks(FlowDocument doc, XElement container, Style style, bool ar, Brush fg, Brush dim, Brush accent)
    {
        Paragraph? pending = null;
        Paragraph Current() => pending ??= NewPara(style, fg);
        void Flush()
        {
            if (pending != null && pending.Inlines.Count > 0) doc.Blocks.Add(pending);
            pending = null;
        }
        foreach (var node in container.Nodes())
        {
            if (node is XText txt)
            {
                var s = Ws.Replace(txt.Value, " ");
                if (s.Length == 0 || (s == " " && pending == null)) continue;
                Current().Inlines.Add(StyledRun(s, style, fg));
                continue;
            }
            if (node is not XElement el) continue;
            var name = el.Name.LocalName.ToLowerInvariant();
            switch (name)
            {
                case "h2":
                case "h3":
                    Flush();
                    var hp = NewPara(style, fg, name == "h2" ? 21 : 18);
                    hp.FontWeight = FontWeights.SemiBold; hp.Margin = new Thickness(0, 4, 0, 8);
                    AddInlines(hp.Inlines, el.Nodes(), style, fg, dim, accent);
                    if (hp.Inlines.Count > 0) doc.Blocks.Add(hp);
                    break;
                case "p":
                case "div":
                    Flush();
                    if (el.Elements().Any(IsBlock)) ProcessBlocks(doc, el, style, ar, fg, dim, accent);
                    else
                    {
                        var p = NewPara(style, fg);
                        AddInlines(p.Inlines, el.Nodes(), style, fg, dim, accent);
                        if (p.Inlines.Count > 0) doc.Blocks.Add(p);
                    }
                    break;
                case "ul":
                case "ol":
                    Flush(); AddList(doc, el, name == "ol", style, ar, fg, dim, accent); break;
                case "blockquote":
                    Flush(); AddQuote(doc, el, style, ar, fg, dim, accent); break;
                case "br":
                    Current().Inlines.Add(new LineBreak()); break;
                default:
                    AddInlineElement(Current().Inlines, el, style, fg, dim, accent); break;
            }
        }
        Flush();
    }

    static void AddList(FlowDocument doc, XElement list, bool ordered, Style style, bool ar, Brush fg, Brush dim, Brush accent)
    {
        int n = 1;
        foreach (var li in list.Elements().Where(e => e.Name.LocalName.Equals("li", StringComparison.OrdinalIgnoreCase)))
        {
            var p = NewPara(style, fg);
            p.Margin = new Thickness(ar ? 0 : 24, 0, ar ? 24 : 0, 8);
            p.Inlines.Add(new Run(ordered ? $"{n++}. " : "• ") { Foreground = fg, FontWeight = FontWeights.SemiBold });
            AddInlines(p.Inlines, li.Nodes(), style, fg, dim, accent);
            if (p.Inlines.Count > 0) doc.Blocks.Add(p);
        }
    }

    static void AddQuote(FlowDocument doc, XElement quote, Style style, bool ar, Brush fg, Brush dim, Brush accent)
    {
        var p = NewPara(style, dim, 15, dim);
        p.Margin = new Thickness(0, 0, 0, 10);
        p.BorderBrush = accent; p.BorderThickness = new Thickness(ar ? 0 : 3, 0, ar ? 3 : 0, 0);
        p.Padding = new Thickness(ar ? 0 : 12, 3, ar ? 12 : 0, 3);
        AddInlines(p.Inlines, quote.Nodes(), style, dim, dim, accent);
        if (p.Inlines.Count > 0) doc.Blocks.Add(p);
    }

    static Run StyledRun(string text, Style style, Brush fg)
    {
        var r = new Run(text)
        {
            Foreground = fg, FontWeight = style.Bold ? FontWeights.SemiBold : FontWeights.Normal,
            FontStyle = style.Italic ? FontStyles.Italic : FontStyles.Normal
        };
        if (style.Underline) r.TextDecorations.Add(TextDecorations.Underline);
        if (style.Strike) r.TextDecorations.Add(TextDecorations.Strikethrough);
        return r;
    }

    static void AddInlineElement(InlineCollection target, XElement el, Style style, Brush fg, Brush dim, Brush accent)
    {
        var name = el.Name.LocalName.ToLowerInvariant();
        if (name == "br") { target.Add(new LineBreak()); return; }
        if (name == "a") { AddLink(target, el, style, fg, dim, accent); return; }
        var st = style.Clone();
        switch (name)
        {
            case "b": case "strong": st.Bold = true; break;
            case "i": case "em": st.Italic = true; break;
            case "u": st.Underline = true; break;
            case "s": case "strike": case "del": st.Strike = true; break;
        }
        AddInlines(target, el.Nodes(), st, fg, dim, accent);
    }

    static void AddLink(InlineCollection target, XElement el, Style style, Brush fg, Brush dim, Brush accent)
    {
        var href = (el.Attribute("href")?.Value ?? "").Trim();
        if (Uri.TryCreate(href, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https" or "mailto")
        {
            var link = new Hyperlink { Foreground = accent, TextDecorations = TextDecorations.Underline, Cursor = Cursors.Hand, NavigateUri = uri };
            link.RequestNavigate += (_, e) =>
            {
                try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(e.Uri.AbsoluteUri) { UseShellExecute = true }); } catch { }
            };
            var st = style.Clone(); st.Underline = true;
            AddInlines(link.Inlines, el.Nodes(), st, accent, dim, accent);
            if (link.Inlines.Count > 0) target.Add(link); else target.Add(new Run(href) { Foreground = accent, TextDecorations = TextDecorations.Underline });
        }
        else AddInlines(target, el.Nodes(), style, fg, dim, accent);
    }

    static void AddInlines(InlineCollection target, IEnumerable<XNode> nodes, Style style, Brush fg, Brush dim, Brush accent)
    {
        foreach (var node in nodes)
        {
            if (node is XText txt)
            {
                var s = Ws.Replace(txt.Value, " ");
                if (s.Length > 0) target.Add(StyledRun(s, style, fg));
            }
            else if (node is XElement el) AddInlineElement(target, el, style, fg, dim, accent);
        }
    }
}
