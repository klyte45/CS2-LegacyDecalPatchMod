using Belzont.Interfaces;
using Belzont.Utils;
using Game.Rendering;
using System.Linq;

namespace LegacyDecalPatchMod
{
    /// <summary>
    /// Game patch: <see cref="ManagedBatchSystem.MaterialKey.receivesDecals"/> only accepts
    /// Terrain|Roads|Buildings (<c>&amp; 7</c>), then strips HDRP decal reception for Vehicles/Creatures/Other.
    /// Treats meshes on enabled <see cref="DecalLayers"/> bits as decal receivers; keep mask <c>0</c> as non-receiving.
    /// Unset (<c>-1</c>) still receives (same as vanilla).
    /// </summary>
    public class ManagedBatchDecalReceivePatches : Redirector, IRedirectableWorldless
    {
        public void Awake()
        {
            var getter = typeof(ManagedBatchSystem.MaterialKey)
                .GetProperty(nameof(ManagedBatchSystem.MaterialKey.receivesDecals), RedirectorUtils.allFlags)
                ?.GetGetMethod(true);
            AddRedirect(
                getter,
                GetType().GetMethod(nameof(BeforeGetReceivesDecals), RedirectorUtils.allFlags));
        }


        /// <returns><c>false</c> to skip the original getter.</returns>
        private static bool BeforeGetReceivesDecals(ManagedBatchSystem.MaterialKey __instance, ref bool __result)
        {
            // Vanilla: mask == -1 || (mask & 7) != 0  → Vehicles/Creatures/Other rejected
            var settings = LegacyDecalPatchModData.Instance;
            if (settings == null)
            {
                return true;
            }
            var enabledLayers = settings.EnabledDecalReceiverLayerMask;
            __result = (!__instance.keywords?.Any(x => x == "_ANIM_HIERARCHY_PIVOT" || x == "_IMPOSTORMAPPINGTYPE_HEMI_OCTAHEDRAL" || x == "_DISABLE_DECALS") ?? true)
                && (!__instance.template?.name.StartsWith("Veg") ?? true)
                && (__instance.decalLayerMask == -1
                || (__instance.decalLayerMask & enabledLayers) != 0);

            if (BasicIMod.DebugMode)
            {
                LogUtils.DoInfoLog($"DUMP layer other! Shader = {__instance.template?.shader?.name}; KW = [{string.Join(", ", __instance.keywords ?? [])}]; template = {__instance.template?.name}; decalLayerMask = {__instance.decalLayerMask}; RQ= {__instance.renderQueue}; __result = {__result} ({settings.EnabledDecalReceiverLayerMask:X8})");
            }
            return false;

        }
    }
}
