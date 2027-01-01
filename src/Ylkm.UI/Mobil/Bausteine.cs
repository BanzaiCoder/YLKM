using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using static Ylkm.Core.Sprache;

namespace Ylkm.UI.Mobil;

/// <summary>Einfache, gezeichnete Symbole im Raster 24 × 24. Sie nehmen die Textfarbe ihrer Umgebung an.</summary>
public sealed class Symbol : Control
{
    private static readonly Dictionary<string, string> Formen = new()
    {
        ["ordner"] = "M3,7 A2,2 0 0 1 5,5 H9 L11,7 H19 A2,2 0 0 1 21,9 V17 A2,2 0 0 1 19,19 H5 A2,2 0 0 1 3,17 Z",
        ["schublade"] = "M5,6 H19 A2,2 0 0 1 21,8 V16 A2,2 0 0 1 19,18 H5 A2,2 0 0 1 3,16 V8 A2,2 0 0 1 5,6 Z M9,12 H15",
        ["finger"] = "M5,9 C6.6,6 9,4.5 12,4.5 C15,4.5 17.4,6 19,9 M6,17.5 C5,12 7.5,8.7 12,8.7 C16.5,8.7 18.8,12 18,17.5 M9.5,20 C8.5,15.5 9.5,13 12,13 C14.5,13 15.3,15.5 14.6,20",
        ["stern"] = "M12,4 L14.5,9.2 20.2,10 16.1,14 17.1,19.6 12,17 6.9,19.6 7.9,14 3.8,10 9.5,9.2 Z",
        ["schluessel"] = "M12,15 A4,4 0 1 1 4,15 A4,4 0 1 1 12,15 M11,12 L19,4 M16,7 L19,10",
        ["mehr"] = "M4,7 H20 M4,12 H20 M4,17 H20",
        ["lupe"] = "M16.5,10.5 A6,6 0 1 1 4.5,10.5 A6,6 0 1 1 16.5,10.5 M15,15 L20,20",
        ["schloss"] = "M7,11 H17 A2,2 0 0 1 19,13 V18 A2,2 0 0 1 17,20 H7 A2,2 0 0 1 5,18 V13 A2,2 0 0 1 7,11 Z M8,11 V8 A4,4 0 0 1 16,8 V11",
        ["zurueck"] = "M20,12 H5 M11,6 L5,12 11,18",
        ["schliessen"] = "M6,6 L18,18 M18,6 L6,18",
        ["punkte"] = "M12,5 V5.01 M12,12 V12.01 M12,19 V19.01",
        ["plus"] = "M12,5 V19 M5,12 H19",
        ["stift"] = "M4,20 L5,16 16,5 19,8 8,19 Z",
        ["kopieren"] = "M10,8 H18 A2,2 0 0 1 20,10 V18 A2,2 0 0 1 18,20 H10 A2,2 0 0 1 8,18 V10 A2,2 0 0 1 10,8 Z M16,8 V6 A2,2 0 0 0 14,4 H6 A2,2 0 0 0 4,6 V14 A2,2 0 0 0 6,16 H8",
        ["auge"] = "M2,12 C4,8 8,6 12,6 C16,6 20,8 22,12 C20,16 16,18 12,18 C8,18 4,16 2,12 Z M15,12 A3,3 0 1 1 9,12 A3,3 0 1 1 15,12",
        ["augezu"] = "M2,12 C4,8 8,6 12,6 C16,6 20,8 22,12 C20,16 16,18 12,18 C8,18 4,16 2,12 Z M4,4 L20,20",
        ["oeffnen"] = "M14,4 H20 V10 M20,4 L11,13 M18,14 V18 A2,2 0 0 1 16,20 H6 A2,2 0 0 1 4,18 V8 A2,2 0 0 1 6,6 H10",
        ["verschieben"] = "M3,7 A2,2 0 0 1 5,5 H9 L11,7 H19 A2,2 0 0 1 21,9 V17 A2,2 0 0 1 19,19 H5 A2,2 0 0 1 3,17 Z M9,13 H15 M13,10.5 L15.5,13 13,15.5",
        ["text"] = "M5,7 V5 H19 V7 M12,5 V19 M9,19 H15",
        ["papierkorb"] = "M4,7 H20 M9,7 V4 H15 V7 M6,7 L7,20 H17 L18,7",
        ["zurueckholen"] = "M5,5 V10 H10 M5.5,10 A7.5,7.5 0 1 1 5,15",
        ["haken"] = "M5,12 L10,17 19,7",
        ["auswahl"] = "M6,4 H18 A2,2 0 0 1 20,6 V18 A2,2 0 0 1 18,20 H6 A2,2 0 0 1 4,18 V6 A2,2 0 0 1 6,4 Z M8,12 L11,15 16,9",
        ["hoch"] = "M12,20 V5 M6,11 L12,5 18,11",
        ["runter"] = "M12,4 V19 M6,13 L12,19 18,13",
        ["rechts"] = "M9,5 L16,12 9,19",
        ["sonne"] = "M16,12 A4,4 0 1 1 8,12 A4,4 0 1 1 16,12 M12,3 V5 M12,19 V21 M3,12 H5 M19,12 H21 M5.6,5.6 L7,7 M17,17 L18.4,18.4 M18.4,5.6 L17,7 M7,17 L5.6,18.4",
        ["welt"] = "M21,12 A9,9 0 1 1 3,12 A9,9 0 1 1 21,12 M3.5,9 H20.5 M3.5,15 H20.5 M12,3 C8.5,6.5 8.5,17.5 12,21 M12,3 C15.5,6.5 15.5,17.5 12,21",
        ["uhr"] = "M20,12 A8,8 0 1 1 4,12 A8,8 0 1 1 20,12 M12,7 V12 L15,14",
        ["vorlage"] = "M6,3 H14 L18,7 V21 H6 Z M9,12 H15 M9,16 H15",
        ["info"] = "M21,12 A9,9 0 1 1 3,12 A9,9 0 1 1 21,12 M12,11 V16 M12,8 V8.01",
        ["teilen"] = "M12,15 V4 M7,9 L12,4 17,9 M5,15 V20 H19 V15",
        ["holen"] = "M12,4 V15 M7,10 L12,15 17,10 M5,15 V20 H19 V15",
        ["bild"] = "M7,3 H17 A2,2 0 0 1 19,5 V19 A2,2 0 0 1 17,21 H7 A2,2 0 0 1 5,19 V5 A2,2 0 0 1 7,3 Z M10,18 H14",
        ["neu"] = "M19,5 V10 H14 M18.5,10 A7.5,7.5 0 1 0 19,15",
        ["aus"] = "M12,4 V12 M7,6.5 A8,8 0 1 0 17,6.5",
    };

    private static readonly Dictionary<string, Geometry> Fertig = [];

    public static readonly StyledProperty<string> ArtProperty = AvaloniaProperty.Register<Symbol, string>(nameof(Art), "");
    public static readonly StyledProperty<bool> GefuelltProperty = AvaloniaProperty.Register<Symbol, bool>(nameof(Gefuellt));
    public static readonly StyledProperty<IBrush?> ForegroundProperty = TextElement.ForegroundProperty.AddOwner<Symbol>();

    static Symbol()
    {
        AffectsRender<Symbol>(ArtProperty, GefuelltProperty, ForegroundProperty);
        WidthProperty.OverrideDefaultValue<Symbol>(24);
        HeightProperty.OverrideDefaultValue<Symbol>(24);
        IsHitTestVisibleProperty.OverrideDefaultValue<Symbol>(false);
    }

    public string Art { get => GetValue(ArtProperty); set => SetValue(ArtProperty, value); }
    public bool Gefuellt { get => GetValue(GefuelltProperty); set => SetValue(GefuelltProperty, value); }
    public IBrush? Foreground { get => GetValue(ForegroundProperty); set => SetValue(ForegroundProperty, value); }

    internal static bool Gibt(string art) => Formen.ContainsKey(art);

    public override void Render(DrawingContext flaeche)
    {
        if (!Formen.TryGetValue(Art ?? "", out var form)) return;
        if (!Fertig.TryGetValue(Art!, out var geometrie)) Fertig[Art!] = geometrie = Geometry.Parse(form);
        var stift = new Pen(Foreground, Art switch { "punkte" => 3.4, "finger" => 1.5, _ => 2 }, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round);
        using (flaeche.PushTransform(Matrix.CreateScale(Bounds.Width / 24, Bounds.Height / 24)))
            flaeche.DrawGeometry(Gefuellt ? Foreground : null, stift, geometrie);
    }
}

/// <summary>Zeile einer Liste: Antippen führt aus, langes Tippen (oder die rechte Maustaste) öffnet die Funktionen.</summary>
public sealed class Listenknopf : Button
{
    public static readonly StyledProperty<ICommand?> LangProperty = AvaloniaProperty.Register<Listenknopf, ICommand?>(nameof(Lang));

    private bool _gehalten;

    /// <summary>Danach zählt das Loslassen nicht mehr als Antippen.</summary>
    public void Vergessen() => _gehalten = true;

    public Listenknopf() => ContextRequested += (_, e) =>
    {
        if (Lang is null) return;
        e.Handled = true;
        _gehalten = IsPressed;
        if (Lang.CanExecute(CommandParameter)) Lang.Execute(CommandParameter);
    };

    protected override Type StyleKeyOverride => typeof(Button);

    public ICommand? Lang { get => GetValue(LangProperty); set => SetValue(LangProperty, value); }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        _gehalten = false;
        base.OnPointerPressed(e);
    }

    /// <summary>Das Loslassen nach langem Tippen zählt nicht als Antippen.</summary>
    protected override void OnClick()
    {
        if (_gehalten) _gehalten = false;
        else base.OnClick();
    }
}

/// <summary>Setzt die Kinder untereinander, bei genug Breite in zwei Spalten. Jede Zeile ist nur so hoch wie nötig.</summary>
public sealed class Spaltenraster : Panel
{
    public static readonly StyledProperty<double> MindestbreiteProperty = AvaloniaProperty.Register<Spaltenraster, double>(nameof(Mindestbreite), 340);
    public static readonly StyledProperty<double> AbstandProperty = AvaloniaProperty.Register<Spaltenraster, double>(nameof(Abstand));

    static Spaltenraster() => AffectsMeasure<Spaltenraster>(MindestbreiteProperty, AbstandProperty);

    public double Mindestbreite { get => GetValue(MindestbreiteProperty); set => SetValue(MindestbreiteProperty, value); }
    public double Abstand { get => GetValue(AbstandProperty); set => SetValue(AbstandProperty, value); }

    private int Spalten(double breite) => double.IsFinite(breite) && breite >= 2 * Mindestbreite + Abstand ? 2 : 1;

    protected override Size MeasureOverride(Size platz)
    {
        int spalten = Spalten(platz.Width);
        double breite = double.IsFinite(platz.Width) ? (platz.Width - (spalten - 1) * Abstand) / spalten : platz.Width;
        double hoehe = 0, breiteste = 0;
        for (int i = 0; i < Children.Count; i += spalten)
        {
            double zeile = 0;
            foreach (var kind in Children.Skip(i).Take(spalten))
            {
                kind.Measure(new Size(breite, double.PositiveInfinity));
                zeile = Math.Max(zeile, kind.DesiredSize.Height);
                breiteste = Math.Max(breiteste, kind.DesiredSize.Width);
            }
            hoehe += zeile + (i > 0 ? Abstand : 0);
        }
        return new Size(double.IsFinite(platz.Width) ? platz.Width : breiteste, hoehe);
    }

    protected override Size ArrangeOverride(Size platz)
    {
        int spalten = Spalten(platz.Width);
        double breite = (platz.Width - (spalten - 1) * Abstand) / spalten, y = 0;
        for (int i = 0; i < Children.Count; i += spalten)
        {
            var reihe = Children.Skip(i).Take(spalten).ToList();
            double hoehe = reihe.Max(k => k.DesiredSize.Height);
            for (int s = 0; s < reihe.Count; s++) reihe[s].Arrange(new Rect(s * (breite + Abstand), y, breite, hoehe));
            y += hoehe + Abstand;
        }
        return platz;
    }
}

/// <summary>Eingabefeld mit Beschriftung im Rahmen („Outlined Text Field“).</summary>
public sealed class Umrandung : Panel
{
    public static readonly StyledProperty<string?> TitelProperty = AvaloniaProperty.Register<Umrandung, string?>(nameof(Titel));

    private readonly TextBlock _titel = new() { FontSize = 12, LineHeight = 16, TextTrimming = TextTrimming.CharacterEllipsis, IsHitTestVisible = false };

    public Umrandung()
    {
        var schild = new Border { Child = _titel, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(12, 0, 12, 0), Padding = new Thickness(4, 0), ZIndex = 1, IsHitTestVisible = false };
        schild.Classes.Add("feldtitel");
        Children.Add(schild);
    }

    public string? Titel { get => GetValue(TitelProperty); set => SetValue(TitelProperty, value); }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == TitelProperty) _titel.Text = string.IsNullOrWhiteSpace(Titel) ? T("Ohne Titel") : Titel;
    }

    protected override Size MeasureOverride(Size platz)
    {
        double hoehe = 0, breite = 0;
        foreach (var kind in Children)
        {
            bool feld = kind != Children[0];
            kind.Measure(feld ? new Size(platz.Width, Math.Max(0, platz.Height - 8)) : platz);
            hoehe = Math.Max(hoehe, kind.DesiredSize.Height + (feld ? 8 : 0));
            breite = Math.Max(breite, kind.DesiredSize.Width);
        }
        return new Size(breite, hoehe);
    }

    protected override Size ArrangeOverride(Size platz)
    {
        foreach (var kind in Children) kind.Arrange(kind == Children[0] ? new Rect(platz) : new Rect(0, 8, platz.Width, platz.Height - 8));
        return platz;
    }
}
