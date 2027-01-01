using Avalonia.Threading;

namespace Ylkm.UI.Dienste;

/// <summary>Einziger Weg aus dem Tresor in die Zwischenablage. Sensible Werte verschwinden nach kurzer Zeit wieder.</summary>
public sealed class Kopierdienst(IZwischenablage ablage, TimeSpan loeschenNach)
{
    private readonly SemaphoreSlim _einzeln = new(1, 1);
    private IDisposable? _geplant;

    public TimeSpan LoeschenNach => loeschenNach;

    /// <returns>false, wenn ein anderes Programm die Zwischenablage blockiert.</returns>
    public Task<bool> KopierenAsync(string text, bool sensibel) => EinzelnAsync(async () =>
    {
        // Misslingt es, steht womöglich noch das vorige Passwort dort. Dessen Löschen bleibt dann geplant.
        if (!await VersuchenAsync(() => ablage.SetzenAsync(text, sensibel ? loeschenNach : null))) return false;
        PlanVerwerfen();
        if (sensibel) LoeschenPlanen(loeschenNach);
        return true;
    });

    private void PlanVerwerfen()
    {
        _geplant?.Dispose();
        _geplant = null;
    }

    private void LoeschenPlanen(TimeSpan wann) => _geplant = DispatcherTimer.RunOnce(() => _ = EigenesLoeschenAsync(), wann);

    /// <summary>Löscht nur, was aus dem Tresor stammt. Später Kopiertes bleibt.</summary>
    public Task EigenesLoeschenAsync() => EinzelnAsync(async () =>
    {
        PlanVerwerfen();
        bool geklappt = await VersuchenAsync(async () =>
        {
            if (await ablage.IstUnveraendertAsync()) await ablage.LeerenAsync();
        });
        if (!geklappt) LoeschenPlanen(TimeSpan.FromSeconds(2)); // gerade blockiert: gleich noch einmal
        return geklappt;
    });

    /// <summary>Beim Schließen der Anwendung: leert alles, auch Inhalte aus anderen Programmen.</summary>
    public Task AllesLoeschenAsync() => EinzelnAsync(() => VersuchenAsync(ablage.LeerenAsync));

    /// <summary>
    /// Kopieren, geplantes Löschen und Sperre dürfen sich nicht überholen. Ist gerade nichts anderes im Gange, läuft alles bis zum
    /// ersten echten Warten sofort durch: Unter Windows ist die Zwischenablage damit schon leer, bevor der Rechner einschläft.
    /// </summary>
    private async Task<bool> EinzelnAsync(Func<Task<bool>> aktion)
    {
        await _einzeln.WaitAsync();
        try
        {
            return await aktion();
        }
        finally
        {
            _einzeln.Release();
        }
    }

    private static async Task<bool> VersuchenAsync(Func<Task> aktion)
    {
        try
        {
            await aktion();
            return true;
        }
        catch (Exception e) when (e is System.Runtime.InteropServices.ExternalException or InvalidOperationException or TimeoutException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
