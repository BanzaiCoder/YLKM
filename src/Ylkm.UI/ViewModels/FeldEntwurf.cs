using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Ylkm.Core.Modell;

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
    [NotifyPropertyChangedFor(nameof(Hinweis), nameof(IstMehrzeilig), nameof(KannErzeugen))]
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

    // Nur einschalten: Ein bewusst als sensibel markiertes Feld wird durch einen Typwechsel nie wieder offen.
    partial void OnTypChanged(FeldtypWahl value)
    {
        if (value.Typ.IstStandardmaessigSensibel()) Sensibel = true;
    }

    [RelayCommand]
    private Task Erzeugen() => schublade.ErzeugenAsync(this);

    [RelayCommand]
    private void NachOben() => schublade.EntwurfVerschieben(this, -1);

    [RelayCommand]
    private void NachUnten() => schublade.EntwurfVerschieben(this, 1);

    [RelayCommand]
    private void Entfernen() => schublade.Entwuerfe.Remove(this);

    /// <summary>Beim Verlassen des Feldes: „domain.de“ wird zu „https://domain.de“, IBANs bekommen Viererblöcke.</summary>
    public void WertVereinheitlichen() => Wert = Feldpruefung.Vereinheitlichen(Typ.Typ, Wert);

    public Feld AlsFeld() => new() { Id = feld.Id, Bezeichnung = Bezeichnung, Typ = Typ.Typ, Sensibel = Sensibel, Wert = Wert, VorlagenFeldId = feld.VorlagenFeldId };

    public bool Entspricht(Feld anderes) =>
        (anderes.Id, anderes.Bezeichnung, anderes.Typ, anderes.Sensibel, anderes.Wert) == (feld.Id, Bezeichnung, Typ.Typ, Sensibel, Wert);
}
