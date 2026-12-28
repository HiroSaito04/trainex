using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Trainex.Modular
{
    // TRAINEX_RAILROAD_RESTORE_V1: restore the original railway materials,
    // without changing geometry, shared assets, sky, lighting or other systems.
    public static class Railroad
    {
        static readonly string[] Kinds = { "Ballast", "Concrete", "Steel", "Web" };

        
        public static void Apply() => VisualCore.Run("Railroad", ApplyCore);

        internal static void ApplyCore()
        {
            var original = new Dictionary<string, Material>();
            foreach (string kind in Kinds)
            {
                string path = VisualCore.Base + "EnvironmentUpgrade/" + kind + ".mat";
                var mat = global::Trainex.Modular.MaterialLibrary.Load<Material>(path);
                if (!mat || !mat.shader || mat.shader.name != "Universal Render Pipeline/Lit")
                    throw new InvalidOperationException("Original railroad material missing or incompatible: " + path);
                if ((kind == "Ballast" || kind == "Concrete") &&
                    (!mat.HasProperty("_BaseMap") || !mat.GetTexture("_BaseMap")))
                    throw new InvalidOperationException("Original railroad texture missing: " + path);
                original.Add(kind, mat);
            }

            int restored = 0, already = 0, custom = 0, outside = 0;
            foreach (var r in VisualCore.All<MeshRenderer>())
            {
                if (!r) continue;
                bool railway = r.name.StartsWith("ENV_TRACK_", StringComparison.Ordinal)
                    || r.name.StartsWith("ENV_VIADUCT_", StringComparison.Ordinal);
                var mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (!mats[i]) continue;
                    string path = global::Trainex.Modular.MaterialLibrary.Logical(mats[i]);
                    string kind = null;
                    foreach (string k in Kinds)
                    {
                        if (path == VisualCore.Base + "Scene/Railroad/Generated/" + k + "/Surface.mat"
                            || path == VisualCore.Base + "GeneratedFidelity/" + k + "_Surface.mat")
                            kind = k;
                    }
                    bool manualRepair = path == VisualCore.Base + "GeneratedModular/Railroad/Railroad_Ballast.mat"
                        || path == VisualCore.Base + "GeneratedModular/Railroad/Railroad_Sleeper.mat";
                    if (!railway)
                    {
                        if (kind != null || manualRepair) outside++;
                        continue;
                    }
                    if (manualRepair)
                    {
                        // The prior broad matching pass did not retain provenance.
                        // Only restore on the original, unambiguous single-slot railway meshes.
                        if (mats.Length != 1) { custom++; continue; }
                        kind = OriginalKind(r.name);
                    }
                    if (kind == null)
                    {
                        if (original.ContainsValue(mats[i])) already++;
                        else custom++;
                        continue;
                    }
                    if (original[kind] == mats[i]) { already++; continue; }
                    mats[i] = original[kind];
                    changed = true;
                    restored++;
                }
                if (changed)
                {
                    Undo.RecordObject(r, "Restore original railroad material references");
                    r.sharedMaterials = mats;
                    VisualCore.SetDirty(r);
                }
            }
            Debug.Log("TRAINEX Railroad restore: restored=" + restored + ", already original=" + already
                + ", other railway slots preserved=" + custom + ", generated slots outside railway preserved=" + outside
                + ". No textures generated or source materials changed. Review before saving.");
            if (restored == 0 && already == 0)
                throw new InvalidOperationException("No recognized railroad material slots found; no visual change applied.");
            if (outside > 0)
                Debug.LogWarning("TRAINEX Railroad: generated rail material references outside the recognized railway were left untouched. Inspect those renderers separately.");
        }

        static string OriginalKind(string name)
        {
            if (name.StartsWith("ENV_TRACK_", StringComparison.Ordinal))
            {
                if (name.Contains("Ballast_Bed")) return "Ballast";
                if (name.Contains("Concrete_Sleepers")) return "Concrete";
                if (name.Contains("Polished_Steel_Head")) return "Steel";
                if (name.Contains("Rail_Web")) return "Web";
            }
            if (name.StartsWith("ENV_VIADUCT_", StringComparison.Ordinal) && !name.Contains("CrashBarrier"))
                return "Concrete";
            return null;
        }
    }
}
