using Ylkm.Core.Modell;

namespace Ylkm.Core.Tests;

public class MehrfachTests
{
    private Tresorverwaltung _v = null!;
    private Guid Wurzel => _v.Dokument.Wurzel.Id;

    [SetUp]
    public void Neu() => _v = new Tresorverwaltung(new TresorDokument());

    private Guid Ordner(string name, Guid? ort = null) => _v.VerzeichnisAnlegen(ort ?? Wurzel, name).Id;
    private Guid Lade(string name, Guid? ort = null) => _v.SchubladeAnlegen(ort ?? Wurzel, name).Id;
    private string Baum => Text(_v.Dokument.Wurzel);

    private static string Text(Verzeichnis v) => string.Join(" ",
        v.Unterverzeichnisse.Select(u => $"{u.Name}[{Text(u)}]").Concat(v.Schubladen.Select(s => s.Name)));

    [Test]
    public void Mehrere_verschieben_behaelt_die_Reihenfolge()
    {
        Guid a = Ordner("A"), b = Ordner("B"), c = Ordner("C"), x = Lade("x"), y = Lade("y"), z = Lade("z", c);
        _v.Verschieben([a, b, x, y], c);
        Assert.That(Baum, Is.EqualTo("C[A[] B[] z x y]"));
        _v.Verschieben([x, y], c, z);
        Assert.That(Baum, Is.EqualTo("C[A[] B[] x y z]"));
        _v.Verschieben([x], c, z, danach: true);
        Assert.That(Baum, Is.EqualTo("C[A[] B[] y z x]"));
    }

    [Test]
    public void Inhalt_eines_mitgenannten_Verzeichnisses_bleibt_darin()
    {
        Guid a = Ordner("A"), u = Ordner("U", a), x = Lade("x", u), ziel = Ordner("Ziel");
        _v.Verschieben([a, u, x], ziel);
        Assert.That(Baum, Is.EqualTo("Ziel[A[U[x]]]"));
        Assert.That(_v.Kopieren([a, u, x], Wurzel), Has.Count.EqualTo(1));
        Assert.That(Baum, Is.EqualTo("Ziel[A[U[x]]] A[U[x]]"));
    }

    [Test]
    public void Unzulaessiges_aendert_gar_nichts()
    {
        Guid a = Ordner("A"), u = Ordner("U", a), x = Lade("x");
        string vorher = Baum;
        Assert.Throws<TresorException>(() => _v.Verschieben([x, a], u));
        Assert.Throws<TresorException>(() => _v.Kopieren([x, a], u));
        Assert.Throws<TresorException>(() => _v.Verschieben([x, Wurzel], u));
        Assert.Throws<TresorException>(() => _v.Verschieben([x, Guid.NewGuid()], u));

        var tief = u;
        for (int i = 0; i < Tresorverwaltung.MaxTiefe - 2; i++) tief = Ordner("t", tief);
        Guid b = Ordner("B");
        vorher = Baum;
        Assert.Throws<TresorException>(() => _v.Verschieben([x, b], tief));
        Assert.Throws<TresorException>(() => _v.Kopieren([x, b], tief));
        Assert.That(Baum, Is.EqualTo(vorher));
    }

    [Test]
    public void Verzeichnis_kopieren_ist_vollstaendig_und_unabhaengig()
    {
        Guid a = Ordner("A"), u = Ordner("U", a);
        var vorlage = _v.VorlageAnlegen("Zugang", [new VorlagenFeld("PIN", Feldtyp.Pin, true)]);
        var original = _v.SchubladeAnlegen(u, "x", vorlage);
        original.Felder[0].Wert = "geheim";
        original.Notizen = "Notiz";
        Ordner("B");

        var kopie = _v.VerzeichnisSuchen(_v.Kopieren([a])[0])!;
        Assert.That(Baum, Is.EqualTo("A[U[x]] A_01[U[x]] B[]"));
        var x = kopie.Unterverzeichnisse[0].Schubladen[0];
        Assert.That((x.Felder[0].Wert, x.Notizen, x.VorlageId), Is.EqualTo(("geheim", "Notiz", (Guid?)vorlage.Id)));
        Assert.That(x.Id, Is.Not.EqualTo(original.Id));
        Assert.That(x.Felder.Select(f => f.Id).Intersect(original.Felder.Select(f => f.Id)), Is.Empty);
        x.Felder[0].Wert = "anders";
        Assert.That(original.Felder[0].Wert, Is.EqualTo("geheim"));
    }

    [Test]
    public void Kopien_heissen_nur_bei_gleichem_Namen_anders()
    {
        Guid a = Ordner("A"), x = Lade("x"), y = Lade("y");
        Lade("x", a);
        _v.Kopieren([x, y], a);
        Assert.That(Baum, Is.EqualTo("A[x x_01 y] x y"));
        _v.Kopieren([x, y]);
        Assert.That(Baum, Is.EqualTo("A[x x_01 y] x x_01 y y_01"));
        _v.Kopieren([y], Wurzel, x);
        Assert.That(Baum, Is.EqualTo("A[x x_01 y] y_02 x x_01 y y_01"));
    }
}
