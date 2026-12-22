using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Trainex {
    [InitializeOnLoad]
    public sealed class TrainexWebCacheBuildSettings : IPreprocessBuildWithReport {
        public int callbackOrder => int.MaxValue - 100;

        static TrainexWebCacheBuildSettings() {
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        static void OnPlayModeChanged(PlayModeStateChange state) {
            if (state == PlayModeStateChange.ExitingEditMode &&
                UnityEngine.SceneManagement.SceneManager.GetActiveScene().path ==
                "Assets/TRAINEX/Scenes/TRAINEX_DriverCab.unity") {
                ApplyAll();
            }
        }

        public void OnPreprocessBuild(BuildReport report) {
            if (report.summary.platform != BuildTarget.WebGL) return;
            ApplyAll();
        }

        [MenuItem("TRAINEX/Advanced/Apply High Fidelity Rendering")]
        static void ApplyEditorAndWeb() {
            if (EditorApplication.isPlayingOrWillChangePlaymode) {
                Debug.LogWarning("TRAINEX: Exit Play Mode before applying quality settings.");
                return;
            }
            ApplyAll();
            Debug.Log("TRAINEX high fidelity rendering applied. Use a 1920x1080 or higher Game view without magnification, then rebuild the website.");
        }

        static void ApplyAll() {
            PlayerSettings.WebGL.dataCaching = true;
            ApplyPipelines();
            RestoreScreen("Assets/TRAINEX/TMS/TMS_Screen_01.png", 4096);
            RestoreScreen("Assets/TRAINEX/TMS/TMS_Screen_02.png", 4096);
            RestoreScreen("Assets/TRAINEX/Resources/TrainexTmsAtlas.png", 2048);
            AssetDatabase.SaveAssets();
        }

        static void ApplyPipelines() {
            var pipelines = new HashSet<UniversalRenderPipelineAsset>();
            Add(pipelines, GraphicsSettings.currentRenderPipeline);
            Add(pipelines, QualitySettings.renderPipeline);
            Add(pipelines, GraphicsSettings.defaultRenderPipeline);
            const string path = "ProjectSettings/QualitySettings.asset";
            if (File.Exists(path)) {
                var match = Regex.Match(File.ReadAllText(path), @"(?m)^\s+WebGL:\s*(\d+)\s*$");
                if (match.Success && int.TryParse(match.Groups[1].Value, out int index)
                    && index >= 0 && index < QualitySettings.names.Length) {
                    Add(pipelines, QualitySettings.GetRenderPipelineAssetAt(index));
                }
            }
            foreach (var urp in pipelines) ConfigurePipeline(urp);
            if (pipelines.Count == 0)
                Debug.LogWarning("TRAINEX: No active URP asset found.");
        }

        static void Add(HashSet<UniversalRenderPipelineAsset> pipelines, RenderPipelineAsset pipeline) {
            if (pipeline is UniversalRenderPipelineAsset urp) pipelines.Add(urp);
        }

        static void ConfigurePipeline(UniversalRenderPipelineAsset urp) {
            // Keep existing higher settings. Do not downscale native resolution.
            urp.renderScale = Mathf.Max(urp.renderScale, 1.25f);
            urp.msaaSampleCount = Mathf.Max(urp.msaaSampleCount, 4);
            var so = new SerializedObject(urp);
            SetBool(so, "m_MainLightShadowsSupported", true);
            SetBool(so, "m_SoftShadowsSupported", true);
            SetBool(so, "m_SupportsHDR", true);
            SetAtLeast(so, "m_MainLightShadowmapResolution", 4096);
            SetAtLeast(so, "m_ShadowCascadeCount", 4);
            var split = so.FindProperty("m_Cascade4Split");
            if (split != null && split.propertyType == SerializedPropertyType.Vector3) {
                // Reserve more shadow texels for the nearby cabin and dashboard.
                // The overall shadow distance is not reduced.
                split.vector3Value = new Vector3(.05f, .16f, .42f);
            }
            var soft = so.FindProperty("m_SoftShadowQuality");
            if (soft != null && soft.propertyType == SerializedPropertyType.Enum) {
                for (int i = 0; i < soft.enumNames.Length; i++)
                    if (string.Equals(soft.enumNames[i], "High", StringComparison.OrdinalIgnoreCase))
                        soft.enumValueIndex = i;
            } else if (soft != null && soft.propertyType == SerializedPropertyType.Integer) {
                soft.intValue = Mathf.Max(soft.intValue, 3);
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(urp);
            Debug.Log($"TRAINEX active quality asset {urp.name}: render scale={urp.renderScale:F2}, MSAA={urp.msaaSampleCount}x, shadow distance={urp.shadowDistance:F1}.");
        }

        static void SetBool(SerializedObject so, string name, bool value) {
            var p = so.FindProperty(name);
            if (p != null && p.propertyType == SerializedPropertyType.Boolean) p.boolValue = value;
        }

        static void SetAtLeast(SerializedObject so, string name, int minimum) {
            var p = so.FindProperty(name);
            if (p == null) return;
            if (p.propertyType == SerializedPropertyType.Integer) {
                p.intValue = Mathf.Max(p.intValue, minimum);
            } else if (p.propertyType == SerializedPropertyType.Enum) {
                // Resolution enums in URP expose values such as _4096.
                int current = 0;
                var existing = Regex.Match(p.enumValueIndex >= 0 && p.enumValueIndex < p.enumNames.Length ? p.enumNames[p.enumValueIndex] : "", @"\d+");
                if (existing.Success) int.TryParse(existing.Value, out current);
                if (current >= minimum) return;
                int best = int.MaxValue, bestIndex = -1;
                for (int i = 0; i < p.enumNames.Length; i++) {
                    var m = Regex.Match(p.enumNames[i], @"\d+");
                    if (m.Success && int.TryParse(m.Value, out int v) && v >= minimum && v < best) {
                        best = v; bestIndex = i;
                    }
                }
                if (bestIndex >= 0) p.enumValueIndex = bestIndex;
            }
        }

        static void RestoreScreen(string path, int size) {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) { Debug.LogWarning("TRAINEX: Missing screen art " + path); return; }
            // Keep full source dimensions, including on WebGL, and do not
            // allow texture streaming or quality mip limits to soften instruments.
            bool changed = false;
            if (importer.maxTextureSize < size) { importer.maxTextureSize = size; changed = true; }
            if (importer.textureCompression != TextureImporterCompression.Uncompressed) {
                importer.textureCompression = TextureImporterCompression.Uncompressed; changed = true;
            }
            if (importer.crunchedCompression) { importer.crunchedCompression = false; changed = true; }
            if (importer.npotScale != TextureImporterNPOTScale.None) { importer.npotScale = TextureImporterNPOTScale.None; changed = true; }
            if (!importer.mipmapEnabled) { importer.mipmapEnabled = true; changed = true; }
            if (importer.streamingMipmaps) { importer.streamingMipmaps = false; changed = true; }
            if (!importer.ignoreMipmapLimit) { importer.ignoreMipmapLimit = true; changed = true; }
            if (importer.filterMode != FilterMode.Trilinear) { importer.filterMode = FilterMode.Trilinear; changed = true; }
            if (importer.anisoLevel != 16) { importer.anisoLevel = 16; changed = true; }
            foreach (var platform in new[] { "Standalone", "WebGL" }) {
                var settings = importer.GetPlatformTextureSettings(platform);
                if (settings.overridden && settings.maxTextureSize >= size &&
                    settings.textureCompression == TextureImporterCompression.Uncompressed &&
                    !settings.crunchedCompression && settings.format == TextureImporterFormat.RGBA32) continue;
                settings.overridden = true;
                settings.maxTextureSize = Mathf.Max(settings.maxTextureSize, size);
                settings.textureCompression = TextureImporterCompression.Uncompressed;
                settings.crunchedCompression = false;
                settings.format = TextureImporterFormat.RGBA32;
                importer.SetPlatformTextureSettings(settings);
                changed = true;
            }
            if (changed) importer.SaveAndReimport();
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (texture != null) Debug.Log($"TRAINEX screen art {texture.name}: {texture.width}x{texture.height}.");
        }
    }
}
