using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Ylkm.UI.ViewModels;
using static Ylkm.Core.Sprache;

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
        Baum.ContextMenu!.Opening += (_, e) => e.Cancel = Tresor is not { } t || (t.Menueziel ?? t.Auswahl) is { IstFavoritenliste: true };
        // Der gewählte Befehl hat sich das Ziel dann schon gemerkt
        Baum.ContextMenu!.Closed += (_, _) => Dispatcher.UIThread.Post(() => { if (Tresor is { } t) t.Menueziel = null; });
        Verzeichnisinhalt.AddHandler(ToolTip.ToolTipOpeningEvent, (_, e) => e.Cancel = _zieht);
        Verzeichnisinhalt.AddHandler(ContextRequestedEvent, MenueRechtsVerlangt, RoutingStrategies.Tunnel);
        Verzeichnisinhalt.AddHandler(PointerPressedEvent, RechtsGedrueckt, RoutingStrategies.Tunnel);
        Baumflaeche.AddHandler(PointerPressedEvent, Gedrueckt, RoutingStrategies.Tunnel);
        Aufteilung.AddHandler(PointerMovedEvent, Bewegt, RoutingStrategies.Tunnel);
        Aufteilung.AddHandler(PointerReleasedEvent, Losgelassen, RoutingStrategies.Tunnel);
        Aufteilung.AddHandler(PointerCaptureLostEvent, (_, _) => Abbrechen(), RoutingStrategies.Direct | RoutingStrategies.Bubble);
        Baum.AddHandler(ContextRequestedEvent, MenueVerlangt, RoutingStrategies.Tunnel);
        AddHandler(KeyDownEvent, TasteGedrueckt, RoutingStrategies.Tunnel);
        // Erst wenn nichts anderes Esc verbraucht hat, etwa eine offene Auswahlliste
        AddHandler(KeyDownEvent, (_, e) =>
        {
            if (e is not { Key: Key.Escape, KeyModifiers: KeyModifiers.None } || Tresor?.Schublade is not { IstBearbeitung: true } bearbeitet) return;
            e.Handled = true;
            bearbeitet.AbbrechenCommand.Execute(null);
        });
        Inhaltsliste.DoubleTapped += (_, e) =>
        {
            if ((e.Source as StyledElement)?.DataContext is KnotenViewModel knoten) EintragOeffnen(knoten);
        };
        Inhaltsliste.KeyDown += (_, e) =>
        {
            if (Inhaltsliste.SelectedItem is not KnotenViewModel knoten || Tresor is not { } tresor) return;
            if (e.Key == Key.Enter) EintragOeffnen(knoten);
            else if ((e.Key, e.KeyModifiers) switch
            {
                (Key.F2, KeyModifiers.None) => tresor.UmbenennenCommand,
                (Key.Delete, KeyModifiers.None) => tresor.LoeschenCommand,
                (Key.D, KeyModifiers.Control) => tresor.KopierenCommand,
                _ => (System.Windows.Input.ICommand?)null,
            } is { } befehl)
            {
                tresor.Menueziel = knoten;
                if (befehl.CanExecute(null)) befehl.Execute(null);
                tresor.Menueziel = null;
            }
            else return;
            e.Handled = true;
        };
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
        SeitenAnpassen();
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

    private void EintragOeffnen(KnotenViewModel knoten)
    {
        Tresor?.Oeffnen(knoten);
        Dispatcher.UIThread.Post(() =>
        {
            if (Tresor?.Auswahl is { IstVerzeichnis: true }) Inhaltsliste.Focus();
            else BaumFokussieren();
        }, DispatcherPriority.Loaded);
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
        SeitenAnpassen();
        BaumFokussieren();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == Platz.SchmalProperty && IsLoaded) SeitenAnpassen();
    }

    /// <summary>Nebeneinander oder, auf dem Handy, nur eine von beiden Seiten.</summary>
    private void SeitenAnpassen()
    {
        if (Tresor is not { } tresor) return;
        if (_schublade != tresor.Schublade)
        {
            if (_schublade is not null) _schublade.PropertyChanged -= SchubladeGeaendert;
            _schublade = tresor.Schublade;
            if (_schublade is not null) _schublade.PropertyChanged += SchubladeGeaendert;
        }
        if (_schublade is null or { IstBearbeitung: true }) _beimVerzeichnis = false;
        bool schmal = Platz.GetSchmal(this), inhalt = _schublade is not null && !_beimVerzeichnis;
        Classes.Set("inhalt", inhalt);
        var (links, rechts) = (Aufteilung.ColumnDefinitions[0], Aufteilung.ColumnDefinitions[2]);
        links.MinWidth = schmal ? 0 : 240;
        rechts.MinWidth = schmal ? 0 : 360;
        links.Width = !schmal ? new GridLength(tresor.Einstellungen.Verzeichnisbreite) : inhalt ? new GridLength(0) : GridLength.Star;
        rechts.Width = !schmal || inhalt ? GridLength.Star : new GridLength(0);
        Verzeichnisseite.IsVisible = !schmal || !inhalt;
        Inhaltsseite.IsVisible = !schmal || inhalt;
        Trennlinie.IsVisible = !schmal;
    }

    /// <summary>Handy: Das Menü einer Tresorschublade wählt sie nur aus, das Verzeichnis bleibt stehen.</summary>
    private bool _beimVerzeichnis;
    private SchubladeViewModel? _schublade;

    private void SchubladeGeaendert(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SchubladeViewModel.IstBearbeitung)) SeitenAnpassen();
    }

    private void ZurueckGeklickt(object? sender, RoutedEventArgs e) => Zurueck();

    /// <returns>false, wenn es hier nichts mehr zurückzugehen gibt.</returns>
    public bool Zurueck()
    {
        if (Tresor is not { } tresor) return false;
        if (Baum.ContextMenu is { IsOpen: true } menue)
        {
            menue.Close();
            return true;
        }
        if (tresor.Schublade is { IstBearbeitung: true })
        {
            _ = tresor.BearbeitungAbschliessenAsync();
            return true;
        }
        if (tresor.HatMarkierung)
        {
            tresor.MarkierungAufheben();
            return true;
        }
        if (Platz.GetSchmal(this) && Classes.Contains("inhalt"))
        {
            // Das Verzeichnis bleibt gewählt, Neues entsteht also daneben
            tresor.GewaehlterTreffer = null;
            tresor.Auswahl = tresor.Auswahl?.Eltern;
            return true;
        }
        if (!tresor.HatSuche) return false;
        tresor.SucheLeerenCommand.Execute(null);
        return true;
    }

    protected override void OnUnloaded(RoutedEventArgs e)
    {
        _umbenennen.Stop();
        Abbrechen();
        _nochmalGeklickt = null;
        if (_schublade is not null) _schublade.PropertyChanged -= SchubladeGeaendert;
        _schublade = null;
        base.OnUnloaded(e);
    }

    private void Gedrueckt(object? sender, PointerPressedEventArgs e)
    {
        _umbenennen.Stop();
        _nochmalGeklickt = null;
        if (Tresor is { HatSuche: true }) return; // Klick in die Trefferliste
        _gehalten = false;
        _finger = e.Pointer.Type == PointerType.Touch ? e.GetPosition(Baumflaeche) : null;
        _doppelt = e.ClickCount % 2 == 0;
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
            _start = e.GetPosition(Aufteilung);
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
        if (knoten is { IstFavoritenliste: true }) return;
        _quelle = knoten;
        _quellen = knoten is null ? [] : knoten.IstMarkiert ? Tresor!.Markiert : [knoten];
        _start = e.GetPosition(Aufteilung);
    }

    // ---- Verzeichnisinhalt rechts ----

    private bool _vonRechts;

    private static KnotenViewModel? EintragVon(object? quelle) =>
        (quelle as Visual)?.FindAncestorOfType<ListBoxItem>(true)?.DataContext as KnotenViewModel;

    private void RechtsGedrueckt(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(Aufteilung).Properties.IsLeftButtonPressed || e.Pointer.Type == PointerType.Touch || IstBedienelement(e.Source)) return;
        if (EintragVon(e.Source) is not { } knoten) return;
        (_quelle, _quellen, _vonRechts, _start) = (knoten, [knoten], true, e.GetPosition(Aufteilung));
    }

    /// <summary>Dasselbe Menü wie links. Auf freier Fläche gilt es für das angezeigte Verzeichnis selbst.</summary>
    private void MenueRechtsVerlangt(object? sender, ContextRequestedEventArgs e)
    {
        if (Tresor is not { } tresor) return;
        var knoten = e.TryGetPosition(Verzeichnisinhalt, out _) ? EintragVon(e.Source) : Inhaltsliste.SelectedItem as KnotenViewModel;
        if (knoten is not null) Inhaltsliste.SelectedItem = knoten;
        tresor.Menueziel = knoten;
    }

    /// <summary>Pfeil zum Aufklappen oder Bildlaufleiste.</summary>
    private static bool IstBedienelement(object? quelle) =>
        quelle is Visual v && (v.FindAncestorOfType<ToggleButton>(true) is not null || v.FindAncestorOfType<ScrollBar>(true) is not null);

    private void Bewegt(object? sender, PointerEventArgs e)
    {
        if (_quelle is null) return;
        _maus = e.GetPosition(Aufteilung);
        if (!_zieht)
        {
            if (Math.Abs(_maus.X - _start.X) < Ziehschwelle && Math.Abs(_maus.Y - _start.Y) < Ziehschwelle) return;
            _zieht = true;
            foreach (var q in _quellen) q.IstGezogen = true;
            e.Pointer.Capture(Aufteilung);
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
        string was = _quellen.Count == 1 ? _quelle.Name : F($"{_quellen.Count} Einträge");
        Ziehtext.Text = kopieren ? F($"Kopieren: {was}") : was;
    }

    private async void Losgelassen(object? sender, PointerReleasedEventArgs e)
    {
        if (_finger is { } finger)
        {
            _finger = null;
            Angetippt(finger, e);
            return;
        }
        var (quelle, ziel, ablage, gueltig) = (_quelle, _ziel, _ablage, _zieht && _zielGueltig);
        var quellen = _quellen;
        bool zog = _zieht, umschalten = _umschalten, vonRechts = _vonRechts;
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
            await tresor.AblegenAsync(quellen, ziel, ablage, kopieren: e.KeyModifiers.HasFlag(KeyModifiers.Control), zeigen: !vonRechts);
            if (!vonRechts) Dispatcher.UIThread.Post(BaumFokussieren, DispatcherPriority.Loaded);
        }
    }

    private Point? _finger;
    private bool _gehalten, _doppelt;

    /// <summary>Mit dem Finger: Verzeichnisse auf- und zuklappen, im Auswahlmodus markieren. Alles andere erledigt der Baum.</summary>
    private void Angetippt(Point finger, PointerReleasedEventArgs e)
    {
        var ort = e.GetPosition(Baumflaeche);
        if (_gehalten)
        {
            e.Handled = true; // das Menü ist offen
            return;
        }
        if (Math.Abs(ort.X - finger.X) > 12 || Math.Abs(ort.Y - finger.Y) > 12 || IstBedienelement(e.Source) || Tresor is not { } tresor) return;
        var (knoten, _) = ZeileBei(ort);
        if (tresor.IstAuswahlmodus)
        {
            e.Handled = true;
            if (knoten is not null) tresor.MarkierungUmschalten(knoten);
        }
        else if (knoten is null) tresor.Auswahl = null;
        else if (knoten.IstVerzeichnis)
        {
            if (!_doppelt) knoten.IstAufgeklappt = !knoten.IstAufgeklappt; // einen Doppeltipp verarbeitet schon der Baum
        }
        else
        {
            _beimVerzeichnis = false;
            SeitenAnpassen(); // war sie schon gewählt, meldet der Baum nichts
        }
    }

    /// <summary>Gedrückt halten öffnet das Menü für die Zeile unter dem Finger.</summary>
    private void MenueVerlangt(object? sender, ContextRequestedEventArgs e)
    {
        if (_finger is not { } finger || Tresor is not { } tresor) return;
        _gehalten = true;
        if (tresor.HatUngespeicherteBearbeitung)
        {
            e.Handled = true;
            return;
        }
        var (knoten, _) = ZeileBei(finger);
        if (knoten is { IstMarkiert: true }) return;
        tresor.MarkierungAufheben();
        _beimVerzeichnis = knoten is { IstVerzeichnis: false };
        tresor.Auswahl = knoten;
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
        foreach (var q in _quellen) q.IstGezogen = false;
        _quelle = null;
        _quellen = [];
        _vonRechts = false;
        _umschalten = false;
        _zieht = false;
        _verweilt = null;
        Ziehschild.IsVisible = false;
        Aufteilung.Cursor = null;
    }

    private void ZielBestimmen()
    {
        if (_quelle is null || Tresor is not { } tresor) return;
        Canvas.SetLeft(Ziehschild, _maus.X + 14);
        Canvas.SetTop(Ziehschild, _maus.Y + 10);

        bool links = InBereich(Baumflaeche) is not null && !tresor.HatSuche;
        Baum.Classes.Set("zielt", links);
        Inhaltsliste.Classes.Set("zielt", !links);
        KnotenViewModel? knoten;
        double anteil;
        if (links) (knoten, anteil) = ZeileBei(InBereich(Baumflaeche)!.Value);
        else if (InBereich(Verzeichnisinhalt) is not null && Aufteilung.TranslatePoint(_maus, Inhaltsliste) is { Y: >= 0 } && tresor.Auswahl is { IstVerzeichnis: true } offen)
        {
            (knoten, anteil) = EintragBei();
            // Unter dem letzten Eintrag: in das angezeigte Verzeichnis, ans Ende
            if (knoten is null) (knoten, anteil) = tresor.Auswahl.Kinder.LastOrDefault(k => _quellen.Any(q => q.IstVerzeichnis == k.IstVerzeichnis)) is { } letzter ? (letzter, 1) : (offen, 0.5);
        }
        else
        {
            ZielSetzen(null, Ablage.Hinein, false);
            return;
        }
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

    /// <summary>Zeile, an der die Einfügestelle oder das Ziel gerade eingezeichnet ist.</summary>
    private KnotenViewModel? _linie;

    private void ZielSetzen(KnotenViewModel? ziel, Ablage ablage, bool gueltig)
    {
        if (_linie is not null) _linie.Ziel = null;
        _linie = null;
        _ziel = ziel;
        _ablage = ablage;
        _zielGueltig = gueltig;
        if (ziel is not null && gueltig && Tresor is { } tresor)
        {
            var zeilen = Baum.Classes.Contains("zielt") ? tresor.SichtbareZeilen : tresor.Auswahl?.Kinder ?? [];
            tresor.PlatzMachen(zeilen, ziel, ablage);
            _linie = ziel;
            // Hinter ein aufgeklapptes Verzeichnis heißt: hinter dessen Inhalt
            if (ablage == Ablage.Danach && zeilen.FirstOrDefault(k => k.WeichtRunter) is { } naechster && naechster != ziel && naechster.Eltern == ziel.Eltern)
                (_linie, ablage) = (naechster, Ablage.Davor);
            _linie.Ziel = ablage;
        }
        else Tresor?.PlatzMachen();
        if (_zieht) Aufteilung.Cursor = new Cursor(gueltig ? StandardCursorType.Hand : StandardCursorType.No);
    }

    /// <summary>Am Rand weiterblättern und zugeklappte Verzeichnisse nach kurzem Verweilen öffnen.</summary>
    private void Takt()
    {
        Control flaeche = InBereich(Baumflaeche, seitlich: true) is not null ? Baumflaeche : Inhaltsliste;
        if ((flaeche == Baumflaeche ? Baum : (Control)Inhaltsliste).FindDescendantOfType<ScrollViewer>() is { } bildlauf && Aufteilung.TranslatePoint(_maus, flaeche) is { } dort)
        {
            double schritt = dort.Y < Randzone ? -12 : dort.Y > flaeche.Bounds.Height - Randzone ? 12 : 0;
            if (schritt != 0) bildlauf.Offset = bildlauf.Offset.WithY(Math.Clamp(bildlauf.Offset.Y + schritt, 0, bildlauf.ScrollBarMaximum.Y));
        }
        ZielBestimmen();

        if (_ziel != _verweilt) (_verweilt, _verweiltTakte) = (_ziel, 0);
        else if (_zielGueltig && _ablage == Ablage.Hinein && _ziel is not null && ++_verweiltTakte == 14) _ziel.IstAufgeklappt = true;
    }

    /// <summary>Mauszeiger innerhalb dieses Bereichs oder null.</summary>
    /// <param name="seitlich">Auch darüber und darunter.</param>
    private Point? InBereich(Control bereich, bool seitlich = false) =>
        bereich.IsEffectivelyVisible && Aufteilung.TranslatePoint(_maus, bereich) is { } p && p.X >= 0 && p.X < bereich.Bounds.Width
        && (seitlich || (p.Y >= 0 && p.Y < bereich.Bounds.Height)) ? p : null;

    private (KnotenViewModel? Knoten, double Anteil) EintragBei()
    {
        if (Aufteilung.TranslatePoint(_maus, Inhaltsliste) is not { } punkt) return (null, 0);
        foreach (var zeile in Inhaltsliste.GetRealizedContainers())
            if (zeile.DataContext is KnotenViewModel knoten && zeile.TranslatePoint(default, Inhaltsliste) is { } oben && punkt.Y >= oben.Y && punkt.Y < oben.Y + zeile.Bounds.Height)
                return (knoten, (punkt.Y - oben.Y) / zeile.Bounds.Height);
        return (null, 0);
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
