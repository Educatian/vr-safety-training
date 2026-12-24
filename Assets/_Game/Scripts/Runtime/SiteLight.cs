using UnityEngine;
using UnityEngine.Rendering;

namespace Jobsite.Runtime
{
    // The scene was never light-baked, so in the player every side turned away from the sun was close to black and metal
    // had nothing to reflect. This gives the site its sky light: a blue sky from above, haze from the sides, warm red
    // clay bounce from below, and one captured reflection of the real surroundings. Follows the weather.
    public sealed class SiteLight : MonoBehaviour
    {
        static readonly Color ClearSky = new Color(.50f, .62f, .82f), ClearHaze = new Color(.50f, .50f, .50f), ClearGround = new Color(.34f, .24f, .17f);
        static readonly Color StormSky = new Color(.40f, .44f, .50f), StormHaze = new Color(.34f, .36f, .38f), StormGround = new Color(.17f, .15f, .13f);

        // Open shade on a clear day is about a third as bright as the sunlit side; the film curve crushes anything less.
        const float Gain = 2.3f;

        static ReflectionProbe probe;
        static float shown = -1f;

        // storm: 0 clear .. 1 storm.
        public static void Apply(float storm)
        {
            if (Mathf.Abs(storm - shown) < .02f && probe != null) return;
            shown = storm;
            Color sky = Color.Lerp(ClearSky, StormSky, storm).linear, haze = Color.Lerp(ClearHaze, StormHaze, storm).linear, ground = Color.Lerp(ClearGround, StormGround, storm).linear;
            var sh = new SphericalHarmonicsL2();
            sh.AddAmbientLight(haze * .8f);
            sh.AddDirectionalLight(Vector3.up, sky, .75f);
            sh.AddDirectionalLight(Vector3.down, ground, .8f);
            sh *= Gain;
            RenderSettings.ambientMode = AmbientMode.Custom;
            RenderSettings.ambientProbe = sh;
            RenderSettings.ambientSkyColor = sky;
            Trees(storm);
            EnsureProbe();
        }

        // The pine stand is unlit cards painted for a duller day: lift them to sit with the lit site.
        static Material pine;
        static void Trees(float storm)
        {
            if (pine == null)
                foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
                {
                    if (r.name != "PineImpostor" || r.sharedMaterial == null) continue;
                    if (pine == null)
                    {
                        pine = new Material(r.sharedMaterial);
                        var card = Resources.Load<Shader>("Shaders/PineCard");      // same picture, minus the edge-on slivers
                        if (card != null && card.isSupported) { pine.shader = card; pine.SetFloat("_Sliver", .04f); }
                    }
                    r.sharedMaterial = pine;
                }
            if (pine != null) pine.SetColor("_BaseColor", new Color(1.9f, 2f, 1.9f) * Mathf.Lerp(1f, .5f, storm));
        }

        static void EnsureProbe()
        {
            if (probe != null) return;
            QualitySettings.realtimeReflectionProbes = true;      // off in some quality levels: metal would mirror nothing
            var go = new GameObject("SiteReflection");
            go.transform.position = new Vector3(0, 5f, 0);
            probe = go.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
            probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.IndividualFaces;
            probe.resolution = 128; probe.hdr = true; probe.shadowDistance = 0f;
            probe.nearClipPlane = .5f; probe.farClipPlane = 400f;
            probe.size = new Vector3(600, 200, 600); probe.intensity = .9f;
            go.AddComponent<SiteLight>();
        }

        private void Start() => probe.RenderProbe();
    }
}
