using UnityEngine;

namespace Trainex {
    // Replaces the old 45 FPS Web performance budget, if installed.
    public static class TrainexWebPerformanceBudget {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Apply() {
#if UNITY_WEBGL && !UNITY_EDITOR
            // Follow browser requestAnimationFrame timing, rather than imposing 45 FPS.
#if TRAINEX_MOBILE_WEB_BUILD
            Application.targetFrameRate = 30;
            // Player-only settings. Do not write editor/project assets.
            var pipeline=UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline
                as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
            if(pipeline!=null) {
                // TRAINEX_MOBILE_HIGH_CABIN_R2: full internal resolution and
                // additional-light shadow atlas for desk component definition.
                pipeline.renderScale=1f;
                pipeline.msaaSampleCount=2;
                pipeline.shadowDistance=Mathf.Min(pipeline.shadowDistance,35f);
                pipeline.mainLightShadowmapResolution=Mathf.Min(pipeline.mainLightShadowmapResolution,2048);
                pipeline.additionalLightsShadowmapResolution=Mathf.Min(pipeline.additionalLightsShadowmapResolution,2048);
                pipeline.shadowCascadeCount=2;
                pipeline.cascade2Split=Mathf.Clamp(4.5f/Mathf.Max(.01f,pipeline.shadowDistance),.02f,.36f);
            }
#else
            Application.targetFrameRate = -1;
#endif
#endif
            // Full source texture mip levels and sharper oblique surfaces.
            // Respect the chosen quality profile; screen art keeps its own import settings.
            // Do not force anisotropic filtering for every world texture.
            // Preserve project LOD settings.
            // No runtime LOD bias override.
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void ApplyCamera() {
            var driver = GameObject.Find("TRAINEX_Driver_Camera");
            var camera = driver != null ? driver.GetComponent<Camera>() : Camera.main;
            if (camera == null) return;
            camera.allowDynamicResolution = false;
            camera.allowMSAA = true;
            camera.allowHDR = true;
            ApplyCabinTextureSampling();
#if UNITY_WEBGL && !UNITY_EDITOR && TRAINEX_MOBILE_WEB_BUILD
            ApplyMobileHighCabin();
#endif
            var urp = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline
                as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
            string pipelineName = urp != null ? urp.name : "none";
            float renderScale = urp != null ? urp.renderScale : 1f;
            int msaa = urp != null ? urp.msaaSampleCount : 0;
            Debug.Log($"TRAINEX render diagnostics: viewport={camera.pixelWidth}x{camera.pixelHeight}, " +
                $"screen={Screen.width}x{Screen.height}, tier={QualitySettings.names[QualitySettings.GetQualityLevel()]}, " +
                $"URP={pipelineName}, scale={renderScale:F2}, " +
                $"MSAA={msaa}, targetFPS={Application.targetFrameRate}");
        }

        // Change sampling once, not every frame. No extra texture copies,
        // no resampling, no changes to simulation state or materials.
        static void ApplyCabinTextureSampling() {
            var cabin = GameObject.Find("TRAINEX_Cabin_Source_GLTf");
            if (cabin == null) cabin = GameObject.Find("TRAINEX_Cabin_Source_GLTF");
            var seen = new System.Collections.Generic.HashSet<Texture2D>();
            if (cabin != null) {
                foreach (var renderer in cabin.GetComponentsInChildren<Renderer>(true)) {
                    foreach (var material in renderer.sharedMaterials) {
                        if (material == null) continue;
                        if (material.HasProperty("_BaseMap"))
                            Sharpen(material.GetTexture("_BaseMap") as Texture2D, seen);
                        else if (material.HasProperty("_MainTex"))
                            Sharpen(material.GetTexture("_MainTex") as Texture2D, seen);
                    }
                }
            }
            // Screens use separate unlit artwork and a shared live glyph atlas.
            foreach (var display in Object.FindObjectsByType<TrainexTmsDisplay>(
                FindObjectsInactive.Include, FindObjectsSortMode.None)) {
                Sharpen(display.originalArt, seen);
            }
            Sharpen(Resources.Load<Texture2D>("TrainexTmsAtlas"), seen);
            Debug.Log($"TRAINEX close-up texture sampling applied to {seen.Count} unique color textures.");
        }

#if UNITY_WEBGL && !UNITY_EDITOR && TRAINEX_MOBILE_WEB_BUILD
        // Exact structural desk names from the owned interior upgrade. Preserve
        // materials, mesh references, texture dimensions, simulation and authored poses.
        static readonly System.Collections.Generic.HashSet<string> DeskPanels =
            new System.Collections.Generic.HashSet<string>(System.StringComparer.Ordinal) {
                "Right_Table_Desk_Part_01.001", "Back_Table_Desk_Part_01", "Back_Table_Desk_Part_02",
                "DeskBody", "DeskBody_Front", "DeskBody_UnderCover", "Front_Display_Board",
                "Hood", "Hood_Cheek_01", "Hood_Cheek_02", "Left_Shelf_Table_Desk_Part",
                "Left_Table_Desk_Part_02", "Left_Table", "Mid_Table_Desk_Part",
                "Right_Table_Desk_Part_00", "Right_Table_Desk_Part_01", "Right_Table_Desk_Part_01.002",
                "Left_Cabinet_Cover", "Left_Table_Desk_Part_02.002", "Left_Table_Desk_Part_02.003",
                "Center_Table_Desk_Part_01", "Center_Table_Desk_Part_02", "Left_Table_Desk_Part",
                "TRAINEX_Cabinet_Cut_Face", "Steel_Foot_Rest_Plate"
            };
        static void ApplyMobileHighCabin() {
            var cab=Object.FindAnyObjectByType<TrainexCabinRuntime>();
            if (!cab || !cab.sourceModelRoot) {
                Debug.LogWarning("TRAINEX mobile high cabin: source root not found; no desk overrides applied.");
                return;
            }
            // Honor per-texture anisotropy, rather than forcing it on every world texture.
            if (QualitySettings.anisotropicFiltering == AnisotropicFiltering.Disable)
                QualitySettings.anisotropicFiltering=AnisotropicFiltering.Enable;
            var seen=new System.Collections.Generic.HashSet<Texture2D>();
            string[] slots={"_BaseMap","_MainTex","_BumpMap","_MetallicGlossMap",
                "_SpecGlossMap","_OcclusionMap","_EmissionMap","_DetailNormalMap","_DetailAlbedoMap"};
            int panels=0,limited=0;
            foreach(var r in cab.sourceModelRoot.GetComponentsInChildren<MeshRenderer>(false)) {
                if(!r.enabled || !DeskPanels.Contains(r.name))continue;
                panels++;
                foreach(var mat in r.sharedMaterials) {
                    if(!mat)continue;
                    foreach(string slot in slots) {
                        if(!mat.HasProperty(slot))continue;
                        var tex=mat.GetTexture(slot) as Texture2D;
                        if(!tex || seen.Contains(tex))continue;
                        // Do not reimport, duplicate, or force a GPU reupload of
                        // unreadable textures; report actual mip limitations instead.
                        Sharpen(tex,seen);
                        if(tex.activeMipmapLimit>0)limited++;
                    }
                }
            }
            // Existing verified short-range desk fill, only if it still has the
            // authored low-power V27 settings. No new light, no changed cone,
            // no changed shadows on the key, and no global exposure changes.
            var rig=cab.sourceModelRoot.Find("TRAINEX_Modular_CabinLightingV4");
            bool fillAdjusted=false;
            if(rig && rig.childCount==2) {
                var keyNode=rig.Find("Key");
                var fillNode=rig.Find("Fill");
                var key=keyNode?keyNode.GetComponent<Light>():null;
                var fill=fillNode?fillNode.GetComponent<Light>():null;
                if(key && fill && key.isActiveAndEnabled && fill.isActiveAndEnabled &&
                   key.type==LightType.Spot && fill.type==LightType.Spot &&
                   key.range<=1.2f && fill.range<=1.0f &&
                   fill.shadows==LightShadows.None &&
                   fill.intensity>=.12f && fill.intensity<=.20f) {
                    fill.intensity=.30f;
                    fillAdjusted=true;
                }
            }
            Debug.Log($"TRAINEX mobile high cabin: {panels} desk panels, {seen.Count} sampled textures, {limited} mip-limited textures, existing fill adjusted={fillAdjusted}; global mip limit={QualitySettings.globalTextureMipmapLimit}.");
        }
#endif

        static void Sharpen(Texture2D texture, System.Collections.Generic.HashSet<Texture2D> seen) {
            if (texture == null || !seen.Add(texture)) return;
            texture.filterMode = texture.mipmapCount > 1 ? FilterMode.Trilinear : FilterMode.Bilinear;
            texture.anisoLevel = 16;
            // Small negative bias favors detailed mip levels at oblique angles.
            // Devices that do not support this bias retain normal filtering.
            if (texture.mipmapCount > 1) texture.mipMapBias = Mathf.Min(texture.mipMapBias, -.35f);
        }
    }
}
