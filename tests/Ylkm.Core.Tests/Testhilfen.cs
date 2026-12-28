global using NUnit.Framework;
using Ylkm.Core.Krypto;
using Ylkm.Core.Speicherung;

namespace Ylkm.Core.Tests;

/// <summary>Jeder Test bekommt einen eigenen Ordner, der danach gelöscht wird.</summary>
public abstract class TresorTest
{
    protected const string Passwort = "Richtiges-Passwort-1";

    /// <summary>Absichtlich schwach, damit die Tests schnell laufen.</summary>
    internal static readonly KdfParameter Schnell = new(1024, 1, 2);

    protected string Ordner { get; private set; } = "";
    protected DateiSpeicher Speicher { get; private set; } = null!;

    [SetUp]
    public void OrdnerAnlegen()
    {
        Ordner = Directory.CreateTempSubdirectory("tresortest").FullName;
        Speicher = new DateiSpeicher(Path.Combine(Ordner, "Test.ylkm"));
    }

    [TearDown]
    public void OrdnerLoeschen() => Directory.Delete(Ordner, recursive: true);

    internal TresorSitzung NeuerTresor() => TresorSitzung.ErstellenOhneStaerkepruefung(Speicher, Passwort, Schnell);
}
