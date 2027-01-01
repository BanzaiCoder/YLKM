using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Ylkm.Core.Modell;
using static Ylkm.Core.Sprache;

namespace Ylkm.UI.ViewModels;

public sealed record Zielwahl(Feldziel Ziel, string Name);

/// <summary>Ein ausgefülltes Feld der Tresorschublade und wohin sein Inhalt kommt.</summary>
public sealed partial class WechselZeile : ObservableObject
{
    private readonly VorlageWechselnDialog _dialog;
    private readonly Feldzuordnung _vorschlag;

    public WechselZeile(VorlageWechselnDialog dialog, Feldzuordnung vorschlag, Vorlage neu)
    {
        _dialog = dialog;
        _vorschlag = vorschlag;
        // Sensibles nicht in die Notizen: die sind offen lesbar und werden durchsucht
        Ziele = [.. neu.Felder.Select(f => new Zielwahl(new Feldziel(Zielart.Vorlagenfeld, f), f.Bezeichnung)),
            .. vorschlag.Bisher.Sensibel ? Array.Empty<Zielwahl>() : [new Zielwahl(new Feldziel(Zielart.Notizen), vorschlag.AusNotizen is null ? T("In die Notizen") : T("In den Notizen lassen"))],
            new Zielwahl(new Feldziel(Zielart.EigenesFeld), T("Als eigenes Feld behalten"))];
        Ziel = Ziele.Single(z => z.Ziel == vorschlag.Ziel);
    }

    public Feld Bisher => _vorschlag.Bisher;
    public bool IstAusNotizen => _vorschlag.AusNotizen is not null;
    public string Bezeichnung => string.IsNullOrWhiteSpace(Bisher.Bezeichnung) ? T("(ohne Bezeichnung)") : Bisher.Bezeichnung;
    public string Inhalt => Bisher.Sensibel ? FeldViewModel.Verdeckt : Bisher.Wert.ReplaceLineEndings(" ");
    public IReadOnlyList<Zielwahl> Ziele { get; }

    [ObservableProperty]
    public partial Zielwahl Ziel { get; set; }

    [ObservableProperty]
    public partial string Hinweis { get; private set; } = "";

    /// <summary>Farblich hervorheben: bitte ansehen.</summary>
    [ObservableProperty]
    public partial bool IstZuPruefen { get; private set; }

    /// <summary>Rot: so nicht möglich.</summary>
    [ObservableProperty]
    public partial bool IstDoppelt { get; private set; }

    partial void OnZielChanged(Zielwahl value) => _dialog.HinweiseAktualisieren();

    public void HinweisAktualisieren(bool doppelt)
    {
        bool vorschlag = Ziel.Ziel == _vorschlag.Ziel;
        string? unpassend = Ziel.Ziel.Feld is { } feld ? Feldpruefung.Pruefen(feld.Typ, Bisher.Wert) : null;
        IstDoppelt = doppelt;
        Hinweis = doppelt ? T("Dieses Feld ist mehrfach belegt. Bitte ein anderes wählen.")
            : unpassend is not null ? F($"Inhalt passt vielleicht nicht zum Feldtyp „{Ziel.Ziel.Feld!.Typ.Anzeigename()}“.")
            : !vorschlag ? ""
            : _vorschlag.Uebereinstimmung switch
            {
                Uebereinstimmung.Vermutet when IstAusNotizen => T("Steht bisher in den Notizen. Bitte prüfen, ob es hierher gehört."),
                Uebereinstimmung.Genau => "",
                Uebereinstimmung.Vermutet => T("Andere Bezeichnung. Bitte prüfen, ob es passt."),
                _ => Bisher.Sensibel ? T("Kein passendes Feld. Bleibt als eigenes, verdecktes Feld erhalten.") : T("Kein passendes Feld gefunden."),
            };
        IstZuPruefen = !doppelt && Hinweis.Length > 0;
    }

    public Feldzuordnung AlsZuordnung() => _vorschlag with { Ziel = Ziel.Ziel };
}

/// <summary>Neue Vorlage für eine Tresorschublade wählen und die Zuordnung der Inhalte prüfen.</summary>
public sealed partial class VorlageWechselnDialog : DialogViewModel
{
    public override bool IstSeite => true;
    private readonly IReadOnlyList<Feld> _felder;
    private readonly string _notizen;
    private readonly IReadOnlyList<Notizherkunft>? _herkunft;
    private bool _baut;

    public VorlageWechselnDialog(IReadOnlyList<Vorlage> vorlagen, IReadOnlyList<Feld> felder, string notizen = "",
        IReadOnlyList<Notizherkunft>? herkunft = null) : base(T("Vorlage wechseln"))
    {
        Vorlagen = vorlagen;
        _felder = felder;
        _notizen = notizen;
        _herkunft = herkunft;
        Auswahl = vorlagen[0];
    }

    public override double MaxBreite => 720;
    public override bool HatTitelleiste => true;
    public IReadOnlyList<Vorlage> Vorlagen { get; }
    public ObservableCollection<WechselZeile> Zeilen { get; } = [];

    [ObservableProperty]
    public partial Vorlage? Auswahl { get; set; }

    [ObservableProperty]
    public partial string Zusammenfassung { get; private set; } = "";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(BestaetigenCommand))]
    public partial bool IstMoeglich { get; private set; }

    public bool Bestaetigt { get; private set; }
    public IReadOnlyList<Feldzuordnung> Zuordnungen => [.. Zeilen.Select(z => z.AlsZuordnung())];

    partial void OnAuswahlChanged(Vorlage? value)
    {
        if (value is null) return;
        _baut = true;
        Zeilen.Clear();
        foreach (var vorschlag in Vorlagenwechsel.Vorschlagen(_felder, value, _notizen, _herkunft)) Zeilen.Add(new WechselZeile(this, vorschlag, value));
        _baut = false;
        HinweiseAktualisieren();
    }

    public void HinweiseAktualisieren()
    {
        if (_baut) return;
        foreach (var zeile in Zeilen)
            zeile.HinweisAktualisieren(zeile.Ziel.Ziel.Feld is { } feld && Zeilen.Count(z => z.Ziel.Ziel.Feld?.Id == feld.Id) > 1);
        IstMoeglich = !Zeilen.Any(z => z.IstDoppelt);

        int pruefen = Zeilen.Count(z => z.IstZuPruefen || z.IstDoppelt);
        Zusammenfassung = Zeilen.Count == 0 ? T("Es sind noch keine Inhalte eingetragen, die zugeordnet werden müssten.")
            : pruefen == 0 ? T("Alle Inhalte sind zugeordnet.")
            : pruefen == 1 ? T("1 Inhalt solltest du prüfen. Er ist farbig markiert.")
            : F($"{pruefen} Inhalte solltest du prüfen. Sie sind farbig markiert.");
    }

    [RelayCommand(CanExecute = nameof(IstMoeglich))]
    private void Bestaetigen()
    {
        Bestaetigt = true;
        Schliessen();
    }
}
