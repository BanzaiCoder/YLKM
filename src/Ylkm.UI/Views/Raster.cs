using Avalonia;
using Avalonia.Controls;

namespace Ylkm.UI.Views;

/// <summary>Wie viel Platz die ganze Ansicht hat. Vererbt sich auf alles darin, auch auf Dialoge.</summary>
public sealed class Platz : AvaloniaObject
{
    /// <summary>Handy im Hochformat: Alles steht untereinander.</summary>
    public static readonly AttachedProperty<bool> SchmalProperty = AvaloniaProperty.RegisterAttached<Platz, StyledElement, bool>("Schmal", inherits: true);

    /// <summary>Kleines Tablet: zu wenig nur für besonders breite Tabellen.</summary>
    public static readonly AttachedProperty<bool> EngProperty = AvaloniaProperty.RegisterAttached<Platz, StyledElement, bool>("Eng", inherits: true);

    public static bool GetSchmal(StyledElement e) => e.GetValue(SchmalProperty);
    public static void SetSchmal(StyledElement e, bool wert) => e.SetValue(SchmalProperty, wert);
    public static bool GetEng(StyledElement e) => e.GetValue(EngProperty);
    public static void SetEng(StyledElement e, bool wert) => e.SetValue(EngProperty, wert);
}

/// <summary>
/// Grid mit einer zweiten Anordnung für wenig Platz. Die übliche steht wie gewohnt in ColumnDefinitions und Grid.Column,
/// die schmale in <see cref="Schmal"/> und je Kind in <c>Raster.Ort</c> als „Zeile,Spalte“ oder „Zeile,Spalte,Spaltenzahl“.
/// </summary>
public sealed class Raster : Grid
{
    public static readonly AttachedProperty<string?> OrtProperty = AvaloniaProperty.RegisterAttached<Raster, Control, string?>("Ort");
    public static string? GetOrt(Control c) => c.GetValue(OrtProperty);
    public static void SetOrt(Control c, string? wert) => c.SetValue(OrtProperty, wert);

    private readonly Dictionary<Control, (int Zeile, int Spalte, int Spalten)> _ueblich = [];
    private ColumnDefinitions? _spalten;
    private double _zeilenabstand;
    private bool _istSchmal;

    protected override Type StyleKeyOverride => typeof(Grid);

    /// <summary>Spalten bei wenig Platz.</summary>
    public string Schmal { get; set; } = "*";

    public double SchmalerAbstand { get; set; } = 8;

    /// <summary>Schon auf kleinen Tablets umstellen.</summary>
    public bool AuchEng { get; set; }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == Platz.SchmalProperty || change.Property == Platz.EngProperty) Anordnen();
    }

    protected override void OnInitialized()
    {
        base.OnInitialized();
        Anordnen();
    }

    private void Anordnen()
    {
        if (!IsInitialized) return;
        bool schmal = Platz.GetSchmal(this) || (AuchEng && Platz.GetEng(this));
        if (schmal == _istSchmal) return;
        _istSchmal = schmal;
        if (!schmal)
        {
            ColumnDefinitions = _spalten!;
            RowDefinitions = [];
            RowSpacing = _zeilenabstand;
            foreach (var (kind, ort) in _ueblich) Setzen(kind, ort);
            return;
        }

        _spalten = ColumnDefinitions;
        _zeilenabstand = RowSpacing;
        int zeilen = 1;
        foreach (var kind in Children)
        {
            _ueblich[kind] = (GetRow(kind), GetColumn(kind), GetColumnSpan(kind));
            if (GetOrt(kind)?.Split(',') is not { Length: >= 2 } teile) continue;
            var ort = (Zeile: int.Parse(teile[0]), Spalte: int.Parse(teile[1]), Spalten: teile.Length > 2 ? int.Parse(teile[2]) : 1);
            Setzen(kind, ort);
            zeilen = Math.Max(zeilen, ort.Zeile + 1);
        }
        ColumnDefinitions = ColumnDefinitions.Parse(Schmal);
        RowDefinitions = [.. Enumerable.Range(0, zeilen).Select(_ => new RowDefinition(GridLength.Auto))];
        RowSpacing = SchmalerAbstand;
    }

    private static void Setzen(Control kind, (int Zeile, int Spalte, int Spalten) ort)
    {
        SetRow(kind, ort.Zeile);
        SetColumn(kind, ort.Spalte);
        SetColumnSpan(kind, ort.Spalten);
    }
}
