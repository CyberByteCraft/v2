using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Helpers.Server;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Spt.Config;
using SPTarkov.Server.Core.Models.Spt.Mod;
using SPTarkov.Server.Core.Models.Spt.Tables;
using SPTarkov.Server.Core.Routers;
using System.Reflection;
using Path = System.IO.Path;

namespace PrisciluOrigins;

public record ModMetadata : IModMetadata
{
    public string ModGuid { get; init; } = "com.priscilu.origins";
    public string Name { get; init; } = "Priscilu_Origins_v2";
    public string Author { get; init; } = "Reis | Update/Contributor: Anigx";
    public List<string>? Contributors { get; init; } = ["Anigx"];
    public SemanticVersioning.Version Version { get; init; } = new("8.0.0");
    public SemanticVersioning.Range SptVersion { get; init; } = new("~5.0.0");
    public bool HasPrepatcher { get; init; } = false;
    public List<string>? Incompatibilities { get; init; } = [];
    public Dictionary<string, SemanticVersioning.Range>? ModDependencies { get; init; } = null;
    public string? Url { get; init; } = "https://github.com/Anigx/Priscilu_Origins_v2";
    public string License { get; init; } = "MIT";
}

/// <summary>
/// Registriert den Trader Priscilu beim Server. Läuft vor dem Laden der Profile und vor den
/// Trader-Callbacks (Assort-Reset), damit der Trader bei Spielstart vollständig vorhanden ist.
/// </summary>
[Injectable(InjectionType.Singleton, TypePriority = OnLoadOrder.TraderRegistration)]
public class PrisciluOriginsMod(
    ModHelper modHelper,
    ImageRouter imageRouter,
    ISptLogger<PrisciluOriginsMod> logger,
    TraderConfig traderConfig,
    RagfairConfig ragfairConfig,
    TradersTable tradersTable,
    LocaleTable localeTable,
    AddCustomTraderHelper addCustomTraderHelper)
    : IOnLoad
{
    // Währungen (Item-Templates)
    private const string Roubles = "5449016a4bdc2d6f028b456f";
    private const string Dollars = "5696686a4bdc2da3298b456a";
    private const string Euros = "569668774bdc2da2298b4568";

    public Task OnLoadAsync(CancellationToken cancellationToken)
    {
        var pathToMod = modHelper.GetAbsolutePathToModFolder(Assembly.GetExecutingAssembly());

        PrisciluLogger.Init(pathToMod);
        PrisciluLogger.Log("Mod OnLoadAsync started.");

        var traderBase = modHelper.GetJsonDataFromFile<TraderBase>(pathToMod, "data/base.json");
        var assort = modHelper.GetJsonDataFromFile<TraderAssort>(pathToMod, "data/assort.json");
        var traderImagePath = Path.Combine(pathToMod, "data", "Priscilu_Origins.jpg");

        var config = new Config.PrisciluConfig(pathToMod, localeTable);
        config.LoadOrGenerate(traderBase, assort);

        PrisciluLogger.IsDebugEnabled = config.Settings.DebugLogging;
        if (PrisciluLogger.IsDebugEnabled)
        {
            PrisciluLogger.LogDebug("Debug Mode Enabled. Config Loaded.");
            PrisciluLogger.LogDebug($"  MinLevel: {config.Settings.MinLevel}");
            PrisciluLogger.LogDebug($"  UnlockedByDefault: {config.Settings.UnlockedByDefault}");
            PrisciluLogger.LogDebug($"  UnlimitedStock: {config.Settings.UnlimitedStock}");
            PrisciluLogger.LogDebug($"  RandomizeStock: {config.Settings.RandomizeStockAvailable} (Chance: {config.Settings.OutOfStockChance}%)");
            PrisciluLogger.LogDebug($"  PriceMultiplier: {config.Settings.PriceMultiplier}");
        }

        // Level & Unlock
        traderBase.UnlockedByDefault = config.Settings.UnlockedByDefault;
        if (traderBase.LoyaltyLevels?.Count > 0)
        {
            traderBase.LoyaltyLevels[0].MinLevel = config.Settings.MinLevel;
        }

        // Versicherung: der Koeffizient liegt pro Loyalitätsstufe
        foreach (var level in traderBase.LoyaltyLevels ?? [])
        {
            level.InsurancePriceCoefficient = config.Settings.InsurancePriceCoef;
        }

        if (traderBase.Repair != null)
        {
            traderBase.Repair.Quality = config.Settings.RepairQuality;
        }

        if (!config.Settings.UnlockedByDefault)
        {
            TraderUnlockService.EnableLevelLock = true;
            TraderUnlockService.ForceUnlock = false;
            TraderUnlockService.MinLevelRequired = config.Settings.MinLevel;
            PrisciluLogger.Log($"Level-based unlock enabled. Required level: {config.Settings.MinLevel}");
        }
        else
        {
            TraderUnlockService.EnableLevelLock = false;
            TraderUnlockService.ForceUnlock = true;
            PrisciluLogger.Log("Trader unlocked by default (ForceUnlock active).");
        }

        // Preis-Overrides aus config/items.json
        foreach (var priceConfig in config.Prices)
        {
            foreach (var item in assort.Items)
            {
                if (item.ParentId != "hideout" || item.Template.ToString() != priceConfig.TplId)
                {
                    continue;
                }

                if (!assort.BarterScheme.TryGetValue(item.Id, out var schemes) || schemes.Count == 0 || schemes[0].Count == 0)
                {
                    continue;
                }

                var scheme = schemes[0][0];
                scheme.Count = priceConfig.Price;

                var currencyTpl = priceConfig.Currency switch
                {
                    "USD" => Dollars,
                    "EUR" => Euros,
                    "RUB" => Roubles,
                    _ => null // unbekannt/OTHER: Original behalten
                };

                if (currencyTpl != null)
                {
                    scheme.Template = currencyTpl;
                }
            }
        }

        // Avatar
        var avatarRoute = (traderBase.Avatar ?? string.Empty)
            .Replace(".png", "").Replace(".jpg", "").Replace(".jpeg", "");
        imageRouter.AddRoute(avatarRoute, traderImagePath);

        // Flohmarkt-Sichtbarkeit
        if (config.Settings.AddTraderToFleaMarket)
        {
            ragfairConfig.Traders.TryAdd(traderBase.Id, true);
        }
        else
        {
            ragfairConfig.Traders.Remove(traderBase.Id);
        }

        ApplyStockSettings(config, assort);
        ApplyPriceMultiplier(config, assort);

        // Restock-Timer
        var restockTime = Random.Shared.Next(config.Settings.TraderRefreshMin, config.Settings.TraderRefreshMax);
        PrisciluLogger.Log($"Setting trader restock timer to {restockTime} seconds.");
        addCustomTraderHelper.SetTraderUpdateTime(traderConfig, traderBase, restockTime, restockTime);
        traderBase.NextResupply = (int)(DateTimeOffset.UtcNow.ToUnixTimeSeconds() + restockTime);

        // In die Datenbank eintragen
        if (!addCustomTraderHelper.AddTraderToDb(tradersTable, traderBase, assort))
        {
            logger.Warning($"[Priscilu_Origins] Trader {traderBase.Id} existiert bereits in der Datenbank - Registrierung übersprungen.");
        }

        var localeFirstName = traderBase.Nickname ?? traderBase.Name ?? "Priscilu";
        addCustomTraderHelper.AddTraderToLocales(localeTable, traderBase, localeFirstName, string.Empty);

        logger.Info($"[Priscilu_Origins] Trader registriert: {traderBase.Nickname} ({traderBase.Id}), {assort.Items.Count} Assort-Items, Restock {restockTime}s.");
        return Task.CompletedTask;
    }

    private void ApplyStockSettings(Config.PrisciluConfig config, TraderAssort assort)
    {
        if (!config.Settings.RandomizeStockAvailable && !config.Settings.UnlimitedStock)
        {
            return;
        }

        PrisciluLogger.LogDebug("Starting Stock Manipulation...");
        var itemsToRemove = new HashSet<MongoId>();
        var removedNames = new List<string>();
        var modifiedCount = 0;
        var english = EnglishLocale();

        foreach (var item in assort.Items)
        {
            if (item.ParentId != "hideout")
            {
                continue;
            }

            if (config.Settings.RandomizeStockAvailable && Random.Shared.Next(0, 100) < config.Settings.OutOfStockChance)
            {
                itemsToRemove.Add(item.Id);
                var name = ItemName(english, item);
                removedNames.Add($"{name} ({item.Id})");
                PrisciluLogger.LogDebug($"[Random Stock] removing: {name} ({item.Id})");
                continue;
            }

            if (item.Upd == null)
            {
                continue;
            }

            if (config.Settings.UnlimitedStock)
            {
                item.Upd.UnlimitedCount = true;
                item.Upd.StackObjectsCount = 999999;
                if (item.Upd.BuyRestrictionMax > 0)
                {
                    item.Upd.BuyRestrictionMax = 9999;
                    item.Upd.BuyRestrictionCurrent = 0;
                }
            }
            else
            {
                item.Upd.UnlimitedCount = false;
                item.Upd.StackObjectsCount = 100;
            }

            modifiedCount++;
        }

        PrisciluLogger.LogDebug($"Total items modified for Stock setting: {modifiedCount}");

        if (itemsToRemove.Count == 0)
        {
            PrisciluLogger.LogDebug("No items removed by randomization this turn.");
            return;
        }

        // Wurzel-Angebote samt Kindern (Attachments) entfernen
        assort.Items.RemoveAll(x => itemsToRemove.Contains(x.Id) || (x.ParentId != null && MongoId.IsValidMongoId(x.ParentId) && itemsToRemove.Contains(new MongoId(x.ParentId))));
        foreach (var id in itemsToRemove)
        {
            assort.BarterScheme.Remove(id);
            assort.LoyalLevelItems.Remove(id);
        }

        PrisciluLogger.Log($"[Stock] Removed {itemsToRemove.Count} offers due to randomization.");
        PrisciluLogger.LogDebug($"Removed Items:\n  {string.Join("\n  ", removedNames)}");
    }

    private void ApplyPriceMultiplier(Config.PrisciluConfig config, TraderAssort assort)
    {
        if (Math.Abs(config.Settings.PriceMultiplier - 1.0) <= 0.001)
        {
            return;
        }

        PrisciluLogger.LogDebug($"Applying Price Multiplier {config.Settings.PriceMultiplier}...");
        var itemMap = assort.Items.ToDictionary(x => x.Id, x => x);
        var english = EnglishLocale();
        var changedCount = 0;

        foreach (var (itemId, schemeList) in assort.BarterScheme)
        {
            foreach (var schemeSubList in schemeList)
            {
                foreach (var component in schemeSubList)
                {
                    if (!component.Count.HasValue)
                    {
                        continue;
                    }

                    var oldPrice = component.Count.Value;
                    component.Count = Math.Round(oldPrice * config.Settings.PriceMultiplier);

                    var name = itemMap.TryGetValue(itemId, out var item) ? ItemName(english, item) : itemId.ToString();
                    PrisciluLogger.LogDebug($"  Price adjust: {oldPrice} -> {component.Count} | {name} ({itemId})");
                    changedCount++;
                }
            }
        }

        PrisciluLogger.Log($"[Pricing] Applied Global Price Multiplier: {config.Settings.PriceMultiplier} to {changedCount} items.");
    }

    private Dictionary<string, string>? EnglishLocale()
        => localeTable.Global.TryGetValue("en", out var lazy) ? lazy.Value : null;

    private static string ItemName(Dictionary<string, string>? english, Item item)
    {
        var tpl = item.Template.ToString();
        return english != null && english.TryGetValue($"{tpl} Name", out var name) ? name : item.Id.ToString();
    }
}
