using System.Runtime.InteropServices;

namespace Ylkm.UI;

/// <summary>Name und Version an einer Stelle. Die Versionsnummer steht in Directory.Build.props.</summary>
public static class Programminfo
{
    public const string Name = "Your Local Key Manager";
    public const string Kuerzel = "YLKM";

    /// <summary>„v1.2“, bei Fehlerkorrekturen „v1.2.1“.</summary>
    public static string Version { get; } =
        typeof(Programminfo).Assembly.GetName().Version is { } v ? "v" + v.ToString(v.Build > 0 ? 3 : 2) : "";

    /// <summary>Immer dreistellig, für Fehlermeldungen: „1.4.0“.</summary>
    public static string VolleVersion { get; } = typeof(Programminfo).Assembly.GetName().Version?.ToString(3) ?? "";

    /// <summary>Prozessorarchitektur, für die das Programm gebaut ist, etwa „x64“.</summary>
    public static string Architektur { get; } = RuntimeInformation.ProcessArchitecture.ToString().ToLowerInvariant();

    public static string Fenstertitel { get; } = $"{Name} ({Architektur}) {Version}";
}
