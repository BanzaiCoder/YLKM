namespace Ylkm.Core;

/// <summary>Basis aller erwarteten Fehler. Die Meldungen enthalten nie Tresorinhalte.</summary>
public class TresorException(string meldung, Exception? ursache = null) : Exception(meldung, ursache);

/// <summary>
/// Entschlüsselung fehlgeschlagen. Die Prüfsumme der Datei stimmt, also ist normalerweise
/// das Master-Passwort falsch. Eine gezielte Manipulation führt zum selben Fehler.
/// </summary>
public sealed class FalschesMasterpasswortException()
    : TresorException("Das Master-Passwort ist falsch.");

/// <summary>Die Datei ist unvollständig, verändert oder keine Tresordatei.</summary>
public sealed class TresorBeschaedigtException(string meldung, Exception? ursache = null)
    : TresorException(meldung, ursache);

/// <summary>Die Datei stammt aus einer neueren Programmversion.</summary>
public sealed class TresorVersionException()
    : TresorException("Die Tresordatei wurde mit einer neueren Programmversion erstellt. Bitte das Programm aktualisieren.");

/// <summary>Die Datei wurde seit dem Öffnen von außen geändert (z. B. vom Smartphone kopiert).</summary>
public sealed class TresorKonfliktException()
    : TresorException("Die Tresordatei wurde seit dem Öffnen von einem anderen Programm oder Gerät geändert.");
