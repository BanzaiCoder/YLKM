using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using Org.BouncyCastle.Crypto.Generators;
using Org.BouncyCastle.Crypto.Parameters;
using static Ylkm.Core.Sprache;

namespace Ylkm.Core.Krypto;

internal static class Schluesselableitung
{
    public const int SchluesselLaenge = 32;
    public const int SaltLaenge = 32;

    /// <summary>Schützt nur vor versehentlich eingefügten Textmengen.</summary>
    public const int MaxZeichen = 4096;

    /// <summary>
    /// Leitet aus dem Master-Passwort den 256-Bit-Schlüssel ab. Dauert absichtlich spürbar lange
    /// und gehört in der Oberfläche deshalb in einen Hintergrund-Task.
    /// </summary>
    public static byte[] Ableiten(ReadOnlySpan<char> passwort, byte[] salt, KdfParameter kdf)
    {
        byte[] passwortBytes = PasswortZuBytes(passwort);
        byte[] schluessel = GeheimerPuffer.NeuesFeld(SchluesselLaenge);
        try
        {
            var parameter = new Argon2Parameters.Builder(Argon2Parameters.Argon2id)
                .WithVersion(Argon2Parameters.Version13)
                .WithSalt(salt)
                .WithMemoryAsKB(kdf.SpeicherKiB)
                .WithIterations(kdf.Iterationen)
                .WithParallelism(kdf.Parallelitaet)
                .Build();

            // Eigener Scheduler: Der Aufruf darf nicht auf dem Oberflächen-Thread weiterlaufen.
            var generator = new Argon2BytesGenerator(new TaskFactory(TaskScheduler.Default));
            generator.Init(parameter);
            generator.GenerateBytes(passwortBytes, schluessel);
            return schluessel;
        }
        catch
        {
            CryptographicOperations.ZeroMemory(schluessel);
            throw;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(passwortBytes);
        }
    }

    /// <summary>
    /// UTF-8 nach Unicode-Normalisierung (NFC). Ohne sie könnte ein "ü", das auf dem Smartphone
    /// anders zusammengesetzt wird als unter Windows, einen anderen Schlüssel ergeben.
    /// </summary>
    internal static byte[] PasswortZuBytes(ReadOnlySpan<char> passwort)
    {
        if (passwort.Length > MaxZeichen) throw new TresorException(F($"Das Master-Passwort darf höchstens {MaxZeichen} Zeichen lang sein."));
        char[] normalisiert = GC.AllocateArray<char>(checked(passwort.Length * 4 + 16), pinned: true);
        try
        {
            if (!passwort.TryNormalize(normalisiert, out int laenge, NormalizationForm.FormC))
                throw new TresorException(T("Das Master-Passwort konnte nicht verarbeitet werden."));

            ReadOnlySpan<char> zeichen = normalisiert.AsSpan(0, laenge);
            byte[] bytes = GeheimerPuffer.NeuesFeld(Encoding.UTF8.GetByteCount(zeichen));
            Encoding.UTF8.GetBytes(zeichen, bytes);
            return bytes;
        }
        catch (ArgumentException e)
        {
            throw new TresorException(T("Das Master-Passwort enthält ungültige Zeichen."), e);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(MemoryMarshal.AsBytes(normalisiert.AsSpan()));
        }
    }
}
