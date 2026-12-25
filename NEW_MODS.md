# Adding new mods

These are the project references that you should add:

```xml
<ItemGroup>
    <Reference Include="VintagestoryAPI">
        <HintPath>$(VINTAGE_STORY)/VintagestoryAPI.dll</HintPath>
        <Private>false</Private>
    </Reference>
    <Reference Include="VSSurvivalMod">
        <HintPath>$(VINTAGE_STORY)/Mods/VSSurvivalMod.dll</HintPath>
        <Private>False</Private>
    </Reference>
    <Reference Include="VSEssentials">
        <HintPath>$(VINTAGE_STORY)/Mods/VSEssentials.dll</HintPath>
        <Private>False</Private>
    </Reference>
    <Reference Include="VSCreativeMod">
        <HintPath>$(VINTAGE_STORY)/Mods/VSCreativeMod.dll</HintPath>
        <Private>False</Private>
    </Reference>
    <Reference Include="Newtonsoft.Json">
        <HintPath>$(VINTAGE_STORY)/Lib/Newtonsoft.Json.dll</HintPath>
        <Private>False</Private>
    </Reference>
    <Reference Include="0Harmony">
        <HintPath>$(VINTAGE_STORY)/Lib/0Harmony.dll</HintPath>
        <Private>False</Private>
    </Reference>
    <Reference Include="VintagestoryLib">
        <HintPath>$(VINTAGE_STORY)/VintagestoryLib.dll</HintPath>
        <Private>false</Private>
    </Reference>
    <Reference Include="protobuf-net">
        <HintPath>$(VINTAGE_STORY)/Lib/protobuf-net.dll</HintPath>
        <Private>False</Private>
    </Reference>
    <Reference Include="cairo-sharp">
        <HintPath>$(VINTAGE_STORY)/Lib/cairo-sharp.dll</HintPath>
        <Private>False</Private>
    </Reference>
    <Reference Include="Microsoft.Data.Sqlite">
        <HintPath>$(VINTAGE_STORY)/Lib/Microsoft.Data.Sqlite.dll</HintPath>
        <Private>False</Private>
    </Reference>
</ItemGroup>
```

But then in Rider remove the unused ones: `Open Project Node / Dependencies / Right Click / Refactor This / Remove Unused References`

## Choosing `side` in modinfo.json

**Don't make a mod `Universal` if it also has to work for players on servers without it.** Keep it `Client`, and put the
server part in a separate `Server` mod.

What a client does with its own copy of a mod when it joins a server:

| Client's mod | Server doesn't have it | Server has the same version | Server has another version |
|---|---|---|---|
| `Client` | works | (servers don't announce `Client` mods) | (servers don't announce `Client` mods) |
| `Universal`, `requiredOnServer: false`, `requiredOnClient: false` | works | works | **disabled, without telling the player** |
| `Universal`, both required (the default) | disabled | works | can't join: the game says which version is missing |

- "Disabled" also takes out every mod that depends on it.
- The version check goes by mod ID and looks at the server's side only. So publishing a client-only mod as `Universal` later
  also disables the old `Client` versions players still have, on every server that installs the new one.
- Servers only announce `Universal` mods. A `Server` mod is never compared with anything on the client, so its version doesn't
  matter and it can't disable anything.
- `Universal` with both required is right for mods that add blocks, items or entities: both sides need the same version anyway.
- Single player doesn't do any of this.

### A client mod with an optional server part

[TranslocatorNavigatorMod](TranslocatorNavigatorMod) (`Client`) and Map Sharing, [CenterMapMod](CenterMapMod) (`Server`), do it
this way:

- Both register the same network channel. The packets and the channel are one source file (`SharePackets.cs`), compiled into both
  mods with `<Compile Include="..\..." LinkBase="Shared"/>`, so neither needs the other installed.
- The game numbers messages in the order they are registered. Only add new ones at the end, as the two mods can be of different
  ages.
- The client checks `channel.Connected` before sending; it is false on servers without the server part, and sending then throws.
- Someone who hosts from their own game needs both mods.

One mod can't hold both parts without being `Universal`: the game doesn't start the code of a `Server` mod on the client or the other
way round. Map Sharing was `Universal` until 1.0.2, when it was called Center Map; its client part moved to the Navigator for this reason.

### Where this comes from

Game version 1.22.7: `SystemModHandler.OnServerIdentificationReceived` (client) and `ServerMain.CreatePacketIdentification` (server)
in `VintagestoryLib.dll`. Checked by running that client code on the built zips against made-up server mod lists. Check again
after a major game update.
