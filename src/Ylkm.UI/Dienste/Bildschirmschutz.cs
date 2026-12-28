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
    private bool _aktiv = true;

    public Bildschirmschutz(Plattform plattform, TopLevel fenster)
    {
        _plattform = plattform;
        _fenster = fenster;
        plattform.AufnahmenVerhindern(fenster, true);
        Visual.IsVisibleProperty.Changed.AddClassHandler<PopupRoot>((popup, e) =>
        {
            if (e.GetNewValue<bool>()) plattform.AufnahmenVerhindern(popup, _aktiv);
        });
    }

    public void Setzen(bool aktiv)
    {
        _aktiv = aktiv;
        _plattform.AufnahmenVerhindern(_fenster, aktiv);
    }
}
