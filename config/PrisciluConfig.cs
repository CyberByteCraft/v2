using System;
using System.Collections.Generic;
using System.Text.Json;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Spt.Tables;
using System.Linq;
using Path = System.IO.Path; // [FIX] Ambiguity

namespace PrisciluOrigins.Config;

public class PrisciluConfig
{
    private readonly string _modPath;
    private readonly string _configDir;
    private readonly string _settingsPath;
    private readonly string _pricesPath;
    
    private readonly LocaleTable _localeTable;

    public SettingsConfig Settings { get; private set; } = new();
    public List<PriceConfigItem> Prices { get; private set; } = new();

    public PrisciluConfig(string modPath, LocaleTable localeTable)
    {
        _modPath = modPath;
        _localeTable = localeTable;
        _configDir = Path.Combine(_modPath, "config");
        _settingsPath = Path.Combine(_configDir, "settings.json");
        _pricesPath = Path.Combine(_configDir, "items.json");
    }

    public void LoadOrGenerate(TraderBase baseJson, TraderAssort assortJson)
    {
        if (!Directory.Exists(_configDir))
        {
            Directory.CreateDirectory(_configDir);
        }

        LoadOrGenerateSettings(baseJson);
        LoadOrGeneratePrices(assortJson);
    }

    private void LoadOrGenerateSettings(TraderBase baseJson)
    {
        if (File.Exists(_settingsPath))
        {
            try
            {
                var json = File.ReadAllText(_settingsPath);
                var options = new JsonSerializerOptions 
                { 
                    ReadCommentHandling = JsonCommentHandling.Skip,
                    AllowTrailingCommas = true,
                    PropertyNameCaseInsensitive = true
                };
                Settings = JsonSerializer.Deserialize<SettingsConfig>(json, options) ?? new SettingsConfig();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Priscilu] Error loading settings.json: {ex.Message}");
            }
        }
        else
        {
            Settings = new SettingsConfig
            {
                MinLevel = baseJson.LoyaltyLevels?.FirstOrDefault()?.MinLevel ?? 1,
                UnlockedByDefault = baseJson.UnlockedByDefault ?? false,
                
                TraderRefreshMin = 1800,
                TraderRefreshMax = 3600,
                AddTraderToFleaMarket = true,
                InsurancePriceCoef = 25,
                RepairQuality = 0.8,

                RandomizeStockAvailable = true,
                OutOfStockChance = 15,
                UnlimitedStock = false,
                PriceMultiplier = 1.0,

                DebugLogging = false
            };
            SaveJson(_settingsPath, Settings);
        }
    }

    private void LoadOrGeneratePrices(TraderAssort assortJson)
    {
        if (File.Exists(_pricesPath))
        {
            try
            {
                var json = File.ReadAllText(_pricesPath);
                Prices = JsonSerializer.Deserialize<List<PriceConfigItem>>(json) ?? new List<PriceConfigItem>();
                PrisciluLogger.LogDebug($"Loaded {Prices.Count} custom price entries from items.json");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Priscilu] Error loading items.json: {ex.Message}");
                PrisciluLogger.Log($"Error loading items.json: {ex.Message}");
            }
        }
        else
        {
            PrisciluLogger.LogDebug("items.json not found. Generating default prices from assort...");
            Prices = new List<PriceConfigItem>();
            // [FIX] Locale handling re-enabled for "en"
            var locales = _localeTable.Global.TryGetValue("en", out var lazyEn) ? lazyEn.Value : null;
            int generatedCount = 0;

            foreach (var item in assortJson.Items)
            {
                if (item.ParentId == "hideout")
                {
                    // Find price
                    if (!assortJson.BarterScheme.TryGetValue(item.Id, out var schemeList)) continue;
                    if (schemeList == null || schemeList.Count == 0 || schemeList[0].Count == 0) continue;

                    var scheme = schemeList[0][0]; // Assuming first scheme, first component

                    var tpl = item.Template.ToString();

                    // Try to find name in locales
                    var itemName = tpl;
                    if (locales != null && locales.TryGetValue($"{tpl} Name", out var nameVal))
                    {
                        itemName = nameVal;
                    }

                    Prices.Add(new PriceConfigItem
                    {
                        TplId = tpl,
                        ItemName = itemName,
                        Price = scheme.Count ?? 0, 
                        Currency = scheme.Template.ToString() == "5449016a4bdc2d6f028b456f" ? "RUB" : 
                                   scheme.Template.ToString() == "5696686a4bdc2da3298b456a" ? "USD" : 
                                   scheme.Template.ToString() == "569668774bdc2da2298b4568" ? "EUR" : "OTHER"
                    });
                    generatedCount++;
                }
            }
            
            Prices = Prices.OrderBy(x => x.ItemName).ToList();

            SaveJson(_pricesPath, Prices);
            PrisciluLogger.Log($"Generated items.json with {generatedCount} entries.");
        }
    }

    private void SaveJson<T>(string path, T data)
    {
        var options = new JsonSerializerOptions 
        { 
            WriteIndented = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true
        };
        try 
        {
            File.WriteAllText(path, JsonSerializer.Serialize(data, options));
        }
        catch (Exception ex)
        {
             // Fallback or logging if write fails
             Console.WriteLine($"[Priscilu] Failed to save config: {ex.Message}");
        }
    }
}
