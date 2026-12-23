using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Jobsite.Runtime
{
    // Graphics setting -> what the browser is asked to draw. Low is for phones and old laptops, High for a real GPU.
    public static class RenderQuality
    {
        public static void Apply(int level)
        {
            if (Application.isEditor || !(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)) return;   // never edit the project asset
            urp.msaaSampleCount = level == 0 ? 1 : level == 1 ? 2 : 4;
            urp.shadowDistance = level == 0 ? 28f : level == 1 ? 45f : 70f;
            urp.renderScale = level == 0 ? .85f : 1f;
            Occlusion(urp, level >= 2);
        }

        // Contact shading is a renderer feature on the shared renderer: switched on for High only.
        static void Occlusion(UniversalRenderPipelineAsset urp, bool on)
        {
            var field = typeof(UniversalRenderPipelineAsset).GetField("m_RendererDataList", BindingFlags.NonPublic | BindingFlags.Instance);
            if (!(field?.GetValue(urp) is ScriptableRendererData[] list)) return;
            foreach (var f in list.Where(d => d != null).SelectMany(d => d.rendererFeatures).Where(f => f != null && f.name == "SSAO")) f.SetActive(on);
        }
    }
}
