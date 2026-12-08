using Belzont.Utils;
using Colossal.Rendering;
using Game.Rendering;
using System;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Entities;
using Unity.Jobs;
using UnityEngine;
using UnityEngine.Rendering;

namespace LegacyDecalPatchMod
{
    /// <summary>
    /// Clears <see cref="ManagedBatchSystem"/> material cache and marks native batches for managed rebuild
    /// (same path as <see cref="ManagedBatchSystem.OnUpdate"/> when managed batch index is -1).
    /// </summary>
    internal static unsafe class ManagedBatchDecalPatchApplier
    {
        private static readonly Type NativeBatchGroupsType = typeof(NativeBatchGroups<CullingData, GroupData, BatchData, InstanceData>);
        private static readonly Type UnsafeBatchesType = typeof(UnsafeBatches<CullingData, GroupData, BatchData, InstanceData>);

        private static readonly FieldInfo MaterialsField =
            typeof(ManagedBatchSystem).GetField("m_Materials", RedirectorUtils.allFlags);

        private static readonly FieldInfo NativeBatchDataPtrField =
            NativeBatchGroupsType.GetField("m_BatchData", RedirectorUtils.allFlags);

        private static readonly FieldInfo ObsoleteManagedBatchesField =
            UnsafeBatchesType.GetField("m_ObsoleteManagedBatches", RedirectorUtils.allFlags);

        private static readonly FieldInfo UpdatedManagedBatchesField =
            UnsafeBatchesType.GetField("m_UpdatedManagedBatches", RedirectorUtils.allFlags);

        private static readonly MethodInfo SetManagedBatchIndexMethod =
            NativeBatchGroupsType.GetMethod("SetManagedBatchIndex", RedirectorUtils.allFlags);

        private static readonly int NativeBatchDataPtrOffset = GetStructFieldOffset(NativeBatchDataPtrField, NativeBatchGroupsType);
        private static readonly int ObsoleteListOffset = GetStructFieldOffset(ObsoleteManagedBatchesField, UnsafeBatchesType);
        private static readonly int UpdatedSetOffset = GetStructFieldOffset(UpdatedManagedBatchesField, UnsafeBatchesType);

        public static void Apply()
        {
            var world = World.DefaultGameObjectInjectionWorld;
            if (world == null || !world.IsCreated)
            {
                LogUtils.DoWarnLog("Decal patch apply skipped: game world is not ready.");
                return;
            }

            if (MaterialsField == null
                || SetManagedBatchIndexMethod == null
                || NativeBatchDataPtrOffset < 0
                || ObsoleteListOffset < 0
                || UpdatedSetOffset < 0)
            {
                LogUtils.DoErrorLog("Decal patch apply failed: reflection metadata is unavailable.");
                return;
            }

            var batchManager = world.GetExistingSystemManaged<BatchManagerSystem>();
            var managedBatchSystem = world.GetExistingSystemManaged<ManagedBatchSystem>();
            if (batchManager == null || managedBatchSystem == null)
            {
                LogUtils.DoWarnLog("Decal patch apply skipped: batch systems are unavailable.");
                return;
            }

            ClearMaterialCache(managedBatchSystem);

            JobHandle dependencies;
            var nativeBatchGroups = batchManager.GetNativeBatchGroups(readOnly: false, out dependencies);
            dependencies.Complete();

            ref var groupsRef = ref nativeBatchGroups;
            var batchDataPtr = GetUnsafeBatchesPointer(ref groupsRef);
            if (batchDataPtr == null)
            {
                LogUtils.DoWarnLog("Decal patch apply skipped: native batch data is null.");
                return;
            }

            var rebuiltGroups = 0;
            var rebuiltBatches = 0;
            var groupCount = nativeBatchGroups.GetGroupCount();
            for (var groupIndex = 0; groupIndex < groupCount; groupIndex++)
            {
                if (!nativeBatchGroups.IsValidGroup(groupIndex))
                {
                    continue;
                }

                var accessor = nativeBatchGroups.GetBatchAccessor(groupIndex);
                var groupNeedsRebuild = false;
                for (var batchIndex = 0; batchIndex < accessor.Length; batchIndex++)
                {
                    var managedBatchIndex = accessor.GetManagedBatchIndex(batchIndex);
                    if (managedBatchIndex < 0)
                    {
                        continue;
                    }

                    accessor.GetRenderData(batchIndex, out _, out _, out var subMeshIndex);
                    AddObsoleteManagedBatch(batchDataPtr, managedBatchIndex);
                    SetManagedBatchIndexMethod.Invoke(
                        nativeBatchGroups,
                        new object[]
                        {
                            groupIndex, batchIndex, -1, BatchMaterialID.Null, BatchMeshID.Null, subMeshIndex
                        });
                    groupNeedsRebuild = true;
                    rebuiltBatches++;
                }

                if (groupNeedsRebuild)
                {
                    AddUpdatedManagedBatchGroup(batchDataPtr, groupIndex);
                    rebuiltGroups++;
                }
            }

            LogUtils.DoInfoLog(
                $"Decal receiver layer settings applied: cleared material cache, queued {rebuiltBatches} batch(es) in {rebuiltGroups} group(s) for rebuild.");
        }

        private static int GetStructFieldOffset(FieldInfo field, Type structType)
        {
            if (field == null)
            {
                return -1;
            }

            try
            {
                return Marshal.OffsetOf(structType, field.Name).ToInt32();
            }
            catch
            {
                return -1;
            }
        }

        private static void ClearMaterialCache(ManagedBatchSystem managedBatchSystem)
        {
            if (!(MaterialsField.GetValue(managedBatchSystem) is System.Collections.Generic.Dictionary<ManagedBatchSystem.MaterialKey, Material> materials))
            {
                return;
            }

            foreach (var entry in materials)
            {
                if (entry.Value != null)
                {
                    UnityEngine.Object.Destroy(entry.Value);
                }
            }

            materials.Clear();
        }

        private static void* GetUnsafeBatchesPointer(ref NativeBatchGroups<CullingData, GroupData, BatchData, InstanceData> groups)
        {
            return *(void**)((byte*)UnsafeUtility.AddressOf(ref groups) + NativeBatchDataPtrOffset);
        }

        private static void AddObsoleteManagedBatch(void* unsafeBatchesPtr, int managedBatchIndex)
        {
            var listPtr = (byte*)unsafeBatchesPtr + ObsoleteListOffset;
            ref var obsoleteList = ref UnsafeUtility.AsRef<UnsafeList<int>>(listPtr);
            obsoleteList.Add(managedBatchIndex);
        }

        private static void AddUpdatedManagedBatchGroup(void* unsafeBatchesPtr, int groupIndex)
        {
            var setPtr = (byte*)unsafeBatchesPtr + UpdatedSetOffset;
            ref var updatedGroups = ref UnsafeUtility.AsRef<UnsafeParallelHashSet<int>>(setPtr);
            updatedGroups.Add(groupIndex);
        }
    }
}