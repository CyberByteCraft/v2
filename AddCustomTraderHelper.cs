using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Spt.Config;
using SPTarkov.Server.Core.Models.Spt.Tables;

namespace PrisciluOrigins;

[Injectable(InjectionType.Singleton)]
public class AddCustomTraderHelper
{
    /// <summary>
    /// Setzt (oder ersetzt) die Restock-Zeit des Traders in der TraderConfig.
    /// </summary>
    public void SetTraderUpdateTime(TraderConfig traderConfig, TraderBase baseJson, int refreshTimeSecondsMin, int refreshTimeSecondsMax)
    {
        traderConfig.UpdateTime.RemoveAll(x => x.TraderId == baseJson.Id);

        traderConfig.UpdateTime.Add(new UpdateTime
        {
            TraderId = baseJson.Id,
            Seconds = new MinMax<int>(refreshTimeSecondsMin, refreshTimeSecondsMax)
        });
    }

    /// <summary>
    /// Trägt den Trader in die Traders-Tabelle ein. Gibt false zurück, wenn die ID schon belegt ist.
    /// </summary>
    public bool AddTraderToDb(TradersTable tradersTable, TraderBase traderDetailsToAdd, TraderAssort assort)
    {
        var traderDataToAdd = new Trader
        {
            Assort = assort,
            Base = traderDetailsToAdd,
            QuestAssort = new()
            {
                { "Started", new() },
                { "Success", new() },
                { "Fail", new() }
            },
            Dialogue = []
        };

        return tradersTable.TryAdd(traderDetailsToAdd.Id, traderDataToAdd);
    }

    /// <summary>
    /// Ergänzt Name/Ort/Beschreibung des Traders in allen Sprachen.
    /// </summary>
    public void AddTraderToLocales(LocaleTable localeTable, TraderBase baseJson, string firstName, string description)
    {
        var newTraderId = baseJson.Id;
        var fullName = baseJson.Name;
        var nickName = baseJson.Nickname;
        var location = baseJson.Location;

        foreach (var (_, lazyLocale) in localeTable.Global)
        {
            lazyLocale.AddTransformer(localeData =>
            {
                if (localeData == null)
                {
                    return localeData;
                }

                localeData.TryAdd($"{newTraderId} FullName", fullName ?? firstName);
                localeData.TryAdd($"{newTraderId} FirstName", firstName);
                localeData.TryAdd($"{newTraderId} Nickname", nickName ?? firstName);
                localeData.TryAdd($"{newTraderId} Location", location ?? string.Empty);
                localeData.TryAdd($"{newTraderId} Description", description);
                return localeData;
            });
        }
    }
}
