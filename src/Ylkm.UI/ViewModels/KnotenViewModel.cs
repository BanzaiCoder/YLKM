using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Ylkm.Core.Modell;
using static Ylkm.Core.Sprache;

namespace Ylkm.UI.ViewModels;

public enum Ablage { Hinein, Davor, Danach }

/// <summary>Zeile im Tresorschubladenverzeichnis.</summary>
public sealed partial class KnotenViewModel(Guid id, bool istVerzeichnis) : ObservableObject
{
    public Guid Id => id;
    public bool IstVerzeichnis => istVerzeichnis;
    public string Art => istVerzeichnis ? T("Verzeichnis") : T("Tresorschublade");

    /// <summary>Das gedachte Verzeichnis „Favoriten“. Es steht nicht im Tresor, gespeichert ist nur das Merkmal je Tresorschublade.</summary>
    public bool IstFavoritenliste { get; private init; }

    /// <summary>Verweis in den Favoriten. Die Kennung ist die der echten Tresorschublade.</summary>
    public bool IstVerweis { get; private init; }

    /// <summary>Lässt sich nicht markieren, löschen oder in andere Verzeichnisse verschieben.</summary>
    public bool IstVirtuell => IstFavoritenliste || IstVerweis;

    public static KnotenViewModel NeueFavoritenliste() => new(Guid.NewGuid(), true) { Name = T("Favoriten"), IstFavoritenliste = true, IstAufgeklappt = true };

    /// <summary>null auf der obersten Ebene.</summary>
    public KnotenViewModel? Eltern { get; private set; }

    public ObservableCollection<KnotenViewModel> Kinder { get; } = [];

    [ObservableProperty]
    public partial string Name { get; private set; } = "";

    /// <summary>Nur für die Favoritenliste, nach einem Wechsel der Anzeigesprache.</summary>
    public void NameAnwenden() => Name = T("Favoriten");

    [ObservableProperty]
    public partial bool IstAufgeklappt { get; set; }

    /// <summary>
    /// Linie über dieser Zeile: vor jedem Verzeichnis der obersten Ebene und überall dort, wo nach Verzeichnissen
    /// Tresorschubladen folgen, die nicht mehr zum letzten Verzeichnis gehören.
    /// </summary>
    [ObservableProperty]
    public partial bool HatTrennlinie { get; private set; }

    /// <summary>Linien der obersten Ebene sind kräftiger.</summary>
    [ObservableProperty]
    public partial bool IstHauptebene { get; private set; }

    /// <summary>Neben Unterverzeichnissen: steht so weit links wie das eigene Verzeichnis, nicht wie dessen Unterverzeichnisse.</summary>
    [ObservableProperty]
    public partial bool IstAusgerueckt { get; private set; }

    /// <summary>Teil einer Mehrfachauswahl.</summary>
    [ObservableProperty]
    public partial bool IstMarkiert { get; set; }

    /// <summary>Markierung während des Ziehens, sonst null.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ZielHinein), nameof(ZielDavor), nameof(ZielDanach))]
    public partial Ablage? Ziel { get; set; }

    /// <summary>Mobil: Ihr Inhalt steht gerade daneben.</summary>
    [ObservableProperty]
    public partial bool IstGeoeffnet { get; set; }

    /// <summary>Mobil: „2 Verzeichnisse, 5 Schubladen“, nur die erste Ebene.</summary>
    public string Inhaltsangabe
    {
        get
        {
            int verzeichnisse = Kinder.Count(k => k.IstVerzeichnis), schubladen = Kinder.Count - verzeichnisse;
            string v = verzeichnisse switch { 0 => "", 1 => T("1 Verzeichnis"), _ => F($"{verzeichnisse} Verzeichnisse") };
            string s = schubladen switch { 0 => "", 1 => T("1 Schublade"), _ => F($"{schubladen} Schubladen") };
            return v.Length + s.Length == 0 ? T("Leer") : v.Length > 0 && s.Length > 0 ? $"{v}, {s}" : v + s;
        }
    }

    /// <summary>Macht beim Ziehen Platz für die Einfügestelle: -1 nach oben, 1 nach unten.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(WeichtHoch), nameof(WeichtRunter))]
    public partial int Ausweichen { get; set; }

    public bool WeichtHoch => Ausweichen < 0;
    public bool WeichtRunter => Ausweichen > 0;

    /// <summary>Hängt gerade an der Maus oder am Finger.</summary>
    [ObservableProperty]
    public partial bool IstGezogen { get; set; }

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
    /// <param name="zuerst">Steht vor allem anderen, für die Favoriten.</param>
    public static void Abgleichen(ObservableCollection<KnotenViewModel> liste, Verzeichnis quelle,
        KnotenViewModel? eltern, Dictionary<Guid, KnotenViewModel> bekannt, KnotenViewModel? zuerst = null)
    {
        var soll = new List<KnotenViewModel>();
        if (zuerst is not null) soll.Add(zuerst);
        foreach (var v in quelle.Unterverzeichnisse)
        {
            var knoten = Holen(v.Id, v.Name, true);
            soll.Add(knoten);
            Abgleichen(knoten.Kinder, v, knoten, bekannt);
            knoten.OnPropertyChanged(nameof(Inhaltsangabe));
        }
        foreach (var s in quelle.Schubladen) soll.Add(Holen(s.Id, s.Name, false));

        for (int i = 0; i < soll.Count; i++)
        {
            soll[i].HatTrennlinie = i > 0 && soll[i - 1].IstVerzeichnis && (eltern is null || !soll[i].IstVerzeichnis);
            soll[i].IstHauptebene = eltern is null;
            soll[i].IstAusgerueckt = eltern is not null && !soll[i].IstVerzeichnis && quelle.Unterverzeichnisse.Count > 0;
        }
        Angleichen(liste, soll);

        KnotenViewModel Holen(Guid kennung, string name, bool verzeichnis)
        {
            if (!bekannt.TryGetValue(kennung, out var knoten))
                bekannt[kennung] = knoten = new KnotenViewModel(kennung, verzeichnis);
            knoten.Name = name;
            knoten.Eltern = eltern;
            return knoten;
        }
    }

    /// <summary>Bringt die Verweise einer Favoritenliste auf den Stand des Tresors.</summary>
    public void FavoritenAbgleichen(IEnumerable<Tresorschublade> favoriten) => Angleichen(Kinder, [.. favoriten.Select(s =>
    {
        var knoten = Kinder.FirstOrDefault(k => k.Id == s.Id) ?? new KnotenViewModel(s.Id, false) { IstVerweis = true, Eltern = this };
        knoten.Name = s.Name;
        return knoten;
    })]);

    private static void Angleichen(ObservableCollection<KnotenViewModel> liste, List<KnotenViewModel> soll)
    {
        for (int i = liste.Count - 1; i >= 0; i--)
            if (!soll.Contains(liste[i])) liste.RemoveAt(i);
        for (int i = 0; i < soll.Count; i++)
        {
            int ist = liste.IndexOf(soll[i]);
            if (ist < 0) liste.Insert(i, soll[i]);
            else if (ist != i) liste.Move(ist, i);
        }
    }
}
