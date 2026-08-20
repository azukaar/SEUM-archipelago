# SEUM Archipelago

An [Archipelago](https://archipelago.gg) world and client mod for
**SEUM: Speedrunners from Hell**.

<p>
<a href="https://discord.gg/kT9mGC6djE"><img src="https://img.shields.io/badge/Discord-Join%20us-5865F2?logo=discord&logoColor=white&style=for-the-badge" alt="Join our Discord"></a>
</p>

Every campaign level (except F1-1 Labyrinth) is locked until its `... Unlock`
item is received. Checks are sent for beating each level's silver time (the
game's own definition of completing a level), finding hidden beer cans,
claiming peak flags, and — optionally — beating gold times. Beat F9-1 S(A)TAN
to win.

## Contents

- `seum/` — the Archipelago world (also packaged as `seum.apworld`)
- `seum-client/` — the BepInEx client mod source (C#)
- `release/` — packaged releases: `seum.apworld` + `seum-archipelago-client.zip`
  (GitHub releases attach both; the client DLLs under `release/client/` are the
  prebuilt binaries, since building them needs the game's own DLLs)

## Installation

See [seum/docs/setup_en.md](seum/docs/setup_en.md). In short:

1. Put `seum.apworld` in your Archipelago `lib/worlds` (or `worlds/`) folder.
2. Install BepInEx 5.4.x into the game folder, copy the client DLLs from the
   release bundle into `BepInEx/plugins/seum-archipelago/`.
3. Launch the game, edit `BepInEx/config/dev.seum.archipelago.cfg`
   (host, slot name, password), restart.

Works on Linux and Windows (the mod targets .NET Standard 2.0 and the game
runs the same Unity mono runtime on both).

## Options

```yaml
SEUM Speedrunners from Hell:
  beer_check: true     # a check per level for finding its hidden beer can
  gold_check: false    # a check per level for beating its gold (uber skull) time
```

## Building the client

```
cd seum-client
dotnet build -c Release \
  -p:SeumManaged="<game folder>/Seum_Data/Managed" \
  -p:BepInExCore="<bepinex folder>/BepInEx/core"
```

The mod DLL and its dependencies (`Archipelago.MultiClient.Net.dll`,
`Newtonsoft.Json.dll`) land in `bin/Release/`.

