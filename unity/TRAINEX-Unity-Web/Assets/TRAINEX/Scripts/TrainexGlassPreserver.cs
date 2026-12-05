using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Trainex {
    /// <summary>
    /// This fixes a GLB EXPORT MATERIAL flag, not model geometry.
    /// The source GLB declares Glass_Cab OPAQUE on Cab_A_Glazing/Cab_B_Glazing.
    /// Runtime-only URP material instances make ONLY the Glass_Cab submesh translucent.
    /// Glass_Frit, all frames and all other materials are preserved. The source
    /// .blend, .glb, prefab asset, meshes and mesh topology are never written to.
    /// </summary>
    [DisallowMultipleComponent]
    public class TrainexGlassPreserver : MonoBehaviour {
        public Transform importedModel;
        [Range(0.01f, 0.5f)] public float glassOpacity = 0.10f;
        public Color glassTint = new Color(0.84f, 0.93f, 1f, 1f);
        public bool fixOpaqueGlbGlass = true;

        private readonly List<Renderer> changedRenderers = new List<Renderer>();
        private readonly List<Material[]> originalSets = new List<Material[]>();
        private readonly List<ShadowCastingMode> originalShadows = new List<ShadowCastingMode>();
        private readonly List<bool> originalReceiveShadows = new List<bool>();
        private readonly List<Material> runtimeMaterials = new List<Material>();

        static Transform FindNamed(Transform root, string name) {
            if (root == null) return null;
            foreach (Transform node in root.GetComponentsInChildren<Transform>(true))
                if (node.name == name) return node;
            return null;
        }

        void Start() { Apply(); }

        public void Apply() {
            if (!fixOpaqueGlbGlass || importedModel == null || changedRenderers.Count > 0) return;
            Shader urpGlass = Shader.Find("Universal Render Pipeline/Lit");
            if (urpGlass == null) {
                Debug.LogWarning("TRAINEX: URP/Lit not found. Window material untouched. Assign URP in Graphics/Quality settings.");
                return;
            }
            int fixedSubmeshes = 0;
            foreach (string nodeName in new[] { "Cab_A_Glazing", "Cab_B_Glazing" }) {
                var target = FindNamed(importedModel, nodeName);
                if (target == null) {
                    Debug.LogWarning("TRAINEX glazing target missing: " + nodeName);
                    continue;
                }
                var rend = target.GetComponent<Renderer>();
                if (rend == null) continue;
                Material[] sources = rend.sharedMaterials;
                Material[] replacement = (Material[])sources.Clone();
                bool altered = false;
                for (int index = 0; index < sources.Length; index++) {
                    Material source = sources[index];
                    // Crucial: Glass_Frit is opaque ON PURPOSE. Only fix Glass_Cab.
                    if (source == null || !source.name.StartsWith("Glass_Cab", StringComparison.OrdinalIgnoreCase)) continue;
                    Material glass = new Material(urpGlass);
                    glass.name = "TRAINEX_Runtime_Only_Transparent_Glass_Cab";
                    Color tint = glassTint;
                    tint.a = glassOpacity;
                    if (glass.HasProperty("_BaseColor")) glass.SetColor("_BaseColor", tint);
                    if (glass.HasProperty("_Color")) glass.SetColor("_Color", tint);
                    if (glass.HasProperty("_Smoothness")) glass.SetFloat("_Smoothness", 0.96f);
                    if (glass.HasProperty("_Metallic")) glass.SetFloat("_Metallic", 0f);
                    // URP's standard transparent alpha blending, with depth writes off.
                    if (glass.HasProperty("_Surface")) glass.SetFloat("_Surface", 1f);
                    if (glass.HasProperty("_Blend")) glass.SetFloat("_Blend", 0f);
                    if (glass.HasProperty("_SrcBlend")) glass.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                    if (glass.HasProperty("_DstBlend")) glass.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                    if (glass.HasProperty("_ZWrite")) glass.SetFloat("_ZWrite", 0f);
                    if (glass.HasProperty("_AlphaClip")) glass.SetFloat("_AlphaClip", 0f);
                    if (glass.HasProperty("_Cull")) glass.SetFloat("_Cull", (float)CullMode.Off);
                    glass.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    glass.DisableKeyword("_ALPHATEST_ON");
                    glass.SetOverrideTag("RenderType", "Transparent");
                    glass.renderQueue = (int)RenderQueue.Transparent;
                    glass.SetShaderPassEnabled("ShadowCaster",false);
                    glass.SetShaderPassEnabled("DepthOnly",false);
                    if(glass.HasProperty("_ReceiveShadows"))glass.SetFloat("_ReceiveShadows",0);
                    glass.EnableKeyword("_RECEIVE_SHADOWS_OFF");
                    replacement[index] = glass;
                    runtimeMaterials.Add(glass);
                    altered = true;
                    fixedSubmeshes++;
                }
                if (!altered) continue;
                changedRenderers.Add(rend);
                originalSets.Add(sources);
                originalShadows.Add(rend.shadowCastingMode);
                originalReceiveShadows.Add(rend.receiveShadows);
                rend.sharedMaterials = replacement; // Scene runtime only, not an asset modification.
                rend.shadowCastingMode = ShadowCastingMode.Off;
                rend.receiveShadows = false;
            }
            Debug.Log("TRAINEX: corrected " + fixedSubmeshes + " opaque Glass_Cab submeshes at runtime. All original model data preserved.");
        }

        void OnDestroy() {
            for (int i = 0; i < changedRenderers.Count; i++) {
                if (changedRenderers[i] == null) continue;
                changedRenderers[i].sharedMaterials = originalSets[i];
                changedRenderers[i].shadowCastingMode = originalShadows[i];
                changedRenderers[i].receiveShadows = originalReceiveShadows[i];
            }
            foreach (Material mat in runtimeMaterials) if (mat != null) Destroy(mat);
        }
    }
}
