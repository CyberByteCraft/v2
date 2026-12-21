using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Profile;
using SPTarkov.Server.Core.Servers;

namespace PrisciluOrigins;

/// <summary>
/// Schaltet den Trader für Profile frei, sobald das Mindestlevel erreicht ist ("Live"-Unlock per Timer),
/// bzw. erzwingt die Freischaltung für bestehende Profile, wenn UnlockedByDefault aktiv ist.
/// Läuft nach dem Laden der Profile (SaveCallbacks).
/// </summary>
[Injectable(InjectionType.Singleton, TypePriority = OnLoadOrder.SaveCallbacks + 1)]
public class TraderUnlockService(
    ISptLogger<TraderUnlockService> logger,
    SaveServer saveServer) : IOnLoad, IDisposable
{
    public static readonly MongoId PrisciluTraderId = new("6748adca5c70634464b214a8");

    // Wird vom Hauptmod gesetzt
    public static int MinLevelRequired { get; set; } = 1;
    public static bool EnableLevelLock { get; set; } = false;
    public static bool ForceUnlock { get; set; } = false;

    private Timer? _timer;

    public Task OnLoadAsync(CancellationToken cancellationToken)
    {
        if (EnableLevelLock)
        {
            PrisciluLogger.Log($"Unlock Service Active. Required Level: {MinLevelRequired}");
            CheckAllProfiles();

            _timer = new Timer(_ => CheckAllProfiles(), null, TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(10));
        }
        else if (ForceUnlock)
        {
            PrisciluLogger.Log("Forcing Unlock for all profiles (UnlockedByDefault).");
            CheckAllProfiles();
        }

        return Task.CompletedTask;
    }

    public void Dispose()
    {
        _timer?.Dispose();
        _timer = null;
    }

    public void CheckAllProfiles()
    {
        if (!EnableLevelLock && !ForceUnlock)
        {
            return;
        }

        try
        {
            foreach (var (sessionId, profile) in saveServer.GetProfiles())
            {
                CheckAndUnlockTrader(sessionId, profile);
            }
        }
        catch (Exception ex)
        {
            PrisciluLogger.Log($"Error checking profiles: {ex.Message}");
        }
    }

    public void CheckAndUnlockTrader(MongoId sessionId, SptProfile profile)
    {
        try
        {
            var pmc = profile.CharacterData?.PmcData;
            if (pmc?.TradersInfo == null || !pmc.TradersInfo.TryGetValue(PrisciluTraderId, out var traderInfo) || traderInfo == null)
            {
                return;
            }

            if (traderInfo.Unlocked == true)
            {
                return;
            }

            var playerLevel = pmc.Info?.Level ?? 0;
            if (!ForceUnlock && playerLevel < MinLevelRequired)
            {
                return;
            }

            traderInfo.Unlocked = true;
            var msg = ForceUnlock
                ? $"FORCE UNLOCK: Session {sessionId} (Level {playerLevel}) unlocked."
                : $"LIVE UNLOCK: Session {sessionId} reached Level {playerLevel}. UNLOCKED!";
            logger.Info($"[Priscilu_Origins] {msg}");
            PrisciluLogger.Log(msg);
        }
        catch (Exception ex)
        {
            PrisciluLogger.Log($"EXCEPTION in Unlock: {ex.Message}");
        }
    }
}
