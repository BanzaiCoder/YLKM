using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Ylkm.UI.ViewModels;

/// <summary>Nimmt ein mit der Maus gezogenes Feld an.</summary>
public interface IFeldsortierung
{
    /// <param name="stelle">Vor diesem Eintrag der bisherigen Reihenfolge, die Anzahl der Einträge für ans Ende.</param>
    void FeldAblegen(VerschiebbaresFeld feld, int stelle);
}

/// <summary>Zeile zum Sortieren, mit Pfeilen oder mit der Maus. Das zuletzt verschobene Feld ist hervorgehoben, bis woanders hingeklickt wird.</summary>
public abstract partial class VerschiebbaresFeld : ObservableObject
{
    private const int MitMaus = 2;

    /// <summary>-1: zuletzt nach oben, 1: nach unten, 2: mit der Maus, 0: nicht hervorgehoben.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IstVerschoben), nameof(ZuletztHoch), nameof(ZuletztRunter))]
    public partial int Verschiebung { get; private set; }

    public bool IstVerschoben => Verschiebung != 0;
    public bool ZuletztHoch => Verschiebung == -1;
    public bool ZuletztRunter => Verschiebung == 1;

    /// <summary>Hängt gerade an der Maus.</summary>
    [ObservableProperty]
    public partial bool IstGezogen { get; set; }

    /// <summary>Macht beim Ziehen Platz für die Einfügestelle: -1 nach oben, 1 nach unten.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(WeichtHoch), nameof(WeichtRunter))]
    public partial int Ausweichen { get; set; }

    public bool WeichtHoch => Ausweichen < 0;
    public bool WeichtRunter => Ausweichen > 0;

    [ObservableProperty]
    public partial bool ZielDavor { get; set; }

    [ObservableProperty]
    public partial bool ZielDanach { get; set; }

    /// <summary>Hebt genau dieses Feld der Liste hervor.</summary>
    public static void Hervorheben(IEnumerable<VerschiebbaresFeld> alle, VerschiebbaresFeld? feld, int richtung = 0)
    {
        foreach (var f in alle) f.Verschiebung = f == feld ? richtung : 0;
    }

    protected internal static void Ablegen<T>(ObservableCollection<T> liste, VerschiebbaresFeld feld, int stelle) where T : VerschiebbaresFeld
    {
        if (feld is not T eintrag || liste.IndexOf(eintrag) is not (var von and >= 0)) return;
        int nach = Math.Clamp(stelle > von ? stelle - 1 : stelle, 0, liste.Count - 1);
        if (nach == von) return;
        liste.Move(von, nach);
        Hervorheben(liste, feld, MitMaus);
    }
}
