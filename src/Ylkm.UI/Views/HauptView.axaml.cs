using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Ylkm.UI.ViewModels;

namespace Ylkm.UI.Views;

public sealed partial class HauptView : UserControl
{
    private readonly DispatcherTimer _sperrpruefung = new();
    private HauptViewModel? _haupt;
    private Control? _letzterFokus;
    private Point? _griff;
    private VorlageBearbeitenDialog? _beobachtet;
    private VorlagenDialog? _liste;

    public HauptView()
    {
        InitializeComponent();
        BeendenEintrag.Click += (_, _) => _ = BeendenAsync();
        SizeChanged += (_, e) => PlatzAnpassen(e.NewSize.Width);
        ActualThemeVariantChanged += (_, _) => LeistenAnpassen();
        // Seit Android 15 liegt die Bildschirmtastatur über der Anwendung, davor verkleinert Android das Fenster selbst
        if (OperatingSystem.IsAndroidVersionAtLeast(35)) Tastaturplatz.Behavior = InputPaneAwareBehavior.Resize;
        Nutzflaeche.SizeChanged += (_, e) =>
        {
            Classes.Set("niedrig", _haupt is { IstMobil: true } && e.NewSize.Height < 520);
            if (_haupt is not { IstMobil: true } || e.NewSize.Height >= e.PreviousSize.Height) return;
            // Das Feld, in das gerade getippt wird, soll über der Tastatur stehen
            Dispatcher.UIThread.Post(() => (TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement() as TextBox)?.BringIntoView(), DispatcherPriority.Loaded);
        };
        _sperrpruefung.Tick += (_, _) => _haupt?.UntaetigkeitPruefen();

        Inhaltsbereich.AddHandler(GotFocusEvent, (_, e) => _letzterFokus = e.Source as Control, RoutingStrategies.Bubble, handledEventsToo: true);

        // Jede Eingabe zählt als Tätigkeit, auch wenn ein Bedienelement sie schon verarbeitet hat
        AddHandler(PointerMovedEvent, (_, _) => _haupt?.EingabeMelden(), RoutingStrategies.Tunnel, handledEventsToo: true);
        AddHandler(PointerPressedEvent, (_, _) => _haupt?.EingabeMelden(), RoutingStrategies.Tunnel, handledEventsToo: true);
        AddHandler(PointerWheelChangedEvent, (_, _) => _haupt?.EingabeMelden(), RoutingStrategies.Tunnel, handledEventsToo: true);
        AddHandler(KeyDownEvent, (_, _) => _haupt?.EingabeMelden(), RoutingStrategies.Tunnel, handledEventsToo: true);

        Titelleiste.PointerPressed += (_, e) =>
        {
            if (_haupt?.Dialog is not { } dialog || !e.GetCurrentPoint(Titelleiste).Properties.IsLeftButtonPressed) return;
            _griff = e.GetPosition(Dialogebene) - dialog.Versatz;
            e.Pointer.Capture(Titelleiste);
        };
        Titelleiste.PointerMoved += (_, e) =>
        {
            if (_griff is { } griff) DialogVerschieben(e.GetPosition(Dialogebene) - griff);
        };
        Titelleiste.PointerReleased += (_, _) => _griff = null;
        Titelleiste.PointerCaptureLost += (_, _) => _griff = null;
        // Nach einer Größenänderung nicht aus dem Fenster ragen lassen
        Dialogfenster.LayoutUpdated += (_, _) =>
        {
            if (_haupt?.Dialog is { } dialog) DialogVerschieben(dialog.Versatz);
        };

        // Beim Wechsel des Karteireiters immer am Textanfang beginnen
        Dialoginhalt.AddHandler(SelectingItemsControl.SelectionChangedEvent, (_, e) =>
        {
            if (e.Source is not TabStrip || _haupt?.Dialog is not (InfoDialog or HilfeDialog)) return;
            Dispatcher.UIThread.Post(() =>
            {
                foreach (var bildlauf in Dialoginhalt.GetVisualDescendants().OfType<ScrollViewer>()) bildlauf.Offset = default;
            }, DispatcherPriority.Loaded);
        });

        // Ein Klick außerhalb des zuletzt verschobenen Feldes beendet dessen Hervorhebung
        AddHandler(PointerPressedEvent, (_, e) =>
        {
            if ((e.Source as StyledElement)?.DataContext is VerschiebbaresFeld { IstVerschoben: true }) return;
            if (_haupt?.Dialog is VorlageBearbeitenDialog dialog) VerschiebbaresFeld.Hervorheben(dialog.Felder, null);
            else if (_haupt?.Inhalt is TresorViewModel { Schublade: { } schublade }) VerschiebbaresFeld.Hervorheben(schublade.Entwuerfe, null);
        }, RoutingStrategies.Tunnel, handledEventsToo: true);

        // Kopieren und Ausschneiden in Textfeldern soll denselben geschützten Weg nehmen wie der Knopf "Kopieren"
        AddHandler(TextBox.CopyingToClipboardEvent, (_, e) => AusTextfeldKopieren(e, ausschneiden: false));
        AddHandler(TextBox.CuttingToClipboardEvent, (_, e) => AusTextfeldKopieren(e, ausschneiden: true));
    }

    /// <summary>Unter dieser Breite passen Verzeichnis und Tresorschublade nicht mehr nebeneinander.</summary>
    private const double SchmalBis = 700, EngBis = 900;

    private void PlatzAnpassen(double breite)
    {
        bool schmal = breite < SchmalBis, eng = breite < EngBis;
        Classes.Set("schmal", schmal);
        Classes.Set("eng", eng);
        Platz.SetEng(this, eng);
        Platz.SetSchmal(this, schmal);
    }

    private async Task BeendenAsync()
    {
        if (TopLevel.GetTopLevel(this) is Window fenster) fenster.Close();
        else if (_haupt is { AnwendungBeenden: { } beenden } haupt && await haupt.DarfBeendetWerdenAsync()) beenden();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        if (TopLevel.GetTopLevel(this) is not { } oben) return;
        oben.BackRequested += ZurueckVerlangt;
        if (oben.InsetsManager is not null) TopLevel.SetAutoSafeAreaPadding(this, true);
        LeistenAnpassen();
    }

    /// <summary>Android: Symbole der Statusleiste passend zur gewählten Erscheinung, nicht zu der des Systems.</summary>
    public void LeistenAnpassen()
    {
        if (TopLevel.GetTopLevel(this)?.InsetsManager is not { } leisten) return;
        bool dunkel = ActualThemeVariant == Avalonia.Styling.ThemeVariant.Dark;
        _haupt?.LeistenAnpassen?.Invoke(dunkel);
        if (this.TryFindResource("Flaeche", ActualThemeVariant, out var farbe) && farbe is ISolidColorBrush pinsel) leisten.SystemBarColor = pinsel.Color;
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        if (TopLevel.GetTopLevel(this) is { } oben) oben.BackRequested -= ZurueckVerlangt;
        base.OnDetachedFromVisualTree(e);
    }

    /// <summary>Zurück-Taste oder -Geste. Unbehandelt legt Android die Anwendung in den Hintergrund.</summary>
    private void ZurueckVerlangt(object? sender, RoutedEventArgs e) => e.Handled = Zurueck();

    internal bool Zurueck()
    {
        if (_haupt is not { Arbeitet: false } haupt) return true;
        if (Hauptmenue.IsOpen)
        {
            Hauptmenue.Close();
            return true;
        }
        if (haupt.Dialog is { } dialog)
        {
            dialog.KreuzCommand.Execute(null);
            return true;
        }
        if (haupt.Inhalt is StartViewModel { IstNeu: true } start)
        {
            start.AbbrechenCommand.Execute(null);
            return true;
        }
        return Inhaltsbereich.GetVisualDescendants().OfType<TresorView>().FirstOrDefault()?.Zurueck() ?? false;
    }

    /// <summary>Verschiebt den Dialog, aber nie über den Rand des Fensters hinaus.</summary>
    private void DialogVerschieben(Vector versatz)
    {
        if (_haupt?.Dialog is not { } dialog) return;
        var ort = Dialogfenster.Bounds;
        var raum = Dialogebene.Bounds.Size;
        versatz = new Vector(Begrenzt(versatz.X, -ort.X, raum.Width - ort.Right), Begrenzt(versatz.Y, -ort.Y, raum.Height - ort.Bottom));
        dialog.Versatz = versatz;
        if (Dialogfenster.RenderTransform is TranslateTransform t && t.X == versatz.X && t.Y == versatz.Y) return;
        Dialogfenster.RenderTransform = new TranslateTransform(versatz.X, versatz.Y);

        static double Begrenzt(double wert, double min, double max) => max < min ? 0 : Math.Clamp(wert, min, max);
    }

    private void VorlagenfeldZeigen(VorlagenFeldEntwurf feld) => Dispatcher.UIThread.Post(() =>
    {
        if (Dialoginhalt.GetVisualDescendants().OfType<TextBox>().FirstOrDefault(t => t.DataContext == feld) is not { } bezeichnung) return;
        bezeichnung.Focus();
        bezeichnung.FindAncestorOfType<Border>()?.BringIntoView();
    }, DispatcherPriority.Loaded);

    private void VorlagenzeileZeigen(VorlagenZeile zeile) => Dispatcher.UIThread.Post(() =>
        Dialoginhalt.GetVisualDescendants().OfType<Border>().FirstOrDefault(b => ReferenceEquals(b.DataContext, zeile) && b.Classes.Contains("vorlagenzeile"))?.BringIntoView(),
        DispatcherPriority.Loaded);

    protected override void OnLoaded(RoutedEventArgs e)
    {
        base.OnLoaded(e);
        if (_haupt is null) return;
        _sperrpruefung.Interval = _haupt.Zeiten.Sperrpruefung;
        _sperrpruefung.Start();
    }

    protected override void OnUnloaded(RoutedEventArgs e)
    {
        _sperrpruefung.Stop();
        base.OnUnloaded(e);
    }

    private async void AusTextfeldKopieren(RoutedEventArgs e, bool ausschneiden)
    {
        e.Handled = true;
        if (_haupt is null || e.Source is not TextBox { SelectedText: { Length: > 0 } text } feld) return;
        if (feld.PasswordChar != '\0' && !feld.RevealPassword) return;
        if (await _haupt.Kopieren.KopierenAsync(text, sensibel: true) && ausschneiden) feld.SelectedText = "";
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (_haupt is not null) _haupt.PropertyChanged -= HauptGeaendert;
        _haupt = DataContext as HauptViewModel;
        if (_haupt is not null) _haupt.PropertyChanged += HauptGeaendert;
        Classes.Set("mobil", _haupt is { IstMobil: true });
        LeistenAnpassen();
    }

    // Fokus erst setzen, wenn die neue Ansicht aufgebaut ist
    private void HauptGeaendert(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(HauptViewModel.Inhalt)) _letzterFokus = null; // hielte sonst den gesperrten Tresor im Speicher
        if (e.PropertyName is not nameof(HauptViewModel.Dialog)) return;
        _griff = null;
        if (_beobachtet is not null) _beobachtet.FeldZeigen -= VorlagenfeldZeigen;
        _beobachtet = _haupt?.Dialog as VorlageBearbeitenDialog;
        if (_beobachtet is not null) _beobachtet.FeldZeigen += VorlagenfeldZeigen;
        if (_liste is not null) _liste.ZeileZeigen -= VorlagenzeileZeigen;
        _liste = _haupt?.Dialog as VorlagenDialog;
        if (_liste is not null) _liste.ZeileZeigen += VorlagenzeileZeigen;
        Dispatcher.UIThread.Post(FokusSetzen, DispatcherPriority.Loaded);
    }

    private void FokusSetzen()
    {
        if (_haupt?.Dialog is null)
        {
            // Zurück dorthin, wo vor dem Dialog gearbeitet wurde, sonst in den Baum
            if (_letzterFokus is { IsEffectivelyVisible: true, IsEffectivelyEnabled: true } && TopLevel.GetTopLevel(_letzterFokus) is not null
                && _letzterFokus.Focus()) return;
            Inhaltsbereich.GetVisualDescendants().OfType<TresorView>().FirstOrDefault()?.BaumFokussieren();
            return;
        }

        if (_haupt.Dialog is GeneratorDialog or ImportDialog)
        {
            Dialoginhalt.GetVisualDescendants().OfType<Button>().FirstOrDefault(b => b.Classes.Contains("accent") && b.IsEffectivelyVisible)?.Focus();
            return;
        }
        if (Dialoginhalt.GetVisualDescendants().OfType<TextBox>().FirstOrDefault(t => t.IsEffectivelyVisible) is { } textfeld)
        {
            textfeld.Focus();
            textfeld.ClearSelection();
            textfeld.CaretIndex = textfeld.Text?.Length ?? 0;
        }
        else if (_haupt.Dialog is UngespeichertDialog)
        {
            Dialoginhalt.GetVisualDescendants().OfType<Button>().FirstOrDefault(b => b.Classes.Contains("accent"))?.Focus();
        }
        else if (Dialoginhalt.GetVisualDescendants().OfType<ListBox>().FirstOrDefault() is { } liste)
        {
            liste.Focus(NavigationMethod.Tab);
        }
        else
        {
            // Bei Rückfragen zuerst "Abbrechen", sonst den einzigen Knopf
            Dialoginhalt.GetVisualDescendants().OfType<Button>()
                .Where(b => b.IsEffectivelyVisible && b.IsEffectivelyEnabled)
                .OrderByDescending(b => b.IsCancel).FirstOrDefault()?.Focus();
        }
    }
}
