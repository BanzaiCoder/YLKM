using Avalonia.Threading;

namespace Ylkm.UI.Dienste;

/// <summary>Einziger Weg aus dem Tresor in die Zwischenablage. Sensible Werte verschwinden nach kurzer Zeit wieder.</summary>
public sealed class Kopierdienst(IZwischenablage ablage, TimeSpan loeschenNach)
{
    private IDisposable? _geplant;

    public TimeSpan LoeschenNach => loeschenNach;

    /// <returns>false, wenn ein anderes Programm die Zwischenablage blockiert.</returns>
    public async Task<bool> KopierenAsync(string text, bool sensibel)
    {
        _geplant?.Dispose();
        _geplant = null;
        if (!await VersuchenAsync(() => ablage.SetzenAsync(text))) return false;
        if (sensibel) _geplant = DispatcherTimer.RunOnce(async () => await EigenesLoeschenAsync(), loeschenNach);
        return true;
    }

    /// <summary>Löscht nur, was aus dem Tresor stammt. Später Kopiertes bleibt.</summary>
    public async Task EigenesLoeschenAsync()
    {
        _geplant?.Dispose();
        _geplant = null;
        await VersuchenAsync(async () =>
        {
            if (await ablage.IstUnveraendertAsync()) await ablage.LeerenAsync();
        });
    }

    /// <summary>Beim Schließen der Anwendung: leert alles, auch Inhalte aus anderen Programmen.</summary>
    public async Task AllesLoeschenAsync()
    {
        _geplant?.Dispose();
        _geplant = null;
        await VersuchenAsync(ablage.LeerenAsync);
    }

    private static async Task<bool> VersuchenAsync(Func<Task> aktion)
    {
        try
        {
            await aktion();
            return true;
        }
        catch (Exception e) when (e is System.Runtime.InteropServices.ExternalException or InvalidOperationException or TimeoutException)
        {
            return false;
        }
    }
}
