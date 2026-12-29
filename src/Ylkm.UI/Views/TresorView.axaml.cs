using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Ylkm.UI.ViewModels;

namespace Ylkm.UI.Views;

/// <summary>
/// Das Ziehen ist selbst umgesetzt statt über das Drag &amp; Drop des Betriebssystems:
/// Nichts aus dem Tresor kann so versehentlich in einem anderen Programm landen.
/// </summary>
public sealed partial class TresorView : UserControl
{
    /// <summary>Überträgt die Mehrfachauswahl auf die Zeile, auch wenn sie erst später entsteht.</summary>
    public static readonly AttachedProperty<bool> MarkiertProperty = AvaloniaProperty.RegisterAttached<TresorView, TreeViewItem, bool>("Markiert");
    public static bool GetMarkiert(TreeViewItem zeile) => zeile.GetValue(MarkiertProperty);
    public static void SetMarkiert(TreeViewItem zeile, bool wert) => zeile.SetValue(MarkiertProperty, wert);

    private const double Ziehschwelle = 6;
    private const double Randzone = 24;

    private readonly DispatcherTimer _takt;
    private TresorViewModel? _beobachtet;
    private KnotenViewModel? _quelle;
    private IReadOnlyList<KnotenViewModel> _quellen = [];
    private bool _umschalten;
    private Point _start;
    private Point _maus;
    private bool _zieht;
    private KnotenViewModel? _ziel;
    private Ablage _ablage;
    private bool _zielGueltig;
    private KnotenViewModel? _verweilt;
    private int _verweiltTakte;
    private readonly DispatcherTimer _umbenennen = new();
    private KnotenViewModel? _nochmalGeklickt;

    public TresorView()
    {
        InitializeComponent();
        _takt = new DispatcherTimer(TimeSpan.FromMilliseconds(50), DispatcherPriority.Input, (_, _) => Takt());
        _takt.Stop();
        _umbenennen.Tick += (_, _) =>
        {
            _umbenennen.Stop();
            if (IsEffectivelyEnabled && Tresor is { } tresor && tresor.Auswahl is { } knoten && knoten == _nochmalGeklickt)
                tresor.UmbenennenCommand.Execute(null);
        };
        Trennlinie.DragCompleted += (_, _) =>
        {
            if (Tresor is not { } tresor) return;
            tresor.Einstellungen.Verzeichnisbreite = Math.Round(Aufteilung.ColumnDefinitions[0].ActualWidth);
            tresor.Einstellungen.Speichern();
        };

        // Für die Favoritenliste selbst gibt es nichts zu tun
        Baum.ContextMenu!.Opening += (_, e) => e.Cancel = Tresor?.Auswahl is { IstFavoritenliste: true };
        Baumflaeche.AddHandler(PointerPressedEvent, Gedrueckt, RoutingStrategies.Tunnel);
        Baumflaeche.AddHandler(PointerMovedEvent, Bewegt, RoutingStrategies.Tunnel);
        Baumflaeche.AddHandler(PointerReleasedEvent, Losgelassen, RoutingStrategies.Tunnel);
        Baumflaeche.AddHandler(PointerCaptureLostEvent, (_, _) => Abbrechen(), RoutingStrategies.Direct | RoutingStrategies.Bubble);
        AddHandler(KeyDownEvent, TasteGedrueckt, RoutingStrategies.Tunnel);
        AddHandler(KeyUpEvent, (_, e) => { if (e.Key is Key.LeftCtrl or Key.RightCtrl) Ziehschildern(kopieren: false); }, RoutingStrategies.Tunnel);
    }

    private TresorViewModel? Tresor => DataContext as TresorViewModel;

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (_beobachtet is not null) _beobachtet.PropertyChanged -= TresorGeaendert;
        _beobachtet = Tresor;
        if (_beobachtet is not null) _beobachtet.PropertyChanged += TresorGeaendert;
    }

    /// <summary>Verschwindet die Schublade, die den Fokus hatte, gingen sonst die Tastenkürzel ins Leere.</summary>
    private void TresorGeaendert(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(TresorViewModel.Schublade)) return;
        Dispatcher.UIThread.Post(() =>
        {
            if (IsLoaded && IsEffectivelyEnabled && TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement() is null or Window)
                BaumFokussieren();
        }, DispatcherPriority.Loaded);
    }

    private void SucheBeendenGeklickt(object? sender, RoutedEventArgs e)
    {
        Tresor?.SucheLeerenCommand.Execute(null);
        BaumFokussieren();
    }

    public void BaumFokussieren()
    {
        if (Tresor is { HatSuche: true })
        {
            Suchfeld.Focus(); // der Baum ist gerade verdeckt
            return;
        }
        if (Tresor?.Auswahl is { } auswahl && Baum.TreeContainerFromItem(auswahl) is { IsEffectivelyVisible: true } zeile) zeile.Focus();
        else Focus(); // ohne Fokus in der Ansicht wirken die Tastenkürzel nicht
    }

    protected override void OnLoaded(RoutedEventArgs e)
    {
        base.OnLoaded(e);
        if (Tresor is { } tresor) Aufteilung.ColumnDefinitions[0].Width = new GridLength(tresor.Einstellungen.Verzeichnisbreite);
        BaumFokussieren();
    }

    protected override void OnUnloaded(RoutedEventArgs e)
    {
        _umbenennen.Stop();
        Abbrechen();
        base.OnUnloaded(e);
    }

    private void Gedrueckt(object? sender, PointerPressedEventArgs e)
    {
        _umbenennen.Stop();
        _nochmalGeklickt = null;
        if (Tresor is { HatSuche: true }) return; // Klick in die Trefferliste
        var (knoten, _) = ZeileBei(e.GetPosition(Baumflaeche));
        if (Tresor is { HatUngespeicherteBearbeitung: true } bearbeitet && !IstBedienelement(e.Source))
        {
            // Erst nachfragen, dann wechseln
            e.Handled = true;
            _ = bearbeitet.AuswaehlenAsync(knoten);
            return;
        }
        var tasten = e.GetCurrentPoint(Baumflaeche).Properties;
        if (tasten.IsRightButtonPressed)
        {
            // Das Menü bezieht sich auf die Zeile unter dem Mauszeiger, auf freier Fläche auf die oberste Ebene.
            if (knoten is { IstMarkiert: true }) e.Handled = true; // für alle markierten
            else if (Tresor is { } tresor)
            {
                tresor.MarkierungAufheben();
                tresor.Auswahl = knoten;
            }
            BaumFokussieren();
            return;
        }
        // Mit dem Finger wird geblättert, dort gibt es "Verschieben nach …".
        if (!tasten.IsLeftButtonPressed || e.Pointer.Type == PointerType.Touch) return;
        if (IstBedienelement(e.Source)) return;
        if (Tresor is { } markierend && (e.KeyModifiers & (KeyModifiers.Control | KeyModifiers.Shift)) is var taste and not KeyModifiers.None)
        {
            e.Handled = true;
            if (knoten is null) return;
            if (taste.HasFlag(KeyModifiers.Shift))
            {
                markierend.MarkierenBis(knoten);
                Focus();
                return;
            }
            if (knoten.IstVirtuell) return;
            // Ein Klick mit Strg markiert, Ziehen mit Strg kopiert: Das entscheidet sich erst danach
            _umschalten = true;
            _quelle = knoten;
            _quellen = knoten.IstMarkiert ? markierend.Markiert : [knoten];
            _start = e.GetPosition(Baumflaeche);
            return;
        }
        // Zweiter Klick auf den Namen einer bereits gewählten Zeile: umbenennen
        if (knoten is { IstVirtuell: false } && knoten == Tresor?.Auswahl && e.Source is TextBlock
            && (e.ClickCount == 1 ? Baum.IsKeyboardFocusWithin : e.ClickCount == 2 && !knoten.IstVerzeichnis))
        {
            _nochmalGeklickt = knoten;
            _umbenennen.Interval = e.ClickCount == 2 ? TimeSpan.FromMilliseconds(1)
                : knoten.IstVerzeichnis ? Tresor!.UmbenennenNach * 2 : Tresor!.UmbenennenNach;
        }
        // Markiertes lässt sich gemeinsam ziehen. Ob es ein einfacher Klick war, zeigt sich erst beim Loslassen.
        if (knoten is { IstMarkiert: true }) e.Handled = true;
        else Tresor?.MarkierungAufheben();
        if (knoten is null)
        {
            if (Tresor is { } t) t.Auswahl = null;
            Focus();
        }
        if (knoten is { IstVirtuell: true }) return; // Verweise bleiben, wo sie sind
        _quelle = knoten;
        _quellen = knoten is null ? [] : knoten.IstMarkiert ? Tresor!.Markiert : [knoten];
        _start = e.GetPosition(Baumflaeche);
    }

    /// <summary>Pfeil zum Aufklappen oder Bildlaufleiste.</summary>
    private static bool IstBedienelement(object? quelle) =>
        quelle is Visual v && (v.FindAncestorOfType<ToggleButton>(true) is not null || v.FindAncestorOfType<ScrollBar>(true) is not null);

    private void Bewegt(object? sender, PointerEventArgs e)
    {
        if (_quelle is null) return;
        _maus = e.GetPosition(Baumflaeche);
        if (!_zieht)
        {
            if (Math.Abs(_maus.X - _start.X) < Ziehschwelle && Math.Abs(_maus.Y - _start.Y) < Ziehschwelle) return;
            _zieht = true;
            e.Pointer.Capture(Baumflaeche);
            Ziehschild.IsVisible = true;
            _takt.Start();
        }
        Ziehschildern(e.KeyModifiers.HasFlag(KeyModifiers.Control));
        ZielBestimmen();
        e.Handled = true;
    }

    private void Ziehschildern(bool kopieren)
    {
        if (!_zieht || _quelle is null) return;
        string was = _quellen.Count == 1 ? _quelle.Name : $"{_quellen.Count} Einträge";
        Ziehtext.Text = kopieren ? $"Kopieren: {was}" : was;
    }

    private async void Losgelassen(object? sender, PointerReleasedEventArgs e)
    {
        var (quelle, ziel, ablage, gueltig) = (_quelle, _ziel, _ablage, _zieht && _zielGueltig);
        var quellen = _quellen;
        bool zog = _zieht, umschalten = _umschalten;
        Abbrechen();
        if (!zog && _nochmalGeklickt is not null) _umbenennen.Start();
        if (!zog)
        {
            if (umschalten && quelle is not null)
            {
                Tresor?.MarkierungUmschalten(quelle);
                Focus();
                e.Handled = true;
            }
            else if (quelle is { IstMarkiert: true } && Tresor is { } geklickt)
            {
                geklickt.Auswahl = quelle; // einfacher Klick, hebt die Markierung auf
                Dispatcher.UIThread.Post(BaumFokussieren, DispatcherPriority.Loaded);
            }
            return;
        }
        e.Pointer.Capture(null);
        e.Handled = true;
        if (gueltig && quelle is not null && Tresor is { } tresor)
        {
            await tresor.AblegenAsync(quellen, ziel, ablage, kopieren: e.KeyModifiers.HasFlag(KeyModifiers.Control));
            Dispatcher.UIThread.Post(BaumFokussieren, DispatcherPriority.Loaded);
        }
    }

    private void TasteGedrueckt(object? sender, KeyEventArgs e)
    {
        _umbenennen.Stop();
        if (e.Key is Key.LeftCtrl or Key.RightCtrl) Ziehschildern(kopieren: true);
        if (_zieht && e.Key == Key.Escape)
        {
            Abbrechen();
            e.Handled = true;
            return;
        }
        if (Tresor is { HatSuche: false } klappend && e is { Key: Key.Down or Key.Up, KeyModifiers: KeyModifiers.Control }
            && (e.Source as Visual)?.FindAncestorOfType<TextBox>(true) is null)
        {
            e.Handled = true;
            (e.Key == Key.Down ? klappend.AllesAufklappenCommand : klappend.AllesZuklappenCommand).Execute(null);
            Dispatcher.UIThread.Post(BaumFokussieren, DispatcherPriority.Loaded);
            return;
        }
        if (Tresor is { HatMarkierung: true } doppelt && e is { Key: Key.D, KeyModifiers: KeyModifiers.Control })
        {
            // Bei einer Markierung liegt der Fokus nicht im Baum
            e.Handled = true;
            doppelt.KopierenCommand.Execute(null);
            return;
        }
        if (Tresor is { HatMarkierung: true } markiert && e.Key is (Key.Escape or Key.Delete) && e.KeyModifiers == KeyModifiers.None)
        {
            e.Handled = true;
            if (e.Key == Key.Delete) markiert.LoeschenCommand.Execute(null);
            else markiert.MarkierungAufheben();
            return;
        }
        // Die Suche endet mit Esc von überall aus, nur nicht mitten in der Bearbeitung einer Schublade
        if (e.Key == Key.Escape && Tresor is { HatSuche: true, Schublade: not { IstBearbeitung: true } } gesucht)
        {
            gesucht.SucheLeerenCommand.Execute(null);
            BaumFokussieren();
            e.Handled = true;
            return;
        }
        if (e is { Key: Key.F, KeyModifiers: KeyModifiers.Control })
        {
            Suchfeld.Focus();
            Suchfeld.SelectAll();
            e.Handled = true;
            return;
        }
        if (Tresor is { HatSuche: true } suchend && (Suchfeld.IsKeyboardFocusWithin || Trefferliste.IsKeyboardFocusWithin))
        {
            if (e.Key == Key.Escape)
            {
                suchend.Suchtext = "";
                BaumFokussieren();
                e.Handled = true;
            }
            else if (Suchfeld.IsKeyboardFocusWithin && e.Key is (Key.Down or Key.Enter) && suchend.Treffer.Count > 0)
            {
                suchend.GewaehlterTreffer ??= suchend.Treffer[0];
                Trefferliste.ContainerFromItem(suchend.GewaehlterTreffer ?? suchend.Treffer[0])?.Focus();
                e.Handled = true;
            }
            return;
        }
        if (Tresor is { HatUngespeicherteBearbeitung: true } tresor && Baum.IsKeyboardFocusWithin
            && e.Key is Key.Up or Key.Down or Key.Left or Key.Right or Key.Home or Key.End or Key.PageUp or Key.PageDown)
        {
            // Die Pfeiltasten würden die Auswahl wechseln
            e.Handled = true;
            _ = tresor.BearbeitungAbschliessenAsync();
        }
    }

    private void Abbrechen()
    {
        _takt.Stop();
        ZielSetzen(null, Ablage.Hinein, false);
        _quelle = null;
        _quellen = [];
        _umschalten = false;
        _zieht = false;
        _verweilt = null;
        Ziehschild.IsVisible = false;
        Baumflaeche.Cursor = null;
    }

    private void ZielBestimmen()
    {
        if (_quelle is null || Tresor is not { } tresor) return;
        Canvas.SetLeft(Ziehschild, _maus.X + 14);
        Canvas.SetTop(Ziehschild, _maus.Y + 10);

        if (!new Rect(Baumflaeche.Bounds.Size).Contains(_maus))
        {
            ZielSetzen(null, Ablage.Hinein, false);
            return;
        }

        var (knoten, anteil) = ZeileBei(_maus);
        var ablage = Ablage.Hinein;
        if (knoten is not null)
        {
            // Zwischen Zeilen gleicher Art einsortieren, auf der Mitte eines Verzeichnisses hineinlegen
            if (knoten.IstVerzeichnis && _quellen.Any(q => q.IstVerzeichnis))
                ablage = anteil < 0.25 ? Ablage.Davor : anteil > 0.75 ? Ablage.Danach : Ablage.Hinein;
            else if (!knoten.IstVerzeichnis)
                ablage = anteil < 0.5 ? Ablage.Davor : Ablage.Danach;
        }
        ZielSetzen(knoten, ablage, tresor.KannAblegen(_quellen, knoten, ablage));
    }

    private void ZielSetzen(KnotenViewModel? ziel, Ablage ablage, bool gueltig)
    {
        if (_ziel is not null && _ziel != ziel) _ziel.Ziel = null;
        _ziel = ziel;
        _ablage = ablage;
        _zielGueltig = gueltig;
        if (ziel is not null) ziel.Ziel = gueltig ? ablage : null;
        if (_zieht) Baumflaeche.Cursor = new Cursor(gueltig ? StandardCursorType.Hand : StandardCursorType.No);
    }

    /// <summary>Am Rand weiterblättern und zugeklappte Verzeichnisse nach kurzem Verweilen öffnen.</summary>
    private void Takt()
    {
        if (Baum.FindDescendantOfType<ScrollViewer>() is { } bildlauf)
        {
            double schritt = _maus.Y < Randzone ? -12 : _maus.Y > Baumflaeche.Bounds.Height - Randzone ? 12 : 0;
            if (schritt != 0) bildlauf.Offset = bildlauf.Offset.WithY(Math.Clamp(bildlauf.Offset.Y + schritt, 0, bildlauf.ScrollBarMaximum.Y));
        }
        ZielBestimmen();

        if (_ziel != _verweilt) (_verweilt, _verweiltTakte) = (_ziel, 0);
        else if (_zielGueltig && _ablage == Ablage.Hinein && _ziel is not null && ++_verweiltTakte == 14) _ziel.IstAufgeklappt = true;
    }

    /// <summary>Zeile an dieser Höhe und wie weit unten darin (0 bis 1). Die ganze Breite zählt.</summary>
    private (KnotenViewModel? Knoten, double Anteil) ZeileBei(Point punkt)
    {
        foreach (var eintrag in Baum.GetVisualDescendants().OfType<TreeViewItem>())
        {
            if (!eintrag.IsEffectivelyVisible || eintrag.DataContext is not KnotenViewModel knoten) continue;
            if (eintrag.GetVisualDescendants().OfType<Control>().FirstOrDefault(c => c.Name == "PART_LayoutRoot") is not { } zeile) continue;
            if (zeile.TranslatePoint(default, Baumflaeche) is not { } oben) continue;
            if (punkt.Y >= oben.Y && punkt.Y < oben.Y + zeile.Bounds.Height)
                return (knoten, (punkt.Y - oben.Y) / zeile.Bounds.Height);
        }
        return (null, 0);
    }
}
