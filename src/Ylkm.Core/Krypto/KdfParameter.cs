namespace Ylkm.Core.Krypto;

/// <summary>Aufwand der Schlüsselableitung mit Argon2id. Wird in der Tresordatei mitgespeichert.</summary>
public sealed record KdfParameter(int SpeicherKiB, int Iterationen, int Parallelitaet)
{
    public const int MindestSpeicherKiB = 64 * 1024;
    public const int MindestIterationen = 3;

    /// <summary>64 MB, 3 Durchläufe, 4 Bahnen.</summary>
    public static KdfParameter Standard { get; } = new(MindestSpeicherKiB, MindestIterationen, 4);

    /// <summary>Gilt für neue Tresore.</summary>
    internal bool IstStarkGenug =>
        SpeicherKiB >= MindestSpeicherKiB && Iterationen >= MindestIterationen && IstZulaessig;

    /// <summary>
    /// Gilt beim Lesen. Die Obergrenzen verhindern, dass eine präparierte Datei
    /// das Programm durch extremen Speicher- oder Zeitbedarf lahmlegt.
    /// </summary>
    internal bool IstZulaessig =>
        SpeicherKiB is >= 1024 and <= 256 * 1024
        && Iterationen is >= 1 and <= 10
        && Parallelitaet is >= 1 and <= 16
        && SpeicherKiB >= 8 * Parallelitaet // Vorgabe aus RFC 9106
        && (long)SpeicherKiB * Iterationen <= 512 * 1024;
}
