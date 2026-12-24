# Release Notes - v8.0.0

## Changes

### SPT 5.0 Update
- **Updated for SPT 5.0.x**: Tested on SPT 5.0.0 together with the Fika 3.0.0 server mod.
- **Not compatible with SPT 4.x**: Use v7.0.0 for SPT 4.1.x and v6.4.0 for SPT 4.0.11.

### Build
- The project now compiles against the SPT 5.0.0 server DLLs shipped in `lib/spt-5.0.0` (no NuGet packages exist for SPT 5.0 yet). `-p:SptLibPath=<SPT_Runtime>` still overrides them.

### Configuration
- No changes: `config/settings.json` and `config/items.json` keep the v7.0.0 defaults (MinLevel 5).

## Installation
1. Download the release.
2. Extract the archive into your SPT server root, so the mod ends up in `SPT_Runtime/user/mods/Priscilu_Origins_v2/`.
3. Start the server.

---
*Targeting SPT 5.0.x*
