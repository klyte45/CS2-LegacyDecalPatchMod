# v1.0.0r1 (08-DEC-26)

- Fixed: Never allow decals on vegetations - avoids weird rendering 

## FROM v1.0.0r0 (07-DEC-26)

- **Legacy decal reception:** Restores configurable decal reception for mesh decal layers that **Cities: Skylines II 1.7** no longer treats as receivers when managed batch materials are built. Vanilla now only keeps the lower mask bits in play (`decalLayerMask & 7`), which corresponds to **Terrain**, **Roads**, and **Buildings**. Layers such as **Vehicles (bit 3)**, **Creatures**, and **Other** stop receiving projected decals unless patched.
- **Per-layer settings:** Patch tab with toggles for all 32 `decalLayerMask` bits (named game layers 0–5 plus optional bits 6–31).
- **Apply control:** **Apply decal layer changes** clears the batch material cache and queues managed batches to rebuild so toggles take effect in the current city without reloading the save.
- **Localization:** UI labels and descriptions for all patch options in shipped game locales.