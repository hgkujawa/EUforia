using EUforia.Core;
using Windows.ApplicationModel;
using Windows.Services.Store;
using Windows.System;

namespace EUforia;

/// <summary>Fragt den Microsoft Store nach einer neueren Version. Das geht nur in der Version, die aus dem Store kommt.</summary>
internal static class StoreUpdates
{
    private const string ProductId = "9NZRF0BLRSKH";

    public static bool Available
    {
        get
        {
#if DEBUG
            if (Pretend) return true;
#endif
#if STORE
            try { return Package.Current.SignatureKind == PackageSignatureKind.Store; }
            catch (Exception) { return false; }
#else
            return false;
#endif
        }
    }

#if DEBUG
    // --update tut im Demo-Modus so, als gäbe es im Store eine neuere Version.
    private static bool Pretend => Source.Demo && Environment.GetCommandLineArgs().Contains("--update");
#endif

    public static async Task<bool> CheckAsync()
    {
        if (!Available) return false;
#if DEBUG
        if (Pretend) return true;
#endif
        return (await StoreContext.GetDefault().GetAppAndOptionalStorePackageUpdatesAsync()).Count > 0;
    }

    /// <summary>Öffnet die Seite von EUforia im Store, dort steht der Knopf zum Aktualisieren.</summary>
    public static async Task OpenStoreAsync() => await Launcher.LaunchUriAsync(new($"ms-windows-store://pdp/?ProductId={ProductId}"));
}
