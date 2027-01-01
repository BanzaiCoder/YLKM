using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;

namespace Ylkm.UI.Dienste;

/// <summary>
/// Hält Bildschirmfotos und -aufnahmen von allen Fenstern der Anwendung fern. Menüs, Auswahllisten und
/// Kurzhinweise sind für Windows eigene Fenster und werden geschützt, bevor sie erscheinen.
/// </summary>
public sealed class Bildschirmschutz
{
    private readonly Plattform _plattform;
    private readonly TopLevel _fenster;
    private readonly HashSet<PopupRoot> _offen = [];
    private readonly IDisposable _beobachtung;
    private bool _aktiv = true;

    public Bildschirmschutz(Plattform plattform, TopLevel fenster)
    {
        _plattform = plattform;
        _fenster = fenster;
        plattform.AufnahmenVerhindern(fenster, true);
        // Falls das Fenster gerade noch keine Kennung hatte
        fenster.Opened += (_, _) => _plattform.AufnahmenVerhindern(_fenster, _aktiv);
        fenster.Closed += (_, _) => _beobachtung?.Dispose();
        _beobachtung = Visual.IsVisibleProperty.Changed.AddClassHandler<PopupRoot>((popup, e) =>
        {
            if (e.GetNewValue<bool>())
            {
                _offen.Add(popup);
                _plattform.AufnahmenVerhindern(popup, _aktiv);
            }
            else _offen.Remove(popup);
        });
    }

    public void Setzen(bool aktiv)
    {
        _aktiv = aktiv;
        _plattform.AufnahmenVerhindern(_fenster, aktiv);
        foreach (var popup in _offen) _plattform.AufnahmenVerhindern(popup, aktiv);
    }
}
