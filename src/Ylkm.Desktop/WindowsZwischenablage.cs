using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Security.Cryptography;
using Ylkm.UI.Dienste;

namespace Ylkm.Desktop;

/// <summary>
/// Direkt über die Windows-Schnittstelle, weil nur so die Kennzeichen gesetzt werden können, mit denen
/// Windows den Inhalt nicht in den Verlauf (Win+V) und nicht in die Cloud übernimmt.
/// </summary>
[SupportedOSPlatform("windows")]
internal sealed unsafe partial class WindowsZwischenablage(Func<nint> fenster) : IZwischenablage
{
    private const uint UnicodeText = 13;
    private const uint Verschiebbar = 0x0002;

    // https://learn.microsoft.com/windows/win32/dataxchg/clipboard-formats
    private static readonly string[] Ausschluesse =
        ["ExcludeClipboardContentFromMonitorProcessing", "CanIncludeInClipboardHistory", "CanUploadToCloudClipboard"];

    private uint _eigenerStand;

    public Task SetzenAsync(string text, TimeSpan? loeschenNach) => MitZwischenablageAsync(() =>
    {
        Pruefen(EmptyClipboard());
        // Zuerst die Kennzeichen, damit der Text nie ohne sie sichtbar ist
        foreach (string name in Ausschluesse) Ablegen(RegisterClipboardFormatW(name), ['\0', '\0']); // die Zahl 0 mit 32 Bit
        char[] puffer = GC.AllocateArray<char>(text.Length + 1, pinned: true); // endet mit \0
        try
        {
            text.CopyTo(puffer);
            Ablegen(UnicodeText, puffer);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(MemoryMarshal.AsBytes(puffer.AsSpan()));
        }
    }, merken: true);

    public Task<bool> IstUnveraendertAsync() =>
        Task.FromResult(_eigenerStand != 0 && GetClipboardSequenceNumber() == _eigenerStand);

    public Task LeerenAsync() => MitZwischenablageAsync(() => Pruefen(EmptyClipboard()), merken: false);

    /// <summary>
    /// Ein anderes Programm kann die Zwischenablage kurz blockieren, deshalb mehrere Versuche.
    /// Absichtlich ohne await: Beim Herunterfahren von Windows bleibt dafür keine Zeit.
    /// </summary>
    private Task MitZwischenablageAsync(Action aktion, bool merken)
    {
        if (fenster() is not (not 0 and var besitzer)) throw new InvalidOperationException(); // ohne Besitzer lehnt Windows das Ablegen ab
        for (int versuch = 1; !OpenClipboard(besitzer); versuch++)
        {
            if (versuch == 10) throw new Win32Exception();
            Thread.Sleep(20);
        }
        try
        {
            aktion();
        }
        finally
        {
            CloseClipboard();
        }
        _eigenerStand = merken ? GetClipboardSequenceNumber() : 0;
        return Task.CompletedTask;
    }

    private static void Ablegen(uint format, ReadOnlySpan<char> daten)
    {
        if (format == 0) throw new Win32Exception();
        nint speicher = GlobalAlloc(Verschiebbar, (nuint)checked(daten.Length * sizeof(char)));
        if (speicher == 0) throw new Win32Exception();
        var ziel = (char*)GlobalLock(speicher);
        if (ziel is null)
        {
            var gesperrt = new Win32Exception();
            GlobalFree(speicher);
            throw gesperrt;
        }
        daten.CopyTo(new Span<char>(ziel, daten.Length));
        GlobalUnlock(speicher);
        if (SetClipboardData(format, speicher) != 0) return; // gehört ab jetzt Windows
        var fehler = new Win32Exception();
        GlobalFree(speicher);
        throw fehler;
    }

    private static void Pruefen(bool erfolg)
    {
        if (!erfolg) throw new Win32Exception();
    }

    [LibraryImport("user32", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool OpenClipboard(nint fenster);

    [LibraryImport("user32", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool EmptyClipboard();

    [LibraryImport("user32", SetLastError = true)]
    private static partial nint SetClipboardData(uint format, nint daten);

    [LibraryImport("user32")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CloseClipboard();

    [LibraryImport("user32")]
    private static partial uint GetClipboardSequenceNumber();

    [LibraryImport("user32", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    private static partial uint RegisterClipboardFormatW(string name);

    [LibraryImport("kernel32", SetLastError = true)]
    private static partial nint GlobalAlloc(uint art, nuint bytes);

    [LibraryImport("kernel32")]
    private static partial nint GlobalFree(nint speicher);

    [LibraryImport("kernel32", SetLastError = true)]
    private static partial nint GlobalLock(nint speicher);

    [LibraryImport("kernel32")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GlobalUnlock(nint speicher);
}
