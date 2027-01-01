using Avalonia;
using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Ylkm.UI.ViewModels;
using static Ylkm.Core.Sprache;

namespace Ylkm.UI.Views;

public sealed partial class SchubladeView : UserControl
{
    private SchubladeViewModel? _schublade;

    public SchubladeView()
    {
        InitializeComponent();
        Entwurfsliste.AddHandler(LostFocusEvent, (_, e) =>
        {
            if (e.Source is TextBox { DataContext: FeldEntwurf entwurf }) entwurf.Verlassen();
        }, RoutingStrategies.Bubble, handledEventsToo: true);
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (_schublade is not null)
        {
            _schublade.PropertyChanged -= Geaendert;
            _schublade.FeldZeigen -= FeldZeigen;
            _schublade.InhaltZeigen -= InhaltZeigen;
            _schublade.NameZeigen -= NameZeigen;
        }
        _schublade = DataContext as SchubladeViewModel;
        if (_schublade is null) return;
        _schublade.PropertyChanged += Geaendert;
        _schublade.FeldZeigen += FeldZeigen;
        _schublade.InhaltZeigen += InhaltZeigen;
        _schublade.NameZeigen += NameZeigen;
    }

    private void Geaendert(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SchubladeViewModel.IstBearbeitung))
            Dispatcher.UIThread.Post(() =>
            {
                // Beim Bearbeiten gleich in den ersten Inhalt, sonst zurück in die Ansicht (für die Tastenkürzel)
                if (_schublade is { IstBearbeitung: true }) (Textfelder().Skip(1).FirstOrDefault() ?? NameFeld).Focus();
                else if (_schublade is not null) Focus();
            }, DispatcherPriority.Loaded);
    }

    private void FeldZeigen(FeldEntwurf entwurf) => Dispatcher.UIThread.Post(() =>
    {
        if (Textfelder().FirstOrDefault(t => t.DataContext == entwurf) is not { } bezeichnung) return;
        bezeichnung.Focus();
        bezeichnung.FindAncestorOfType<Border>()?.BringIntoView(); // die ganze Karte, nicht nur die erste Zeile
    }, DispatcherPriority.Loaded);

    private void InhaltZeigen(FeldEntwurf entwurf) => Dispatcher.UIThread.Post(() =>
        Textfelder().Where(t => t.DataContext == entwurf).ElementAtOrDefault(1)?.Focus(), DispatcherPriority.Loaded);

    /// <summary>Steht der Mauszeiger auf dem Verzeichnis im Titel?</summary>
    private bool IstAufVerzeichnis(Point ort) =>
        _schublade is { Verzeichnisname.Length: > 0 } s && AuswahlName.TextLayout.HitTestPoint(ort) is { IsInside: true } treffer
        && treffer.TextPosition < s.Verzeichnisname.Length;

    private void TitelDoppelt(object? sender, TappedEventArgs e)
    {
        if (!IstAufVerzeichnis(e.GetPosition(AuswahlName))) return;
        e.Handled = true;
        _schublade!.VerzeichnisZeigen();
    }

    private void UeberTitel(object? sender, PointerEventArgs e)
    {
        bool drauf = IstAufVerzeichnis(e.GetPosition(AuswahlName));
        AuswahlName.Cursor = drauf ? new Cursor(StandardCursorType.Hand) : null;
        ToolTip.SetTip(AuswahlName, drauf ? T("Doppelklick zeigt den Inhalt dieses Verzeichnisses") : null);
    }

    private void NameZeigen() => Dispatcher.UIThread.Post(() => NameFeld.Focus(), DispatcherPriority.Loaded);

    /// <summary>Je Feld zwei: Bezeichnung und Inhalt. Die Typauswahl enthält intern ein weiteres, das nicht zählt.</summary>
    private IEnumerable<TextBox> Textfelder() =>
        Entwurfsliste.GetVisualDescendants().OfType<TextBox>().Where(t => t.FindAncestorOfType<ComboBox>() is null);
}
