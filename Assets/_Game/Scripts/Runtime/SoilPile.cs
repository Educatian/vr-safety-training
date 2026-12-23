using System.Collections.Generic;
using UnityEngine;

namespace Jobsite.Runtime
{
    // Stockpiles and spoil were half-buried spheres with a stretched texture. Same place, same footprint, same height, but
    // shaped like tipped soil: a crest, slopes near the angle of repose, a slumped toe and lumps. All piles get it alike.
    public static class SoilPile
    {
        public static bool Shape(MeshFilter mf)
        {
            if (mf == null || mf.sharedMesh == null || mf.sharedMesh.name != "Sphere") return false;
            var n = mf.name.ToLowerInvariant();
            var gravel = n.StartsWith("gravel"); if (!gravel && !n.StartsWith("spoil") && !n.StartsWith("topsoil")) return false;
            var p = mf.transform.position; mf.sharedMesh = Heap(p.x * 1.7f + p.z * .9f, mf.transform.lossyScale);
            mf.GetComponent<MeshRenderer>().sharedMaterial = SurfaceKit.Make("soil", gravel ? new Color(.60f, .50f, .40f) : new Color(.43f, .215f, .125f));
            return true;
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
