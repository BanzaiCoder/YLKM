using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Ylkm.UI.ViewModels;

namespace Ylkm.UI.Mobil;

/// <summary>Inhalt eines Verzeichnisses, Favoriten oder Suchergebnisse.</summary>
public sealed partial class ListeView : UserControl
{
    private MobilViewModel? _mobil;
    private readonly Dictionary<object, double> _stellen = [];
    private object _seite = "";

    public ListeView()
    {
        InitializeComponent();
        _lang.Tick += (_, _) => { _lang.Stop(); Greifen(); };
        _takt.Tick += (_, _) => Takt();
        Bildlauf.AddHandler(PointerPressedEvent, Gedrueckt, RoutingStrategies.Tunnel);
        AddHandler(PointerMovedEvent, Bewegt, RoutingStrategies.Tunnel, handledEventsToo: true);
        AddHandler(PointerReleasedEvent, Losgelassen, RoutingStrategies.Tunnel, handledEventsToo: true);
        AddHandler(PointerCaptureLostEvent, (_, _) => { if (_zieht && _zeiger?.Captured != this) Beenden(); }, RoutingStrategies.Direct | RoutingStrategies.Bubble);
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (_mobil is not null) _mobil.PropertyChanged -= Geaendert;
        _mobil = DataContext as MobilViewModel;
        if (_mobil is not null) _mobil.PropertyChanged += Geaendert;
    }

    private void Geaendert(object? sender, PropertyChangedEventArgs e)
    {
        if (_mobil is null) return;
        if (string.IsNullOrEmpty(e.PropertyName)) Beenden(); // anderer oder gesperrter Tresor
        if (e.PropertyName == nameof(MobilViewModel.IstSuche) && _mobil.IstSuche)
            Dispatcher.UIThread.Post(() => Suchfeld.Focus(), DispatcherPriority.Loaded);
        if (e.PropertyName is not (nameof(MobilViewModel.Ort) or nameof(MobilViewModel.Bereich))) return;

        // Beim Zurückgehen steht die Liste wieder dort, wo man sie verlassen hat, neue Seiten beginnen oben
        object seite = _mobil.IstFavoriten ? "Favoriten" : (object?)_mobil.Ort ?? "oben";
        if (seite == _seite) return;
        _stellen[_seite] = Bildlauf.Offset.Y;
        bool zurueck = _seite is KnotenViewModel vorher && (vorher.Eltern ?? (object)"oben") == seite;
        _seite = seite;
        double stelle = zurueck ? _stellen.GetValueOrDefault(seite) : 0;
        Dispatcher.UIThread.Post(() => Bildlauf.Offset = Bildlauf.Offset.WithY(stelle), DispatcherPriority.Loaded);
    }

    // ---- Mit dem Finger verschieben ----

    /// <summary>Nach kurzem Halten kommen die Funktionen, nach diesem längeren hängt der Eintrag am Finger.</summary>
    private readonly DispatcherTimer _lang = new() { Interval = TimeSpan.FromMilliseconds(1100) };
    private readonly DispatcherTimer _takt = new() { Interval = TimeSpan.FromMilliseconds(40) };
    private const int VerweilenTakte = 18;
    private const double Wackeln = 12, Randzone = 44;

    private IPointer? _zeiger;
    private KnotenViewModel? _quelle;
    private Listenknopf? _knopf;
    private Point _start, _finger, _zuletztGeoeffnetBei;
    private bool _zieht, _ruhtSeitOeffnen;
    private KnotenViewModel? _ziel;
    private Ablage _ablage;
    private bool _gueltig, _aufKopf;
    private object? _verweilt;
    private int _takte;

    private void Gedrueckt(object? sender, PointerPressedEventArgs e)
    {
        Beenden();
        if (_mobil is not { Tresor: { IstAuswahlmodus: false }, HatBlatt: false } mobil || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
        if ((e.Source as Visual)?.FindAncestorOfType<Listenknopf>(true) is not { DataContext: KnotenViewModel knoten } knopf) return;
        (_zeiger, _quelle, _knopf, _start, _finger) = (e.Pointer, knoten, knopf, e.GetPosition(this), e.GetPosition(this));
        if (mobil.Zuverschieben == knoten)
        {
            e.Handled = true; // weder antippen noch blättern
            Greifen();
        }
        else if (!mobil.HatVerschiebung) _lang.Start();
    }

    private void Greifen()
    {
        if (_mobil is not { } mobil || _quelle is not { } knoten || _zeiger is null) return;
        mobil.BlattSchliessen();
        mobil.VerschiebungBeenden();
        _knopf?.Vergessen();
        _zieht = true;
        (_zuletztGeoeffnetBei, _ruhtSeitOeffnen) = (_finger, false);
        _zeiger.Capture(this); // auch der Bildlauf verliert den Finger damit
        knoten.IstGezogen = true;
        Schwebesymbol.Art = knoten.IstVerzeichnis ? "ordner" : "schublade";
        Schwebetext.Text = knoten.Name;
        Schwebend.IsVisible = true;
        _takt.Start();
        ZielBestimmen();
    }

    private void Bewegt(object? sender, PointerEventArgs e)
    {
        if (_quelle is null || e.Pointer != _zeiger) return;
        _finger = e.GetPosition(this);
        if (!_zieht)
        {
            // Der Finger blättert
            if (Math.Abs(_finger.X - _start.X) > Wackeln || Math.Abs(_finger.Y - _start.Y) > Wackeln) Beenden();
            return;
        }
        e.Handled = true;
        if (Math.Abs(_finger.X - _zuletztGeoeffnetBei.X) > Wackeln || Math.Abs(_finger.Y - _zuletztGeoeffnetBei.Y) > Wackeln) _ruhtSeitOeffnen = false;
        ZielBestimmen();
    }

    private async void Losgelassen(object? sender, PointerReleasedEventArgs e)
    {
        if (e.Pointer != _zeiger) return;
        var (zog, quelle, ziel, ablage, gueltig, mobil) = (_zieht, _quelle, _ziel, _ablage, _gueltig, _mobil);
        Beenden();
        if (!zog) return;
        e.Handled = true;
        e.Pointer.Capture(null);
        if (gueltig && quelle is not null && mobil is not null) await mobil.AblegenAsync(quelle, ziel, ablage);
    }

    private void Beenden()
    {
        _lang.Stop();
        _takt.Stop();
        ZielSetzen(null, Ablage.Hinein, false);
        if (_zieht && _quelle is not null) _quelle.IstGezogen = false;
        Schwebend.IsVisible = false;
        (_zeiger, _quelle, _knopf, _zieht, _verweilt, _aufKopf) = (null, null, null, false, null, false);
    }

    private void ZielBestimmen()
    {
        if (_mobil is not { Tresor: { } tresor } mobil || _quelle is not { } quelle) return;
        // Über dem Finger, sonst verdeckt ihn die Hand
        Schwebend.Measure(Size.Infinity);
        Canvas.SetLeft(Schwebend, Math.Clamp(_finger.X - 40, 0, Math.Max(0, Bounds.Width - Schwebend.DesiredSize.Width)));
        Canvas.SetTop(Schwebend, Math.Max(0, _finger.Y - Schwebend.DesiredSize.Height - 12));

        double oben = Bildlauf.TranslatePoint(default, this)?.Y ?? 0;
        _aufKopf = _finger.Y < oben && _finger.Y >= 0 && !quelle.IstVerweis && mobil.KannZurueck;
        if (_finger.Y < oben || !new Rect(Bounds.Size).Contains(_finger))
        {
            ZielSetzen(null, Ablage.Hinein, false);
            return;
        }

        var (knoten, stelle) = EintragBei();
        if (knoten == quelle)
        {
            ZielSetzen(null, Ablage.Hinein, false);
            return;
        }
        // Verzeichnisse stehen immer vor den Schubladen: über einer Schublade gilt das Gleiche wie über der freien Fläche
        if (quelle.IstVerzeichnis && knoten is { IstVerzeichnis: false }) knoten = null;
        var ablage = Ablage.Hinein;
        if (knoten is null)
        {
            // Freie Fläche: ans Ende dieser Seite
            if (quelle.IstVerweis || quelle.Eltern == mobil.Ort)
            {
                knoten = (quelle.IstVerzeichnis ? mobil.Verzeichnisse : mobil.Schubladen).LastOrDefault();
                if (knoten == quelle || knoten is null)
                {
                    ZielSetzen(null, Ablage.Hinein, false);
                    return;
                }
                ablage = Ablage.Danach;
            }
            else knoten = mobil.Ort;
        }
        else if (knoten.IstVerzeichnis) ablage = !quelle.IstVerzeichnis ? Ablage.Hinein : stelle < 0.25 ? Ablage.Davor : stelle > 0.75 ? Ablage.Danach : Ablage.Hinein;
        else ablage = stelle < 0.5 ? Ablage.Davor : Ablage.Danach;
        ZielSetzen(knoten, ablage, tresor.KannAblegen([quelle], knoten, ablage));
    }

    private void ZielSetzen(KnotenViewModel? ziel, Ablage ablage, bool gueltig)
    {
        if (_ziel is not null) _ziel.Ziel = null;
        (_ziel, _ablage, _gueltig) = (ziel, ablage, gueltig);
        if (_mobil?.Tresor is not { } tresor) return;
        if (ziel is not null && gueltig) ziel.Ziel = ablage;
        if (ziel is not null && gueltig && ablage != Ablage.Hinein) tresor.PlatzMachen(ziel.IstVerzeichnis ? _mobil.Verzeichnisse : _mobil.Schubladen, ziel, ablage);
        else tresor.PlatzMachen();
    }

    /// <summary>Eintrag unter dem Finger und wie weit darin (0 bis 1): von oben nach unten, bei zwei Spalten von links nach rechts.</summary>
    private (KnotenViewModel? Knoten, double Stelle) EintragBei()
    {
        foreach (var liste in new[] { Ordnerliste, Schubladenliste })
        {
            foreach (var zeile in liste.GetRealizedContainers())
            {
                if (zeile.DataContext is not KnotenViewModel knoten || zeile.TranslatePoint(default, this) is not { } ort || !new Rect(ort, zeile.Bounds.Size).Contains(_finger)) continue;
                bool zwei = zeile.Bounds.Width < liste.Bounds.Width * 0.75;
                liste.Classes.Set("zweispaltig", zwei);
                return (knoten, zwei ? (_finger.X - ort.X) / zeile.Bounds.Width : (_finger.Y - ort.Y) / zeile.Bounds.Height);
            }
        }
        return (null, 0);
    }

    /// <summary>Am Rand weiterblättern. Wer über einem Verzeichnis oder dem Kopf der Seite verweilt, gelangt hinein oder eine Ebene zurück.</summary>
    private void Takt()
    {
        if (_mobil is not { } mobil || _quelle is not { } quelle) return;
        double oben = Bildlauf.TranslatePoint(default, this)?.Y ?? 0, y = _finger.Y - oben;
        double schritt = y is >= 0 and < Randzone ? -9 : y > Bildlauf.Bounds.Height - Randzone && y <= Bildlauf.Bounds.Height ? 9 : 0;
        if (schritt != 0) Bildlauf.Offset = Bildlauf.Offset.WithY(Math.Clamp(Bildlauf.Offset.Y + schritt, 0, Bildlauf.ScrollBarMaximum.Y));
        ZielBestimmen();

        object? worauf = _aufKopf ? Bildlauf : _gueltig && _ablage == Ablage.Hinein && _ziel != mobil.Ort ? _ziel : null;
        if (worauf != _verweilt) (_verweilt, _takte) = (worauf, 0);
        if (worauf is null || ++_takte < VerweilenTakte) return;
        // Nach dem Öffnen liegt schon das Nächste unter dem Finger. Es zählt erst, wenn er sich bewegt hat.
        if (_ruhtSeitOeffnen) return;
        (_verweilt, _takte, _zuletztGeoeffnetBei, _ruhtSeitOeffnen) = (null, 0, _finger, true);
        var ziel = _aufKopf ? mobil.Ort?.Eltern : _ziel;
        ZielSetzen(null, Ablage.Hinein, false);
        mobil.BeimZiehenOeffnen(quelle, ziel);
    }
}
