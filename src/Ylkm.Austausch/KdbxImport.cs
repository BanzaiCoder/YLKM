using System.Buffers.Binary;
using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using Org.BouncyCastle.Crypto;
using Org.BouncyCastle.Crypto.Engines;
using Org.BouncyCastle.Crypto.Generators;
using Org.BouncyCastle.Crypto.Modes;
using Org.BouncyCastle.Crypto.Paddings;
using Org.BouncyCastle.Crypto.Parameters;
using Ylkm.Core;
using Ylkm.Core.Modell;
using static Ylkm.Core.Sprache;

namespace Ylkm.Austausch;

/// <summary>Das Passwort oder die Schlüsseldatei passt nicht zur KeePass-Datei.</summary>
public sealed class KdbxPasswortException() : TresorException(T("Das Passwort oder die Schlüsseldatei passt nicht."));

/// <summary>
/// Liest verschlüsselte Datenbanken von KeePassXC und KeePass 2 (.kdbx, Version 3.1 und 4), ohne sie zu verändern.
/// Der entschlüsselte Inhalt steht nur im Arbeitsspeicher.
/// </summary>
public static class KdbxImport
{
    /// <summary>Schützt vor präparierten Dateien, die Speicher oder Zeit verbrauchen sollen.</summary>
    private const long MaxRunden = 2_000_000_000, MaxIterationen = 1000, MaxArbeit = 8L << 30;
    private const int MaxInhalt = 100_000_000, MaxElemente = 3_000_000;

    /// <summary>Ein Handy hat weniger übrig. Üblich sind bei KeePassXC 64 MiB.</summary>
    private static long MaxSpeicher => OperatingSystem.IsAndroid() ? 256L << 20 : 1L << 30;

    private const uint Kennung1 = 0x9AA2D903, Kennung2 = 0xB54BFB67;
    private static readonly Guid Aes = Netz("31c1f2e6bf714350be5805216afc5aff"), ChaCha = Netz("d6038a2b8b6f4cb5a524339a31dbb59a"), Twofish = Netz("ad68f29f576f4bb9a36ad47af965346c");
    private static readonly Guid KdfAes3 = Netz("c9d9f39a628a4460bf740d08c18a4fea"), KdfAes4 = Netz("7c02bb8279a74ac0927d114a00648238");
    private static readonly Guid Argon2d = Netz("ef636ddf8c29444b91f7a9a403e30a0c"), Argon2id = Netz("9e298b1956db4773b23dfc3ec6f0a1e6");

    private static Guid Netz(string hex) => new(Convert.FromHexString(hex), bigEndian: true);

    public static bool Erkennt(ReadOnlySpan<byte> datei) => datei.Length > 12
        && BinaryPrimitives.ReadUInt32LittleEndian(datei) == Kennung1 && BinaryPrimitives.ReadUInt32LittleEndian(datei[4..]) == Kennung2;

    /// <param name="passwort">Leer, wenn die Datei nur mit einer Schlüsseldatei geschützt ist.</param>
    /// <param name="schluesseldatei">Inhalt der Schlüsseldatei oder null.</param>
    /// <exception cref="KdbxPasswortException"/>
    /// <exception cref="TresorException"/>
    public static Austauschdaten Lesen(byte[] datei, string passwort, byte[]? schluesseldatei)
    {
        if (!Erkennt(datei)) throw Unlesbar();
        byte[] zusammengesetzt = Zusammensetzen(passwort, schluesseldatei);
        byte[]? xml = null;
        try
        {
            var strom = new Stromlager();
            xml = Entschluesseln(datei, zusammengesetzt, strom);
            return Umsetzen(xml, strom.Strom ?? throw Unlesbar(), strom.Kopfhash);
        }
        catch (Exception e) when (e is InvalidCastException or IndexOutOfRangeException or ArgumentException or OverflowException or InvalidDataException or CryptographicException or CryptoException or EndOfStreamException or FormatException)
        {
            // Ursache bewusst nicht weitergeben: Sie könnte Teile des Inhalts nennen.
            throw Unlesbar();
        }
        finally
        {
            CryptographicOperations.ZeroMemory(zusammengesetzt);
            if (xml is not null) CryptographicOperations.ZeroMemory(xml);
        }
    }

    private static TresorException Unlesbar() => new(T("Die KeePass-Datei ist beschädigt oder hat ein unbekanntes Format."));

    private sealed class Stromlager { public IStreamCipher? Strom; public byte[]? Kopfhash; }

    // ---- Schlüssel ----

    private static byte[] Zusammensetzen(string passwort, byte[]? schluesseldatei)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        if (passwort.Length > 0 || schluesseldatei is null)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(passwort), einzeln = SHA256.HashData(bytes);
            hash.AppendData(einzeln);
            CryptographicOperations.ZeroMemory(bytes);
            CryptographicOperations.ZeroMemory(einzeln);
        }
        if (schluesseldatei is not null)
        {
            byte[] einzeln = AusSchluesseldatei(schluesseldatei);
            hash.AppendData(einzeln);
            CryptographicOperations.ZeroMemory(einzeln);
        }
        return hash.GetHashAndReset();
    }

    private static byte[] AusSchluesseldatei(byte[] datei)
    {
        if (datei.Length == 32) return [.. datei];
        if (datei.Length == 64 && datei.All(b => char.IsAsciiHexDigit((char)b))) return Convert.FromHexString(Encoding.ASCII.GetString(datei));
        if (datei.AsSpan().IndexOf("<KeyFile"u8) >= 0)
        {
            var wurzel = Laden(datei);
            string daten = string.Concat((wurzel.Element("Key")?.Element("Data")?.Value ?? "").Where(z => !char.IsWhiteSpace(z)));
            if (daten.Length > 0)
                return (wurzel.Element("Meta")?.Element("Version")?.Value ?? "").StartsWith('2') ? Convert.FromHexString(daten) : Convert.FromBase64String(daten);
        }
        return SHA256.HashData(datei);
    }

    private static byte[] Verlangsamen(byte[] schluessel, Dictionary<string, object> kdf)
    {
        var art = new Guid((byte[])Angabe("$UUID"), bigEndian: true);
        byte[] salt = (byte[])Angabe("S");
        if ((art == KdfAes3 || art == KdfAes4) && salt.Length != 32) throw Unlesbar();
        if (art == KdfAes3 || art == KdfAes4) return AesRunden(schluessel, salt, Convert.ToUInt64(Angabe("R"), CultureInfo.InvariantCulture));
        if (art != Argon2d && art != Argon2id) throw new TresorException(T("Diese KeePass-Datei verwendet ein unbekanntes Verfahren zur Schlüsselableitung."));

        ulong speicher = Convert.ToUInt64(Angabe("M"), CultureInfo.InvariantCulture), iterationen = Convert.ToUInt64(Angabe("I"), CultureInfo.InvariantCulture);
        uint parallel = Convert.ToUInt32(Angabe("P"), CultureInfo.InvariantCulture), version = Convert.ToUInt32(Angabe("V"), CultureInfo.InvariantCulture);
        if (speicher > (ulong)MaxSpeicher || iterationen is 0 or > MaxIterationen || parallel is 0 or > 64 || speicher / 1024 < 8 * parallel || speicher * iterationen > (ulong)MaxArbeit || version is not (0x10 or 0x13)) throw ZuAufwendig();
        byte[] ergebnis = new byte[32];
        var generator = new Argon2BytesGenerator(new TaskFactory(TaskScheduler.Default));
        generator.Init(new Argon2Parameters.Builder(art == Argon2d ? Argon2Parameters.Argon2d : Argon2Parameters.Argon2id)
            .WithVersion((int)version).WithSalt(salt).WithMemoryAsKB((int)(speicher / 1024)).WithIterations((int)iterationen).WithParallelism((int)parallel).Build());
        generator.GenerateBytes(schluessel, ergebnis);
        return ergebnis;

        object Angabe(string name) => kdf.TryGetValue(name, out var wert) ? wert : throw Unlesbar();
    }

    private static TresorException ZuAufwendig() =>
        new(T("Die Schlüsselableitung dieser KeePass-Datei ist für einen Import zu aufwendig eingestellt. Bitte in KeePassXC geringere Werte wählen."));

    /// <summary>
    /// Jeder der beiden Blöcke wird wiederholt mit AES verschlüsselt. Nullen im CBC-Verfahren ergeben genau diese Kette,
    /// so rechnet der Prozessor am Stück statt mit einem Aufruf je Runde.
    /// </summary>
    private static byte[] AesRunden(byte[] schluessel, byte[] salt, ulong runden)
    {
        if (runden > (ulong)MaxRunden) throw ZuAufwendig();
        byte[] ergebnis = [.. schluessel];
        Parallel.For(0, 2, haelfte =>
        {
            using var aes = System.Security.Cryptography.Aes.Create();
            aes.Key = salt;
            byte[] nullen = new byte[1 << 16], aus = new byte[1 << 16], block = ergebnis[(haelfte * 16)..(haelfte * 16 + 16)];
            for (ulong rest = runden; rest > 0;)
            {
                int laenge = (int)Math.Min(rest, (ulong)(nullen.Length / 16)) * 16;
                aes.EncryptCbc(nullen.AsSpan(0, laenge), block, aus, PaddingMode.None);
                aus.AsSpan(laenge - 16, 16).CopyTo(block);
                rest -= (ulong)(laenge / 16);
            }
            block.CopyTo(ergebnis, haelfte * 16);
            CryptographicOperations.ZeroMemory(aus);
            CryptographicOperations.ZeroMemory(block);
        });
        byte[] hash = SHA256.HashData(ergebnis);
        CryptographicOperations.ZeroMemory(ergebnis);
        return hash;
    }

    // ---- Aufbau der Datei ----

    private static byte[] Entschluesseln(byte[] datei, byte[] zusammengesetzt, Stromlager strom)
    {
        int haupt = BinaryPrimitives.ReadUInt16LittleEndian(datei.AsSpan(10)), pos = 12;
        if (haupt is not (3 or 4)) throw new TresorException(T("Dieses KeePass-Format wird nicht unterstützt. Lesen lassen sich .kdbx-Dateien der Versionen 3.1 und 4."));
        var kopf = new Dictionary<byte, byte[]>();
        while (true)
        {
            byte art = datei[pos++];
            int laenge = haupt == 4 ? BinaryPrimitives.ReadInt32LittleEndian(datei.AsSpan(pos)) : BinaryPrimitives.ReadUInt16LittleEndian(datei.AsSpan(pos));
            pos += haupt == 4 ? 4 : 2;
            byte[] wert = datei.AsSpan(pos, laenge).ToArray();
            pos += laenge;
            if (art == 0) break;
            kopf[art] = wert;
        }
        byte[] Feld(byte art) => kopf.TryGetValue(art, out var wert) ? wert : throw Unlesbar();

        byte[] kopfbytes = datei[..pos];
        var kdf = haupt == 4 ? Woerterbuch(Feld(11)) : new Dictionary<string, object> { ["$UUID"] = KdfAes3.ToByteArray(bigEndian: true), ["S"] = Feld(5), ["R"] = BinaryPrimitives.ReadUInt64LittleEndian(Feld(6)) };
        bool gepackt = BinaryPrimitives.ReadInt32LittleEndian(Feld(3)) == 1;
        byte[] verlangsamt = Verlangsamen(zusammengesetzt, kdf);
        byte[] schluessel = SHA256.HashData([.. Feld(4), .. verlangsamt]), hmacBasis = SHA512.HashData([.. Feld(4), .. verlangsamt, 1]);
        CryptographicOperations.ZeroMemory(verlangsamt);
        try
        {
            if (haupt == 4)
            {
                if (!CryptographicOperations.FixedTimeEquals(SHA256.HashData(kopfbytes), datei.AsSpan(pos, 32))) throw Unlesbar();
                if (!CryptographicOperations.FixedTimeEquals(HMACSHA256.HashData(Blockschluessel(hmacBasis, ulong.MaxValue), kopfbytes), datei.AsSpan(pos + 32, 32))) throw new KdbxPasswortException();
                byte[] gepacktes = Chiffre(new Guid(Feld(2), true), schluessel, Feld(7), BloeckeMitHmac(datei, pos + 64, hmacBasis));
                byte[] klar = Entpacken(gepacktes, gepackt);
                if (klar != gepacktes) CryptographicOperations.ZeroMemory(gepacktes);
                int innen = InnererKopf(klar, strom);
                byte[] xml = klar[innen..];
                CryptographicOperations.ZeroMemory(klar);
                return xml;
            }
            byte[] inhalt;
            try { inhalt = Chiffre(new Guid(Feld(2), true), schluessel, Feld(7), datei[pos..]); }
            catch (Exception e) when (e is CryptographicException or CryptoException) { throw new KdbxPasswortException(); }
            byte[] anfang = Feld(9);
            if (inhalt.Length < 32 || !CryptographicOperations.FixedTimeEquals(anfang, inhalt.AsSpan(0, 32))) throw new KdbxPasswortException();
            byte[] roh = BloeckeMitHash(inhalt, 32);
            CryptographicOperations.ZeroMemory(inhalt);
            strom.Strom = InnererStrom(BinaryPrimitives.ReadInt32LittleEndian(Feld(10)), Feld(8));
            strom.Kopfhash = SHA256.HashData(kopfbytes);
            byte[] entpackt = Entpacken(roh, gepackt);
            if (entpackt != roh) CryptographicOperations.ZeroMemory(roh);
            return entpackt;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(schluessel);
            CryptographicOperations.ZeroMemory(hmacBasis);
        }
    }

    private static Dictionary<string, object> Woerterbuch(byte[] b)
    {
        var ergebnis = new Dictionary<string, object>();
        for (int pos = 2; b[pos] != 0;)
        {
            byte art = b[pos++];
            int n = BinaryPrimitives.ReadInt32LittleEndian(b.AsSpan(pos));
            string name = Encoding.UTF8.GetString(b, pos + 4, n);
            pos += 4 + n;
            n = BinaryPrimitives.ReadInt32LittleEndian(b.AsSpan(pos));
            var wert = b.AsSpan(pos + 4, n);
            pos += 4 + n;
            ergebnis[name] = art switch
            {
                0x04 => BinaryPrimitives.ReadUInt32LittleEndian(wert),
                0x05 => BinaryPrimitives.ReadUInt64LittleEndian(wert),
                0x0C => (uint)Math.Max(0, BinaryPrimitives.ReadInt32LittleEndian(wert)),
                0x0D => (ulong)Math.Max(0, BinaryPrimitives.ReadInt64LittleEndian(wert)),
                _ => wert.ToArray(),
            };
        }
        return ergebnis;
    }

    private static byte[] Blockschluessel(byte[] basis, ulong nummer)
    {
        Span<byte> n = stackalloc byte[8];
        BinaryPrimitives.WriteUInt64LittleEndian(n, nummer);
        return SHA512.HashData([.. n, .. basis]);
    }

    private static byte[] BloeckeMitHmac(byte[] datei, int pos, byte[] basis)
    {
        using var alles = new MemoryStream();
        Span<byte> n = stackalloc byte[8];
        for (ulong nummer = 0; ; nummer++)
        {
            int laenge = BinaryPrimitives.ReadInt32LittleEndian(datei.AsSpan(pos + 32));
            using var hmac = IncrementalHash.CreateHMAC(HashAlgorithmName.SHA256, Blockschluessel(basis, nummer));
            BinaryPrimitives.WriteUInt64LittleEndian(n, nummer);
            hmac.AppendData(n);
            hmac.AppendData(datei.AsSpan(pos + 32, checked(4 + laenge)));
            if (!CryptographicOperations.FixedTimeEquals(hmac.GetHashAndReset(), datei.AsSpan(pos, 32))) throw Unlesbar();
            if (laenge == 0) return alles.ToArray();
            alles.Write(datei, pos + 36, laenge);
            pos += 36 + laenge;
        }
    }

    private static byte[] BloeckeMitHash(byte[] inhalt, int pos)
    {
        using var alles = new MemoryStream();
        while (true)
        {
            int laenge = BinaryPrimitives.ReadInt32LittleEndian(inhalt.AsSpan(pos + 36));
            if (laenge == 0) return alles.ToArray();
            if (!SHA256.HashData(inhalt.AsSpan(pos + 40, laenge)).AsSpan().SequenceEqual(inhalt.AsSpan(pos + 4, 32))) throw Unlesbar();
            alles.Write(inhalt, pos + 40, laenge);
            pos += 40 + laenge;
        }
    }

    private static byte[] Chiffre(Guid art, byte[] schluessel, byte[] iv, byte[] daten)
    {
        if (art == Aes)
        {
            using var aes = System.Security.Cryptography.Aes.Create();
            aes.Key = schluessel;
            return aes.DecryptCbc(daten, iv);
        }
        if (art == ChaCha)
        {
            var strom = new ChaCha7539Engine();
            strom.Init(false, new ParametersWithIV(new KeyParameter(schluessel), iv));
            byte[] klar = new byte[daten.Length];
            strom.ProcessBytes(daten, 0, daten.Length, klar, 0);
            return klar;
        }
        if (art == Twofish)
        {
            var block = new PaddedBufferedBlockCipher(new CbcBlockCipher(new TwofishEngine()), new Pkcs7Padding());
            block.Init(false, new ParametersWithIV(new KeyParameter(schluessel), iv));
            return block.DoFinal(daten);
        }
        throw new TresorException(T("Diese KeePass-Datei ist mit einem unbekannten Verfahren verschlüsselt."));
    }

    private static byte[] Entpacken(byte[] daten, bool gepackt)
    {
        if (!gepackt) return daten;
        using var quelle = new GZipStream(new MemoryStream(daten), CompressionMode.Decompress);
        return Core.Speicherung.Dateihilfe.BegrenztLesen(quelle, MaxInhalt) ?? throw new TresorException(T("Die Datei ist zu groß für einen Import."));
    }

    private static int InnererKopf(byte[] klar, Stromlager strom)
    {
        int art = 0;
        byte[] schluessel = [];
        for (int pos = 0; ;)
        {
            byte feld = klar[pos];
            int laenge = BinaryPrimitives.ReadInt32LittleEndian(klar.AsSpan(pos + 1));
            var wert = klar.AsSpan(pos + 5, laenge);
            pos += 5 + laenge;
            if (feld == 1) art = BinaryPrimitives.ReadInt32LittleEndian(wert);
            else if (feld == 2) schluessel = wert.ToArray();
            else if (feld == 0)
            {
                strom.Strom = InnererStrom(art, schluessel);
                return pos;
            }
        }
    }

    /// <summary>Passwörter sind innerhalb der entschlüsselten Datei noch einmal verdeckt.</summary>
    private static IStreamCipher InnererStrom(int art, byte[] schluessel)
    {
        if (art == 2)
        {
            var salsa = new Salsa20Engine();
            salsa.Init(false, new ParametersWithIV(new KeyParameter(SHA256.HashData(schluessel)), [0xE8, 0x30, 0x09, 0x4B, 0x97, 0x20, 0x5D, 0x2A]));
            return salsa;
        }
        if (art != 3) throw Unlesbar();
        byte[] lang = SHA512.HashData(schluessel);
        var chacha = new ChaCha7539Engine();
        chacha.Init(false, new ParametersWithIV(new KeyParameter(lang, 0, 32), lang, 32, 12));
        return chacha;
    }

    // ---- Inhalt ----

    private static XElement Laden(byte[] xml)
    {
        try
        {
            using var leser = XmlReader.Create(new MemoryStream(xml), new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = MaxInhalt });
            return XDocument.Load(leser, LoadOptions.PreserveWhitespace).Root!;
        }
        catch (XmlException) { throw Unlesbar(); }
    }

    private static Austauschdaten Umsetzen(byte[] xml, IStreamCipher strom, byte[]? kopf)
    {
        // Der eingelesene Baum braucht ein Vielfaches der Datei
        if (xml.AsSpan().Count((byte)'<') > 2 * MaxElemente) throw new TresorException(T("Die Datei ist zu groß für einen Import."));
        var wurzel = Laden(xml);
        // Version 3 schützt ihren Kopf nur über diese Angabe. Stimmt sie nicht, wären alle Passwörter falsch.
        if (wurzel.Element("Meta")?.Element("HeaderHash")?.Value is { Length: > 0 } kopfhash && kopf is not null
            && !Convert.FromBase64String(kopfhash).AsSpan().SequenceEqual(kopf)) throw Unlesbar();
        // Der Strom läuft in der Reihenfolge der Datei weiter, auch über früher gültige Passwörter
        foreach (var e in wurzel.Descendants().Where(e => !e.HasElements && string.Equals((string?)e.Attribute("Protected"), "True", StringComparison.OrdinalIgnoreCase)))
        {
            byte[] verdeckt = Convert.FromBase64String(e.Value), klar = new byte[verdeckt.Length];
            strom.ProcessBytes(verdeckt, 0, verdeckt.Length, klar, 0);
            // Verlauf und Anhänge brauchen wir nicht im Klartext
            if (e.Parent?.Name == "String" && !e.Ancestors("History").Any()) e.Value = Lesbar(Encoding.UTF8.GetString(klar));
            CryptographicOperations.ZeroMemory(klar);
        }

        var meta = wurzel.Element("Meta");
        string? papierkorb = meta?.Element("RecycleBinEnabled")?.Value is "False" ? null : meta?.Element("RecycleBinUUID")?.Value;
        var daten = new Austauschdaten();
        int anhaenge = 0, geloescht = 0;
        // Die oberste Gruppe heißt meist „Root“ oder wie die Datei, ihr Inhalt kommt direkt auf die oberste Ebene
        if (wurzel.Element("Root")?.Element("Group") is not { } oben) throw Unlesbar();
        Gruppe(oben, daten.Wurzel, 1);
        daten.Hinweis = (geloescht, anhaenge) switch
        {
            (0, 0) => null,
            (_, 0) => T("Der Papierkorb der KeePass-Datei wird nicht übernommen."),
            (0, _) => F($"Dateianhänge werden nicht übernommen (Anzahl: {anhaenge})."),
            _ => F($"Der Papierkorb der KeePass-Datei und Dateianhänge (Anzahl: {anhaenge}) werden nicht übernommen."),
        };
        return daten;

        void Gruppe(XElement g, Verzeichnis ziel, int tiefe)
        {
            Xml.TiefePruefen(tiefe);
            foreach (var u in g.Elements("Group"))
            {
                if (papierkorb is not null && u.Element("UUID")?.Value == papierkorb)
                {
                    if (u.Descendants("Entry").Any()) geloescht++;
                    continue;
                }
                var neu = new Verzeichnis { Name = Name(u.Element("Name")?.Value, "Ohne Namen") };
                ziel.Unterverzeichnisse.Add(neu);
                Gruppe(u, neu, tiefe + 1);
            }
            foreach (var e in g.Elements("Entry")) ziel.Schubladen.Add(Eintrag(e));
        }

        Tresorschublade Eintrag(XElement e)
        {
            string name = "", notizen = "";
            var felder = new List<Feld>();
            foreach (var s in e.Elements("String"))
            {
                string kopf = s.Element("Key")?.Value.Trim() ?? "", wert = s.Element("Value")?.Value ?? "";
                bool verdeckt = string.Equals((string?)s.Element("Value")?.Attribute("Protected"), "True", StringComparison.OrdinalIgnoreCase);
                if (kopf == "Title") name = wert;
                else if (kopf == "Notes" && !verdeckt) notizen = wert.ReplaceLineEndings("\n").Trim();
                else if (wert.Length > 0) felder.Add(Feld(kopf, wert, verdeckt));
            }
            if (e.Element("Times") is { } zeiten && zeiten.Element("Expires")?.Value == "True" && Zeit(zeiten.Element("ExpiryTime")?.Value) is { } ablauf)
                felder.Add(new Feld { Bezeichnung = T("Läuft ab am"), Typ = Feldtyp.Datum, Sensibel = false, Wert = ablauf.ToLocalTime().ToString("dd.MM.yyyy", CultureInfo.InvariantCulture) });
            anhaenge += e.Elements("Binary").Count();
            var jetzt = DateTimeOffset.UtcNow;
            return new Tresorschublade
            {
                Name = Name(name, CsvAustausch.Ersatzname(felder) ?? T("Ohne Namen")),
                Notizen = notizen,
                Felder = [.. felder.OrderBy(f => Rang(f.Bezeichnung))],
                ErstelltAm = Zeit(e.Element("Times")?.Element("CreationTime")?.Value) ?? jetzt,
                GeaendertAm = Zeit(e.Element("Times")?.Element("LastModificationTime")?.Value) ?? jetzt,
            };
        }

        // Reihenfolge wie in den eigenen Vorlagen, Übriges dahinter wie in der Datei
        static int Rang(string bezeichnung) => bezeichnung == T("Webadresse") ? 0 : bezeichnung == T("Benutzername") ? 1 : bezeichnung == T("Passwort") ? 2 : 3;

        static string Name(string? text, string ersatz) => string.IsNullOrWhiteSpace(text) ? ersatz : text.ReplaceLineEndings(" ").Trim();
    }

    private static Feld Feld(string kopf, string wert, bool verdeckt)
    {
        var s = CsvAustausch.FeldFuer(kopf is "UserName" ? "username" : kopf);
        var typ = s.Typ;
        if (wert.Contains('\n') && typ is not Feldtyp.Passwort) typ = Feldtyp.TextMehrzeilig;
        return new Feld { Bezeichnung = s.Bezeichnung.Length > 0 ? s.Bezeichnung : T("Ohne Bezeichnung"), Typ = typ, Sensibel = verdeckt || s.Sensibel, Wert = Feldpruefung.Vereinheitlichen(typ, wert) };
    }

    /// <summary>Zeichen, die XML nicht darstellen kann, ließen sich sonst nicht zurückschreiben.</summary>
    private static string Lesbar(string text) => text.Contains('\0') ? text.Replace("\0", "") : text;

    private static DateTimeOffset? Zeit(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        if (text.Contains('-')) return DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var zeit) ? zeit : null;
        // Version 4: Sekunden seit dem Jahr 1
        Span<byte> b = stackalloc byte[8];
        if (!Convert.TryFromBase64String(text, b, out int n) || n != 8) return null;
        long sekunden = BinaryPrimitives.ReadInt64LittleEndian(b);
        return sekunden is > 0 and < 315_537_897_599 ? new DateTimeOffset(DateTime.MinValue.AddSeconds(sekunden), TimeSpan.Zero) : null;
    }
}
