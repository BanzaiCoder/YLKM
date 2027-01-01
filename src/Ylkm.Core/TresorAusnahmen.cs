using static Ylkm.Core.Sprache;

namespace Ylkm.Core;

/// <summary>Basis aller erwarteten Fehler. Die Meldungen enthalten nie Tresorinhalte.</summary>
public class TresorException(string meldung, Exception? ursache = null) : Exception(meldung, ursache);

/// <summary>
/// Entschlüsselung fehlgeschlagen. Die Prüfsumme der Datei stimmt, also ist normalerweise
/// das Master-Passwort falsch. Eine gezielte Manipulation führt zum selben Fehler.
/// </summary>
public sealed class FalschesMasterpasswortException()
    : TresorException(T("Das Master-Passwort ist falsch."));

/// <summary>Der für den Fingerabdruck hinterlegte Schlüssel gehört nicht (mehr) zu dieser Datei, etwa nach einer Änderung des Master-Passworts.</summary>
public sealed class SchluesselVeraltetException()
    : TresorException(T("Der Fingerabdruck gilt für diesen Tresor nicht mehr. Bitte das Master-Passwort eingeben."));

/// <summary>Die Datei ist unvollständig, verändert oder keine Tresordatei.</summary>
public sealed class TresorBeschaedigtException(string meldung, Exception? ursache = null)
    : TresorException(meldung, ursache);

/// <summary>Die Datei stammt aus einer neueren Programmversion.</summary>
public sealed class TresorVersionException()
    : TresorException(T("Die Tresordatei wurde mit einer neueren Programmversion erstellt. Bitte das Programm aktualisieren."));

/// <summary>Die Datei wurde seit dem Öffnen von außen geändert (z. B. vom Smartphone kopiert).</summary>
public sealed class TresorKonfliktException()
    : TresorException(T("Die Tresordatei wurde seit dem Öffnen von einem anderen Programm oder Gerät geändert."));
