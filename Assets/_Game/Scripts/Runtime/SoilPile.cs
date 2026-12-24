using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Jobsite.Runtime
{
    // Stockpiles and spoil were half-buried spheres with a stretched texture. Same place, same footprint, same height, but
    // shaped like tipped soil: a crest, slopes near the angle of repose, a slumped toe and lumps. All piles get it alike.
    public static class SoilPile
    {
        // The build bakes the shaped heap into the scene. A scene opened any other way still gets a collider that fits.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Hook() { SceneManager.sceneLoaded -= OnLoaded; SceneManager.sceneLoaded += OnLoaded; }
        private static void OnLoaded(Scene s, LoadSceneMode m)
        {
            foreach (var root in s.GetRootGameObjects())
                foreach (var ball in root.GetComponentsInChildren<SphereCollider>(true))
                    if (ball.enabled && IsPile(ball.name, out _)) Ground(ball.GetComponent<MeshFilter>(), HeapFor(ball.transform));
        }

        static bool IsPile(string name, out bool gravel) { var n = name.ToLowerInvariant(); gravel = n.StartsWith("gravel"); return gravel || n.StartsWith("spoil") || n.StartsWith("topsoil"); }
        static Mesh HeapFor(Transform t) => Heap(t.position.x * 1.7f + t.position.z * .9f, t.lossyScale);

        public static bool Shape(MeshFilter mf)
        {
            if (mf == null || mf.sharedMesh == null || mf.sharedMesh.name != "Sphere" || !IsPile(mf.name, out var gravel)) return false;
            mf.sharedMesh = HeapFor(mf.transform);
            Ground(mf, mf.sharedMesh);
            mf.GetComponent<MeshRenderer>().sharedMaterial = SurfaceKit.Make("soil", gravel ? new Color(.60f, .50f, .40f) : new Color(.43f, .215f, .125f));
            return true;
        }

        // The primitive came with a SphereCollider. Unity keeps those round, sized by the longest side: the 40 m trench spoil
        // became an unseen 20 m ball around the excavator and the cut. The heap itself is what stops a boot now.
        static void Ground(MeshFilter mf, Mesh heap)
        {
            if (mf.TryGetComponent<SphereCollider>(out var ball)) ball.enabled = false;
            if (!mf.TryGetComponent<MeshCollider>(out var skin)) skin = mf.gameObject.AddComponent<MeshCollider>();
            skin.sharedMesh = heap;
        }

        // Unit space of the sphere it replaces: radius .5, crest at y = .5, foot just under y = 0.
        static Mesh Heap(float seed, Vector3 size)
        {
            const int around = 72, rings = 26;
            var v = new List<Vector3>(); var t = new List<int>();
            v.Add(new Vector3(0, Top(0, 0, seed, size), 0));
            for (var r = 1; r <= rings; r++) for (var a = 0; a < around; a++)
            {
                var th = a * Mathf.PI * 2f / around; var u = r / (float)rings;
                var reach = .5f * (.95f + .09f * Mathf.PerlinNoise(seed + Mathf.Cos(th) * 1.6f + 9, seed + Mathf.Sin(th) * 1.6f + 9));
                float x = Mathf.Cos(th) * u * reach, z = Mathf.Sin(th) * u * reach;
                v.Add(new Vector3(x, r == rings ? -.03f : Mathf.Lerp(Top(x, z, seed, size), 0, Mathf.InverseLerp(.93f, 1f, u)), z));
            }
            for (var a = 0; a < around; a++) t.AddRange(new[] { 0, 1 + (a + 1) % around, 1 + a });
            for (var r = 1; r < rings; r++) for (var a = 0; a < around; a++)
            {
                int i = 1 + (r - 1) * around + a, j = 1 + (r - 1) * around + (a + 1) % around, k = i + around, l = j + around;
                t.AddRange(new[] { i, j, k, j, l, k });
            }
            var m = new Mesh { name = "SoilHeap" }; m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds(); m.RecalculateTangents();
            return m;
        }

        static float Top(float x, float z, float seed, Vector3 size)
        {
            float wx = x * size.x, wz = z * size.z, d = Mathf.Sqrt(x * x + z * z) / .5f;
            var slope = .5f * (1f - Mathf.SmoothStep(0f, 1f, d * .55f + .45f * d * d)) * 1.02f;            // rounded crest, long toe
            float N(float f) => Mathf.PerlinNoise(seed + 31 + wx * f, seed + 57 + wz * f) - .5f;
            var lumps = (N(.55f) * .34f + N(1.5f) * .16f + N(4.2f) * .06f) / Mathf.Max(.5f, size.y);       // metres, whatever the pile's size
            return Mathf.Max(0f, slope + lumps * Mathf.Clamp01((1.05f - d) * 3f));
        }
    }
}
