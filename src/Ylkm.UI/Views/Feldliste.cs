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
/// Liste von Feldern, die sich mit gedrückter linker Maustaste umsortieren lassen. Gegriffen wird am Rand
/// oder an den Punkten links, in Textfeldern markiert die Maus wie gewohnt Text.
/// </summary>
public sealed class Feldliste : ItemsControl
{
    private const double Ziehschwelle = 6, Randzone = 36;

    private readonly DispatcherTimer _takt;
    private VerschiebbaresFeld? _feld;
    private Point _start;
    private bool _zieht;
    private PointerEventArgs? _letzte;
    private int _stelle = -1;
    private TopLevel? _oben;

    public Feldliste()
    {
        _takt = new DispatcherTimer(TimeSpan.FromMilliseconds(30), DispatcherPriority.Input, (_, _) => Takt());
        _takt.Stop();
        _halten.Tick += (_, _) => FingerGreift();
        AddHandler(PointerPressedEvent, FingerGedrueckt, RoutingStrategies.Tunnel);
    }

    // ---- Mit dem Finger: Griff gedrückt halten, sonst wird geblättert ----

    private readonly DispatcherTimer _halten = new() { Interval = TimeSpan.FromMilliseconds(400) };
    private PointerPressedEventArgs? _finger;

    private void FingerGedrueckt(object? sender, PointerPressedEventArgs e)
    {
        if (e.Pointer.Type != PointerType.Touch || e.Source is not Visual quelle) return;
        if (!quelle.GetSelfAndVisualAncestors().TakeWhile(v => v != this).Any(v => v is Control c && c.Classes.Contains("griff"))) return;
        if ((quelle as StyledElement)?.DataContext is not VerschiebbaresFeld feld) return;
        (_finger, _feld, _start, _wartet) = (e, feld, e.GetPosition(this), true);
        _halten.Start();
    }

    private bool _wartet;

    private void FingerGreift()
    {
        _halten.Stop();
        if (_finger is null || _feld is null) return;
        _wartet = false;
        Greifen(_finger);
        _letzte = _finger;
        _finger = null;
    }

    private void Greifen(PointerEventArgs e)
    {
        _zieht = true;
        _feld!.IstGezogen = true;
        e.Pointer.Capture(this); // auch der Bildlauf verliert den Finger damit
        Cursor = new Cursor(StandardCursorType.SizeNorthSouth);
        _oben = TopLevel.GetTopLevel(this);
        _oben?.AddHandler(KeyDownEvent, TasteGedrueckt, RoutingStrategies.Tunnel);
        _takt.Start();
    }

    protected override Type StyleKeyOverride => typeof(ItemsControl);

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (e.Handled || e.Pointer.Type == PointerType.Touch || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
        if (e.Source is not Visual quelle || !this.IsVisualAncestorOf(quelle) || IstBedienelement(quelle)) return;
        _feld = (quelle as StyledElement)?.DataContext as VerschiebbaresFeld;
        _start = e.GetPosition(this);
    }

    private bool IstBedienelement(Visual quelle) =>
        quelle.GetSelfAndVisualAncestors().TakeWhile(v => v != this).Any(v => v is TextBox or Button or ComboBox or ScrollBar);

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (_feld is null) return;
        if (!_zieht)
        {
            var weg = e.GetPosition(this) - _start;
            double schwelle = _wartet ? 2 * Ziehschwelle : Ziehschwelle;
            if (Math.Abs(weg.X) < schwelle && Math.Abs(weg.Y) < schwelle) return;
            if (_wartet)
            {
                Beenden(); // der Finger blättert
                return;
            }
            Greifen(e);
        }
        _letzte = e;
        ZielBestimmen();
        e.Handled = true;
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        var (feld, stelle, zog) = (_feld, _stelle, _zieht);
        Beenden();
        if (!zog) return;
        e.Pointer.Capture(null);
        e.Handled = true;
        if (feld is not null && stelle >= 0) (DataContext as IFeldsortierung)?.FeldAblegen(feld, stelle);
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        if (_zieht && e.Pointer.Captured != this) Beenden();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        Beenden();
        base.OnDetachedFromVisualTree(e);
    }

    private void TasteGedrueckt(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape) return;
        Beenden(); // nur das Ziehen, nicht die Bearbeitung
        e.Handled = true;
    }

    private void Beenden()
    {
        _takt.Stop();
        _halten.Stop();
        (_finger, _wartet) = (null, false);
        _oben?.RemoveHandler(KeyDownEvent, TasteGedrueckt);
        _oben = null;
        if (_feld is not null) _feld.IstGezogen = false;
        ZielZeigen(-1);
        (_feld, _zieht, _letzte) = (null, false, null);
        Cursor = null;
    }

    /// <summary>Am oberen und unteren Rand weiterblättern.</summary>
    private void Takt()
    {
        if (_letzte is null || this.FindAncestorOfType<ScrollViewer>() is not { } bildlauf) return;
        double y = _letzte.GetPosition(bildlauf).Y;
        double schritt = y < Randzone ? -10 : y > bildlauf.Bounds.Height - Randzone ? 10 : 0;
        if (schritt == 0) return;
        bildlauf.Offset = bildlauf.Offset.WithY(Math.Clamp(bildlauf.Offset.Y + schritt, 0, bildlauf.ScrollBarMaximum.Y));
        ZielBestimmen();
    }

    private void ZielBestimmen()
    {
        if (_feld is null || _letzte is null) return;
        double y = _letzte.GetPosition(this).Y;
        int stelle = ItemCount;
        for (int i = 0; i < ItemCount; i++)
        {
            if (ContainerFromIndex(i) is not { } karte || karte.TranslatePoint(default, this) is not { } oben) continue;
            if (y >= oben.Y + karte.Bounds.Height / 2) continue;
            stelle = i;
            break;
        }
        // Direkt über oder unter sich selbst ändert sich nichts
        int von = Items.IndexOf(_feld);
        ZielZeigen(stelle == von || stelle == von + 1 ? -1 : stelle);
    }

    private void ZielZeigen(int stelle)
    {
        _stelle = stelle;
        for (int i = 0; i < ItemCount; i++)
            if (Items[i] is VerschiebbaresFeld f)
            {
                f.ZielDavor = i == stelle;
                f.ZielDanach = stelle == ItemCount && i == stelle - 1;
                f.Ausweichen = stelle < 0 ? 0 : i == stelle - 1 ? -1 : i == stelle ? 1 : 0;
            }
    }
}
