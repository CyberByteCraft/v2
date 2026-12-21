# Release Notes - v7.0.0

## Port to SPT 4.1 (Tunga)

This release ports the mod to the SPT 4.1 server API. It is **not** compatible with SPT 4.0.x anymore.
Tested against SPT 4.1.7 (server running with the Fika server mod loaded).

### API migration
- Mod metadata now implements `IModMetadata` (new `HasPrepatcher`, `SptVersion` `~4.1.0`).
- `IOnLoad.OnLoad()` became `OnLoadAsync(CancellationToken)`.
- `ConfigServer`, `DatabaseServer` and `DatabaseService` no longer exist: `TraderConfig`, `RagfairConfig`,
  `TradersTable` and `LocaleTable` are injected directly.
- IDs are `MongoId` instead of `string`; reflection-based template/ID lookups were replaced by typed access.
- Load order uses `OnLoadOrder.TraderRegistration` (trader) and `OnLoadOrder.SaveCallbacks + 1` (unlock service,
  after the profiles are loaded).
- Target framework is now .NET 10.

### Fixes
- Insurance coefficient is set directly on every loyalty level (reflection workaround removed).
- `UnlockedByDefault = true` now really unlocks the trader for already existing profiles
  (the force-unlock path was never reached before).

### Build
- `dotnet build -c Release -p:SptLibPath=<SPT_Runtime>` builds against your server DLLs instead of NuGet.
- CI uses .NET 10.

## Installation
1. Download the release.
2. Copy the `Priscilu_Origins_v2` folder into your `<SPT-Server>/user/mods/` directory.
3. Start the server.

---
*Targeting SPT 4.1.x*
