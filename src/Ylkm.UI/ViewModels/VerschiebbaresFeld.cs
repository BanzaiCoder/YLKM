using CommunityToolkit.Mvvm.ComponentModel;

namespace Ylkm.UI.ViewModels;

/// <summary>Zeile mit Pfeilen zum Sortieren. Das zuletzt verschobene Feld ist hervorgehoben, bis woanders hingeklickt wird.</summary>
public abstract partial class VerschiebbaresFeld : ObservableObject
{
    /// <summary>-1: zuletzt nach oben, 1: nach unten, 0: nicht hervorgehoben.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IstVerschoben), nameof(ZuletztHoch), nameof(ZuletztRunter))]
    public partial int Verschiebung { get; private set; }

    public bool IstVerschoben => Verschiebung != 0;
    public bool ZuletztHoch => Verschiebung < 0;
    public bool ZuletztRunter => Verschiebung > 0;

    /// <summary>Hebt genau dieses Feld der Liste hervor.</summary>
    public static void Hervorheben(IEnumerable<VerschiebbaresFeld> alle, VerschiebbaresFeld? feld, int richtung = 0)
    {
        foreach (var f in alle) f.Verschiebung = f == feld ? richtung : 0;
    }
}
