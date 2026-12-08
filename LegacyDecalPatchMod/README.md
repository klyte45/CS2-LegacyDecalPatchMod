# Legacy Decal Patch

**Initial release** of a small code mod for **Cities: Skylines II 1.7+** that brings back **pre–1.7-style decal reception** on mesh decal layers the game no longer enables in the rendering pipeline.

## What changed in the game (1.7)

When batch materials are created, the game decides whether a mesh can receive **projected decals** (dirt, markings, mod decals, etc.) from each surface’s **decal layer mask**.

After the **1.7** update, that logic was tightened so only the **low three bits** of the mask are considered receivers—vanilla effectively uses `decalLayerMask & 7`. In practice that means:

| Bit | Decal layer   | Still receives decals in vanilla 1.7+ |
|-----|---------------|----------------------------------------|
| 0   | Terrain       | Yes                                    |
| 1   | Roads         | Yes                                    |
| 2   | Buildings     | Yes                                    |
| 3   | Vehicles      | **No** (removed from the pipeline)     |
| 4   | Creatures     | **No**                                 |
| 5   | Other         | **No**                                 |
| 6–31| (reserved)    | **No**                                 |

So anything on **Vehicles (bit 3)** and above—including the layers many players care about for cars, props, and custom content—**no longer gets decal-capable materials** the way it did before the patch. Mods and assets that relied on those layers can look “stuck” until materials are rebuilt with different rules.

**Legacy Decal Patch** hooks the same decision point vanilla uses (`ManagedBatchSystem.MaterialKey.receivesDecals`) and replaces the `& 7` rule with **your** enabled-bit mask from mod settings, plus a few material filters described below.

## What this mod does

1. **Patch** — Redirects the `receivesDecals` getter on `ManagedBatchSystem.MaterialKey` (`ManagedBatchDecalReceivePatches`). When mod settings are loaded, a mesh is marked as a decal receiver only if **all** of these are true:
   - The material has **none** of the shader keywords `_ANIM_HIERARCHY_PIVOT`, `_IMPOSTORMAPPINGTYPE_HEMI_OCTAHEDRAL`, or `_DISABLE_DECALS`.
   - The material template name does **not** start with `Veg` (vegetation templates are excluded).
   - **Layer mask:** `decalLayerMask == -1` (unset, same special case as vanilla) **or** `(decalLayerMask & enabledLayers) != 0` for your settings mask. A mask of **`0`** never receives decals.

   If settings are not ready yet (`LegacyDecalPatchModData` is unavailable), the redirect defers to vanilla’s original getter unchanged.

2. **Settings** — Under **Options → Legacy Decal Patch → Decal patch**, choose which decal layer bits may receive decals. Defaults enable the six **named** game layers (Terrain, Roads, Buildings, Vehicles, Creatures, Other — bits 0–5, `0x3F`). Additional toggles cover bits **6–31** for reserved / future layers.

3. **Apply** — After changing toggles, press **Apply decal layer changes**. The mod invalidates cached batch materials and triggers a managed-batch rebuild so the new rules apply **in the current city** without a full save reload.

## Requirements

- **Game:** 1.7.\* (see `LegacyDecalPatchMod.csproj` / workshop listing for the exact bound).

## Install

Subscribe or build from [CS2-LegacyDecalPatchMod](https://github.com/klyte45/CS2-LegacyDecalPatchMod), enable the mod in the content manager, load a city, then open mod settings to adjust layers and **Apply**.

## Technical note

Implementation lives in `Overrides/ManagedBatchDecalReceivePatches.cs`: a Harmony redirect on `MaterialKey.receivesDecals` during managed-batch material creation. The mod does **not** change decal projection tools—only which meshes the pipeline marks as decal receivers when materials are built, subject to the keyword, vegetation, and layer-mask rules above.

## License / source

Source and issues: [github.com/klyte45/CS2-LegacyDecalPatchMod](https://github.com/klyte45/CS2-LegacyDecalPatchMod).