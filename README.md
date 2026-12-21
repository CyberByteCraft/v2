# Priscilu_Origins (v2)

Server-side trader mod for SPT 4.1.x (tested with SPT 4.1.7).

## Overview
Priscilu_Origins adds a custom trader with a large assortment and custom avatar. This repository contains the C# source code used to build the server mod for SPT 4.1.x.

> **Upgrading from 6.x?** Version 7.0.0 is a port to the SPT 4.1 server API and is **not** compatible with SPT 4.0.x. Use the 6.x releases for SPT 4.0.11.

## Requirements
- SPT 4.1.x (server), tested with 4.1.7
- .NET 10 SDK (for building)
- Windows or Linux (the SPT server also runs in Docker on Linux)

## Build (Release)
1) Open a terminal in the repo folder.
2) Build the mod:

```powershell
# from repo root

dotnet build -c Release
```

The build output will be placed in:

```
bin\Release\
```

To build against the exact DLLs of your own server (e.g. a local SPT build that is newer than the
NuGet packages), point `SptLibPath` at the folder containing `SPTarkov.Server.Core.dll`:

```bash
dotnet build -c Release -p:SptLibPath=/path/to/SPT_Runtime
```

## Install
1) Close the SPT server.
2) Copy the build output folder into your SPT user mods folder:

```
<SPT>\user\mods\Priscilu_Origins
```

After copy, the folder should contain:

- Priscilu_Origins.dll
- package.json
- data\base.json
- data\assort.json
- data\Priscilu_Origins.jpg
- config\settings.json
- config\items.json

3) Start the SPT server.

## Packaged layout (Priscilu_Origins_v2)
The release ZIP uses the SPT 4.1 server layout so you can extract it directly into your SPT server root:

```
SPT_Runtime\user\mods\Priscilu_Origins_v2\
```

Contents are the same as the normal install, just nested under the full SPT path.

## Troubleshooting
- If the server logs show missing soft armor inserts, ensure the assort.json uses the exact slot names from the SPT item templates (case-sensitive):
  - Soft_armor_front
  - Soft_armor_back
  - Soft_armor_left
  - soft_armor_right
note for later

## Credits
- Original author: Reis
- Update/Maintenance: CyberByteCraft

## Special Thanks
And a special thank you to Reis for the foundational work.

## Version
- Mod: 7.0.0
- Targets: SPT ~4.1.0
