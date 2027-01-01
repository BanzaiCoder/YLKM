using System.Security.Cryptography;
using System.Text;
using Android.App;
using Android.Content;
using Android.Hardware.Biometrics;
using Android.OS;
using Android.Security.Keystore;
using Java.Lang;
using Java.Security;
using Javax.Crypto;
using Javax.Crypto.Spec;
using Ylkm.Core;
using Ylkm.Core.Speicherung;
using Ylkm.UI.Dienste;
using static Ylkm.Core.Sprache;

namespace Ylkm.Android;

/// <summary>
/// Je Tresor ein eigener Schlüssel im Schlüsselspeicher des Geräts. Er verlässt die Sicherheitshardware nie, arbeitet nur
/// unmittelbar nach einem Fingerabdruck und wird ungültig, sobald jemand einen weiteren Finger hinterlegt.
/// </summary>
internal sealed class AndroidFingerabdruck(Func<Activity?> aktivitaet) : IFingerabdruck
{
    private const string Speicherart = "AndroidKeyStore", Verfahren = "AES/GCM/NoPadding";
    private const int IvLaenge = 12, TagBits = 128;
    private const int NurStark = (int)BiometricManagerAuthenticators.BiometricStrong;

    private static string Kennung(string ort) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(ort)));
    private static string Schluesselname(string ort) => "ylkm-finger-" + Kennung(ort);
    private static string Datei(string ort) => Path.Combine(AndroidGeraet.Kontext.NoBackupFilesDir!.AbsolutePath, "Fingerabdruck", Kennung(ort));

    public bool Verfuegbar
    {
        get
        {
            try
            {
                return AndroidGeraet.Kontext.GetSystemService(Context.BiometricService) is BiometricManager sensor
                    && sensor.CanAuthenticate(NurStark) == BiometricCode.Success;
            }
            catch (Java.Lang.Exception) { return false; }
        }
    }

    public bool Eingerichtet(string ort) => File.Exists(Datei(ort));

    public async Task<bool> EinrichtenAsync(string ort, byte[] schluessel)
    {
        Entfernen(ort);
        Cipher chiffre;
        try
        {
            var erzeuger = KeyGenerator.GetInstance(KeyProperties.KeyAlgorithmAes, Speicherart)!;
            erzeuger.Init(new KeyGenParameterSpec.Builder(Schluesselname(ort), KeyStorePurpose.Encrypt | KeyStorePurpose.Decrypt)
                .SetBlockModes(KeyProperties.BlockModeGcm)!.SetEncryptionPaddings(KeyProperties.EncryptionPaddingNone)!.SetKeySize(256)!
                .SetUserAuthenticationRequired(true)!.SetUserAuthenticationParameters(0, (int)KeyPropertiesAuthType.BiometricStrong)!
                .SetInvalidatedByBiometricEnrollment(true)!.Build());
            chiffre = Cipher.GetInstance(Verfahren)!;
            chiffre.Init(Javax.Crypto.CipherMode.EncryptMode, erzeuger.GenerateKey()!);
        }
        catch (Java.Lang.Exception e) { throw Fehler(e); }

        if (await FragenAsync(chiffre, Texte.EinrichtenTitel) is not { } frei)
        {
            Entfernen(ort);
            return false;
        }
        try
        {
            frei.UpdateAAD(Encoding.UTF8.GetBytes(ort));
            byte[] daten = [.. frei.GetIV()!, .. frei.DoFinal(schluessel)!];
            Directory.CreateDirectory(Path.GetDirectoryName(Datei(ort))!);
            Dateihilfe.SicherSchreiben(Datei(ort), daten);
            return true;
        }
        catch (Java.Lang.Exception e)
        {
            Entfernen(ort);
            throw Fehler(e);
        }
    }

    public async Task<byte[]?> LesenAsync(string ort)
    {
        Cipher chiffre;
        byte[] daten;
        try
        {
            daten = File.ReadAllBytes(Datei(ort));
            var speicher = KeyStore.GetInstance(Speicherart)!;
            speicher.Load(null);
            if (daten.Length <= IvLaenge + TagBits / 8 || speicher.GetKey(Schluesselname(ort), null) is not { } eigener) throw new KeyPermanentlyInvalidatedException();
            chiffre = Cipher.GetInstance(Verfahren)!;
            chiffre.Init(Javax.Crypto.CipherMode.DecryptMode, eigener, new GCMParameterSpec(TagBits, daten, 0, IvLaenge));
        }
        catch (Java.Lang.Exception e) when (e is KeyPermanentlyInvalidatedException or UnrecoverableKeyException)
        {
            Entfernen(ort);
            throw new TresorException(Texte.Ungueltig);
        }
        catch (Java.Lang.Exception e) { throw Fehler(e); }

        if (await FragenAsync(chiffre, Texte.OeffnenTitel) is not { } frei) return null;
        try
        {
            frei.UpdateAAD(Encoding.UTF8.GetBytes(ort));
            return frei.DoFinal(daten, IvLaenge, daten.Length - IvLaenge);
        }
        catch (Java.Lang.Exception)
        {
            Entfernen(ort);
            throw new TresorException(Texte.Ungueltig);
        }
    }

    public void Entfernen(string ort)
    {
        Dateihilfe.VersuchenZuLoeschen(Datei(ort));
        try
        {
            var speicher = KeyStore.GetInstance(Speicherart)!;
            speicher.Load(null);
            speicher.DeleteEntry(Schluesselname(ort));
        }
        catch (Java.Lang.Exception) { } // ohne die Datei ist der Schlüssel nutzlos
    }

    private static TresorException Fehler(Java.Lang.Exception e) => new(Texte.Unmoeglich, e);

    // ---- Systemdialog ----

    private Task<Cipher?> FragenAsync(Cipher chiffre, string titel)
    {
        if (aktivitaet() is not { } fenster) return Task.FromResult<Cipher?>(null);
        var antwort = new TaskCompletionSource<Cipher?>();
        var ausfuehrer = fenster.MainExecutor!;
        var frage = new BiometricPrompt.Builder(fenster)
            .SetTitle(titel)!
            .SetAllowedAuthenticators(NurStark)!
            .SetConfirmationRequired(false)!
            .SetNegativeButton(Texte.Abbrechen, ausfuehrer, new Abbruch(antwort))!
            .Build()!;
        frage.Authenticate(new BiometricPrompt.CryptoObject(chiffre), _abbruch = new CancellationSignal(), ausfuehrer, new Antwort(antwort));
        return antwort.Task;
    }

    private CancellationSignal? _abbruch;

    public void Abbrechen()
    {
        try { _abbruch?.Cancel(); }
        catch (Java.Lang.Exception) { } // schon beendet
        _abbruch = null;
    }

    private sealed class Abbruch(TaskCompletionSource<Cipher?> antwort) : Java.Lang.Object, IDialogInterfaceOnClickListener
    {
        public void OnClick(IDialogInterface? dialog, int which) => antwort.TrySetResult(null);
    }

    private sealed class Antwort(TaskCompletionSource<Cipher?> antwort) : BiometricPrompt.AuthenticationCallback
    {
        public override void OnAuthenticationSucceeded(BiometricPrompt.AuthenticationResult? ergebnis) => antwort.TrySetResult(ergebnis?.CryptoObject?.Cipher);

        public override void OnAuthenticationError(BiometricErrorCode code, ICharSequence? text)
        {
            // Zu viele Versuche: Der Grund soll in der Ansicht stehen, ein Abbruch nicht
            if (code is BiometricErrorCode.Lockout or BiometricErrorCode.LockoutPermanent) antwort.TrySetException(new TresorException(Texte.Gesperrt));
            else antwort.TrySetResult(null);
        }
    }

    private static class Texte
    {
        public static string EinrichtenTitel => T("Fingerabdruck bestätigen");
        public static string OeffnenTitel => T("Tresor öffnen");
        public static string Abbrechen => T("Abbrechen");
        public static string Ungueltig => T("Die Fingerabdrücke dieses Geräts wurden geändert. Bitte das Master-Passwort eingeben und die Anmeldung per Fingerabdruck unter „Mehr“ neu einschalten.");
        public static string Unmoeglich => T("Die Anmeldung per Fingerabdruck ist auf diesem Gerät gerade nicht möglich.");
        public static string Gesperrt => T("Zu viele Versuche. Bitte das Master-Passwort eingeben.");
    }
}
