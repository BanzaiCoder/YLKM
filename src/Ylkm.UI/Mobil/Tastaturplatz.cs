using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Platform;
using Avalonia.Threading;

namespace Ylkm.UI.Mobil;

/// <summary>
/// Hält den Platz der Bildschirmtastatur frei. Der <c>InputPaneAwareDecorator</c> von Avalonia erfährt von der Tastatur nur über
/// deren Animation. Verschwindet sie ohne, etwa hinter dem Dialog für den Fingerabdruck oder bei ausgeschaltetem Bildschirm,
/// bliebe die Lücke stehen. Hier zählt deshalb bei jeder Meldung zu den Bildschirmrändern der tatsächliche Stand.
/// </summary>
public sealed class Tastaturplatz : Decorator
{
    private IInputPane? _tastatur;
    private IInsetsManager? _raender;

    /// <summary>Nur nötig, wo Android das Fenster nicht selbst verkleinert.</summary>
    public bool IstAktiv { get; set; }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        var oben = TopLevel.GetTopLevel(this);
        (_tastatur, _raender) = (oben?.InputPane, oben?.InsetsManager);
        if (_tastatur is not null) _tastatur.StateChanged += Gemeldet;
        if (_raender is not null) _raender.SafeAreaChanged += Gemeldet;
        Pruefen();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        if (_tastatur is not null) _tastatur.StateChanged -= Gemeldet;
        if (_raender is not null) _raender.SafeAreaChanged -= Gemeldet;
        (_tastatur, _raender) = (null, null);
        base.OnDetachedFromVisualTree(e);
    }

    private void Gemeldet(object? sender, EventArgs e)
    {
        Pruefen();
        // Der Stand kann der Meldung um einen Durchlauf folgen
        Dispatcher.UIThread.Post(Pruefen, DispatcherPriority.Background);
    }

    public void Pruefen()
    {
        // Ohne den Anteil der Navigationstasten, den schon die Ansicht freihält
        double hoehe = IstAktiv && _tastatur is not null ? Math.Max(0, _tastatur.OccludedRect.Height) : 0;
        if (Math.Abs(Padding.Bottom - hoehe) > 0.5) Padding = new Thickness(0, 0, 0, hoehe);
    }
}
