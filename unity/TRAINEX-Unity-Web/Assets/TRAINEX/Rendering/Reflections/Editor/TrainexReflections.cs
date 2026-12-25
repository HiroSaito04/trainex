using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
namespace Trainex.Modular {
 public static class Reflections {
 public static void Apply()=>VisualCore.Run("Reflections",ApplyCore);
 internal static void ApplyCore(){RenderSettings.defaultReflectionMode=DefaultReflectionMode.Skybox;RenderSettings.reflectionIntensity=.85f;RenderSettings.defaultReflectionResolution=128;DynamicGI.UpdateEnvironment();Debug.Log("TRAINEX reflections: sky environment; existing reflection probes untouched.");}
 }
}
