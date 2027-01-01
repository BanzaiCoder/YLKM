using System.Buffers;
using System.Security.Cryptography;

namespace Ylkm.Core.Krypto;

/// <summary>
/// Wachsender Puffer für Klartext. Der Speicher ist fest verankert (die Speicherverwaltung
/// legt keine Kopien an) und wird beim Vergrößern und Freigeben mit Nullen überschrieben.
/// </summary>
internal sealed class GeheimerPuffer(int startgroesse = 16 * 1024) : IBufferWriter<byte>, IDisposable
{
    private byte[] _daten = NeuesFeld(startgroesse);
    private int _laenge;
    private bool _freigegeben;

    public static byte[] NeuesFeld(int groesse) => GC.AllocateArray<byte>(groesse, pinned: true);

    public ReadOnlySpan<byte> Inhalt
    {
        get
        {
            ObjectDisposedException.ThrowIf(_freigegeben, this);
            return _daten.AsSpan(0, _laenge);
        }
    }

    public void Advance(int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(count, _daten.Length - _laenge);
        _laenge += count;
    }

    public Memory<byte> GetMemory(int sizeHint = 0)
    {
        Reservieren(sizeHint);
        return _daten.AsMemory(_laenge);
    }

    public Span<byte> GetSpan(int sizeHint = 0)
    {
        Reservieren(sizeHint);
        return _daten.AsSpan(_laenge);
    }

    /// <summary>
    /// Füllt mit Leerzeichen bis zum nächsten Vielfachen auf. JSON erlaubt das,
    /// und die Dateigröße verrät so weniger über den Inhalt.
    /// </summary>
    public void AuffuellenAuf(int vielfaches)
    {
        int fehlend = (vielfaches - _laenge % vielfaches) % vielfaches;
        GetSpan(fehlend)[..fehlend].Fill((byte)' ');
        Advance(fehlend);
    }

    private void Reservieren(int zusaetzlich)
    {
        ObjectDisposedException.ThrowIf(_freigegeben, this);
        zusaetzlich = Math.Max(zusaetzlich, 1);
        if (_daten.Length - _laenge >= zusaetzlich) return;

        byte[] neu = NeuesFeld(checked(Math.Max(_daten.Length * 2, _laenge + zusaetzlich)));
        Inhalt.CopyTo(neu);
        CryptographicOperations.ZeroMemory(_daten);
        _daten = neu;
    }

    public void Dispose()
    {
        CryptographicOperations.ZeroMemory(_daten);
        _laenge = 0;
        _freigegeben = true;
    }
}
