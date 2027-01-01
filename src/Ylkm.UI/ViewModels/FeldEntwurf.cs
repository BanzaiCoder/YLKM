using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Ylkm.Core.Modell;
using static Ylkm.Core.Sprache;

namespace Ylkm.UI.ViewModels;

public sealed record FeldtypWahl(Feldtyp Typ)
{
    public static IReadOnlyList<FeldtypWahl> Alle { get; } = [.. Enum.GetValues<Feldtyp>().Select(t => new FeldtypWahl(t))];
    public string Name => Typ.Anzeigename();
}

/// <summary>Ein Feld im Bearbeitungsmodus. Der Tresor ändert sich erst beim Speichern.</summary>
public sealed partial class FeldEntwurf(Feld feld, SchubladeViewModel schublade) : VerschiebbaresFeld
{
    public IReadOnlyList<FeldtypWahl> Typen => FeldtypWahl.Alle;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Vorlagenhinweis))]
    public partial string Bezeichnung { get; set; } = feld.Bezeichnung;

    /// <summary>Beim Speichern ohne Bezeichnung angetroffen. Wird rot umrandet, bis eine eingetragen ist.</summary>
    [ObservableProperty]
    public partial bool IstBeanstandet { get; set; }

    public bool OhneBezeichnung => string.IsNullOrWhiteSpace(Bezeichnung);
    public bool OhneInhalt => string.IsNullOrWhiteSpace(Wert);

    partial void OnBezeichnungChanged(string value)
    {
        if (!OhneBezeichnung) IstBeanstandet = false;
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Hinweis), nameof(IstMehrzeilig), nameof(KannErzeugen), nameof(Vorlagenhinweis))]
    public partial FeldtypWahl Typ { get; set; } = new(feld.Typ);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Hinweis))]
    public partial string Wert { get; set; } = feld.Wert;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Zeichen))]
    public partial bool Sensibel { get; set; } = feld.Sensibel;

    /// <summary>Sensiblen Wert während der Eingabe im Klartext zeigen.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Zeichen))]
    public partial bool IstSichtbar { get; set; }

    public char Zeichen => Sensibel && !IstSichtbar ? '•' : '\0';
    public bool IstMehrzeilig => Typ.Typ == Feldtyp.TextMehrzeilig;
    public bool KannErzeugen => Typ.Typ is Feldtyp.Passwort or Feldtyp.Pin;
    public string? Hinweis => Feldpruefung.Pruefen(Typ.Typ, Wert);

    /// <summary>Erscheint, sobald Titel oder Typ eines Feldes aus einer Vorlage geändert sind.</summary>
    public string? Vorlagenhinweis => feld.VorlagenFeldId is null || (Bezeichnung == feld.Bezeichnung && Typ.Typ == feld.Typ) ? null
        : F($"Titel und Typ dieses Feldes stammen aus {(schublade.Vorlagenname is { } name ? F($"der Vorlage „{name}“") : T("einer Vorlage"))}. ")
            + T("Eine Änderung an dieser Stelle kann bei einem Vorlagenwechsel zu Anomalien führen. Für alle Tresorschubladen änderst du beides unter ") + schublade.Vorlagenweg + ".";

    /// <summary>Datum nach dem Verlassen des Feldes weiterhin nicht eindeutig. Der Inhalt wird rot umrandet.</summary>
    [ObservableProperty]
    public partial bool IstDatumUnklar { get; private set; }

    /// <summary>Unklares Datum, das neu ist oder geändert wurde.</summary>
    public bool HatNeuesUnklaresDatum => IstDatumUnklar && (Wert != feld.Wert || Typ.Typ != feld.Typ);

    partial void OnWertChanged(string value)
    {
        if (IstDatumUnklar) DatumPruefen();
    }

    private void DatumPruefen() => IstDatumUnklar = Typ.Typ == Feldtyp.Datum && Hinweis is not null;

    // Nur einschalten: Ein bewusst als sensibel markiertes Feld wird durch einen Typwechsel nie wieder offen.
    partial void OnTypChanged(FeldtypWahl value)
    {
        if (value.Typ.IstStandardmaessigSensibel()) Sensibel = true;
        if (IstDatumUnklar) DatumPruefen();
    }

    [RelayCommand]
    private void SichtbarkeitUmschalten() => IstSichtbar = !IstSichtbar;

    [RelayCommand]
    private Task Erzeugen() => schublade.ErzeugenAsync(this);

    [RelayCommand]
    private void NachOben() => schublade.EntwurfVerschieben(this, -1);

    [RelayCommand]
    private void NachUnten() => schublade.EntwurfVerschieben(this, 1);

    [RelayCommand]
    private void Entfernen() => schublade.Entwuerfe.Remove(this);

    /// <summary>Beim Verlassen des Feldes. Wer nur hindurchgeht, ändert nichts, „Abbrechen“ fragt dann auch nicht nach.</summary>
    public void Verlassen()
    {
        if (Wert != feld.Wert || Typ.Typ != feld.Typ) WertVereinheitlichen();
    }

    /// <summary>„domain.de“ wird zu „https://domain.de“, „110226“ zu „11.02.2026“, IBANs bekommen Viererblöcke.</summary>
    public void WertVereinheitlichen()
    {
        Wert = Feldpruefung.Vereinheitlichen(Typ.Typ, Wert);
        DatumPruefen();
    }

    /// <summary>Beim Verlassen des Bearbeitungsmodus, damit auch die Eingabefelder den Inhalt loslassen.</summary>
    public void Bereinigen()
    {
        IstSichtbar = false;
        Wert = "";
    }

    public Feld AlsFeld() => new() { Id = feld.Id, Bezeichnung = Bezeichnung, Typ = Typ.Typ, Sensibel = Sensibel, Wert = Wert, VorlagenFeldId = feld.VorlagenFeldId };

    public bool Entspricht(Feld anderes) =>
        (anderes.Id, anderes.Bezeichnung, anderes.Typ, anderes.Sensibel, anderes.Wert) == (feld.Id, Bezeichnung, Typ.Typ, Sensibel, Wert);
}
