using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Ylkm.Core.Modell;

namespace Ylkm.UI.ViewModels;

public enum Ablage { Hinein, Davor, Danach }

/// <summary>Zeile im Tresorschubladenverzeichnis.</summary>
public sealed partial class KnotenViewModel(Guid id, bool istVerzeichnis) : ObservableObject
{
    public Guid Id => id;
    public bool IstVerzeichnis => istVerzeichnis;
    public string Art => istVerzeichnis ? "Verzeichnis" : "Tresorschublade";

    /// <summary>null auf der obersten Ebene.</summary>
    public KnotenViewModel? Eltern { get; private set; }

    public ObservableCollection<KnotenViewModel> Kinder { get; } = [];

    [ObservableProperty]
    public partial string Name { get; private set; } = "";

    [ObservableProperty]
    public partial bool IstAufgeklappt { get; set; }

    /// <summary>Teil einer Mehrfachauswahl, nur bei Tresorschubladen.</summary>
    [ObservableProperty]
    public partial bool IstMarkiert { get; set; }

    /// <summary>Markierung während des Ziehens, sonst null.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ZielHinein), nameof(ZielDavor), nameof(ZielDanach))]
    public partial Ablage? Ziel { get; set; }

    public bool ZielHinein => Ziel == Ablage.Hinein;
    public bool ZielDavor => Ziel == Ablage.Davor;
    public bool ZielDanach => Ziel == Ablage.Danach;

    public bool LiegtIn(KnotenViewModel verzeichnis)
    {
        for (var k = Eltern; k is not null; k = k.Eltern)
            if (k == verzeichnis) return true;
        return false;
    }

    public void ElternAufklappen()
    {
        for (var k = Eltern; k is not null; k = k.Eltern) k.IstAufgeklappt = true;
    }

    /// <summary>
    /// Bringt die Liste auf den Stand des Verzeichnisses. Vorhandene Knoten bleiben bestehen,
    /// damit Auswahl, Aufklappzustand und Bildlauf erhalten bleiben.
    /// </summary>
    public static void Abgleichen(ObservableCollection<KnotenViewModel> liste, Verzeichnis quelle,
        KnotenViewModel? eltern, Dictionary<Guid, KnotenViewModel> bekannt)
    {
        var soll = new List<KnotenViewModel>();
        foreach (var v in quelle.Unterverzeichnisse)
        {
            var knoten = Holen(v.Id, v.Name, true);
            soll.Add(knoten);
            Abgleichen(knoten.Kinder, v, knoten, bekannt);
        }
        foreach (var s in quelle.Schubladen) soll.Add(Holen(s.Id, s.Name, false));

        for (int i = liste.Count - 1; i >= 0; i--)
            if (!soll.Contains(liste[i])) liste.RemoveAt(i);
        for (int i = 0; i < soll.Count; i++)
        {
            int ist = liste.IndexOf(soll[i]);
            if (ist < 0) liste.Insert(i, soll[i]);
            else if (ist != i) liste.Move(ist, i);
        }

        KnotenViewModel Holen(Guid kennung, string name, bool verzeichnis)
        {
            if (!bekannt.TryGetValue(kennung, out var knoten))
                bekannt[kennung] = knoten = new KnotenViewModel(kennung, verzeichnis);
            knoten.Name = name;
            knoten.Eltern = eltern;
            return knoten;
        }
    }
}
