using UnityEngine;

namespace Trainex {
    // Replaces the old 45 FPS Web performance budget, if installed.
    public static class TrainexWebPerformanceBudget {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Apply() {
#if UNITY_WEBGL && !UNITY_EDITOR
            // Follow browser requestAnimationFrame timing, rather than imposing 45 FPS.
            Application.targetFrameRate = -1;
#endif
            // Full source texture mip levels and sharper oblique surfaces.
            QualitySettings.globalTextureMipmapLimit = 0;
            QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable;
            QualitySettings.maximumLODLevel = 0;
            QualitySettings.lodBias = Mathf.Max(QualitySettings.lodBias, 2f);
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
