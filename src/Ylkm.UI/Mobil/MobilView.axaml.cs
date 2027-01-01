using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Ylkm.UI.ViewModels;
using Ylkm.UI.Views;

namespace Ylkm.UI.Mobil;

/// <summary>Rahmen der Android-Oberfläche: Navigation, Seiten, Rückfragen und Funktionen vom unteren Rand.</summary>
public sealed partial class MobilView : UserControl
{
    // Grenzen von Material Design 3 („Window Size Classes“)
    private const double SchmalBis = 600, ZweispaltigAb = 840, FlachBis = 480;

    private readonly DispatcherTimer _sperrpruefung = new();
    private MobilViewModel? _mobil;

    public MobilView()
    {
        InitializeComponent();
        ActualThemeVariantChanged += (_, _) => LeistenAnpassen();
        // Seit Android 15 liegt die Bildschirmtastatur über der Anwendung, davor verkleinert Android das Fenster selbst
        if (OperatingSystem.IsAndroidVersionAtLeast(35)) Tastatur.IstAktiv = true;
        Nutzflaeche.SizeChanged += (_, e) =>
        {
            Anordnen(e.NewSize);
            // Das Feld, in das gerade getippt wird, soll über der Tastatur stehen
            if (e.NewSize.Height < e.PreviousSize.Height)
                Dispatcher.UIThread.Post(() => (TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement() as TextBox)?.BringIntoView(), DispatcherPriority.Loaded);
        };
        _sperrpruefung.Tick += (_, _) => _mobil?.Haupt.UntaetigkeitPruefen();

        // Jede Eingabe zählt als Tätigkeit, auch wenn ein Bedienelement sie schon verarbeitet hat
        AddHandler(PointerMovedEvent, (_, _) => _mobil?.Haupt.EingabeMelden(), RoutingStrategies.Tunnel, handledEventsToo: true);
        AddHandler(PointerPressedEvent, (_, _) => _mobil?.Haupt.EingabeMelden(), RoutingStrategies.Tunnel, handledEventsToo: true);
        AddHandler(KeyDownEvent, (_, _) => _mobil?.Haupt.EingabeMelden(), RoutingStrategies.Tunnel, handledEventsToo: true);
        AddHandler(TextInputEvent, (_, _) => _mobil?.Haupt.EingabeMelden(), RoutingStrategies.Tunnel, handledEventsToo: true);
        // Eine angeschlossene Tastatur
        AddHandler(KeyDownEvent, (_, e) => { if (e is { Key: Key.Escape, Handled: false }) e.Handled = Zurueck(); });

        // Kopieren und Ausschneiden in Textfeldern soll denselben geschützten Weg nehmen wie das Symbol zum Kopieren
        AddHandler(TextBox.CopyingToClipboardEvent, (_, e) => AusTextfeldKopieren(e, ausschneiden: false));
        AddHandler(TextBox.CuttingToClipboardEvent, (_, e) => AusTextfeldKopieren(e, ausschneiden: true));
    }

    // ---- Anordnung nach Fenstergröße ----

    private double _groessteHoehe;
    private double _breite;

    private void Anordnen(Size platz)
    {
        if (platz.Width != _breite) (_breite, _groessteHoehe) = (platz.Width, 0); // gedreht
        _groessteHoehe = Math.Max(_groessteHoehe, platz.Height);
        bool schmal = platz.Width < SchmalBis;
        // Die Höhe ohne Tastatur zählt, sonst spränge die Anordnung beim Tippen um
        bool zwei = platz.Width >= ZweispaltigAb && _groessteHoehe >= FlachBis;
        Classes.Set("schmal", schmal);
        Classes.Set("flach", _groessteHoehe < FlachBis);
        Classes.Set("tastatur", platz.Height < _groessteHoehe - 120);
        Platz.SetSchmal(this, schmal);
        Platz.SetEng(this, platz.Width < 900);
        if (_mobil is not null) _mobil.IstZweispaltig = zwei;
        Tresorbereich.ColumnDefinitions = zwei ? ColumnDefinitions.Parse(platz.Width >= 1100 ? "380,Auto,*" : "320,Auto,*") : ColumnDefinitions.Parse("*");
        Grid.SetColumn(Trennung, zwei ? 1 : 0);
        Grid.SetColumn(Detail, zwei ? 2 : 0);
    }

    // ---- Android ----

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        if (TopLevel.GetTopLevel(this) is not { } oben) return;
        oben.BackRequested += ZurueckVerlangt;
        if (oben.InsetsManager is not null) TopLevel.SetAutoSafeAreaPadding(this, true);
        LeistenAnpassen();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        if (TopLevel.GetTopLevel(this) is { } oben) oben.BackRequested -= ZurueckVerlangt;
        base.OnDetachedFromVisualTree(e);
    }

    /// <summary>Unbehandelt legt Android die Anwendung in den Hintergrund.</summary>
    private void ZurueckVerlangt(object? sender, RoutedEventArgs e) => e.Handled = Zurueck();

    internal bool Zurueck()
    {
        // Zuerst eine offene Auswahlliste
        if (this.GetVisualDescendants().OfType<ComboBox>().FirstOrDefault(c => c.IsDropDownOpen) is { } liste)
        {
            liste.IsDropDownOpen = false;
            return true;
        }
        return _mobil?.Zurueck() ?? false;
    }

    /// <summary>Symbole der Statusleiste passend zur gewählten Erscheinung, nicht zu der des Systems.</summary>
    public void LeistenAnpassen()
    {
        Tastatur.Pruefen();
        if (TopLevel.GetTopLevel(this)?.InsetsManager is not { } leisten) return;
        _mobil?.Haupt.LeistenAnpassen?.Invoke(ActualThemeVariant == ThemeVariant.Dark);
        if (this.TryFindResource("Grund", ActualThemeVariant, out var farbe) && farbe is ISolidColorBrush pinsel) leisten.SystemBarColor = pinsel.Color;
    }

    protected override void OnLoaded(RoutedEventArgs e)
    {
        base.OnLoaded(e);
        if (_mobil is null) return;
        _sperrpruefung.Interval = _mobil.Haupt.Zeiten.Sperrpruefung;
        _sperrpruefung.Start();
    }

    protected override void OnUnloaded(RoutedEventArgs e)
    {
        _sperrpruefung.Stop();
        base.OnUnloaded(e);
    }

    // ---- Zustand ----

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (_mobil is not null)
        {
            _mobil.Haupt.PropertyChanged -= HauptGeaendert;
            _mobil.PropertyChanged -= MobilGeaendert;
        }
        _mobil = DataContext as MobilViewModel;
        if (_mobil is null) return;
        _mobil.Haupt.PropertyChanged += HauptGeaendert;
        _mobil.PropertyChanged += MobilGeaendert;
        if (Nutzflaeche.Bounds.Width > 0) Anordnen(Nutzflaeche.Bounds.Size);
        LeistenAnpassen();
    }

    private void HauptGeaendert(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(HauptViewModel.Dialog)) Dispatcher.UIThread.Post(DialogFokussieren, DispatcherPriority.Loaded);
    }

    private void MobilGeaendert(object? sender, PropertyChangedEventArgs e)
    {
        // Ein neues oder beanstandetes Feld: gleich den Titel eintippen
        if (e.PropertyName == nameof(MobilViewModel.Blatt) && _mobil?.Blatt is Feldblatt { Feld.OhneBezeichnung: true })
            Dispatcher.UIThread.Post(() => Blattinhalt.GetVisualDescendants().OfType<TextBox>().FirstOrDefault()?.Focus(), DispatcherPriority.Loaded);
    }

    /// <summary>Nur kurze Rückfragen mit Eingabe öffnen gleich die Tastatur, auf den Seiten würde sie zu viel verdecken.</summary>
    private void DialogFokussieren()
    {
        if (_mobil?.Haupt.Kleindialog is null || Dialoginhalt.GetVisualDescendants().OfType<TextBox>().FirstOrDefault(t => t.IsEffectivelyVisible) is not { } feld) return;
        feld.Focus();
        feld.CaretIndex = feld.Text?.Length ?? 0;
    }

    private async void AusTextfeldKopieren(RoutedEventArgs e, bool ausschneiden)
    {
        e.Handled = true;
        if (_mobil is null || e.Source is not TextBox { SelectedText: { Length: > 0 } text } feld) return;
        if (feld.PasswordChar != '\0' && !feld.RevealPassword) return;
        if (await _mobil.Haupt.Kopieren.KopierenAsync(text, sensibel: true) && ausschneiden) feld.SelectedText = "";
    }
}
