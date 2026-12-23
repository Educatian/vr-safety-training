using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Jobsite.Editor
{
    // The face rig (Tools/blender/npc_face_rig.py) left crumpled triangles round the lids and lips of the named cast, which
    // caught the sun as bright specks. On import the shading normals of the face are
    // averaged over about a centimetre. No vertex moves (that would smear the painted eyes and teeth), so blinks, moods
    // and visemes are unchanged.
    // Every distance is a fraction of the gap between the eyes, whatever unit the mesh uses.
    public sealed class NpcFaceSmooth : AssetPostprocessor
    {
        public override uint GetVersion() => 4;

        private void OnPostprocessModel(GameObject root)
        {
            if (!assetPath.Contains("/TR-3D/NPC/")) return;
            foreach (var r in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (r.sharedMesh != null && r.sharedMesh.GetBlendShapeIndex("blink_L") >= 0) Smooth(r);
        }

        private static void Smooth(SkinnedMeshRenderer r)
        {
            var mesh = r.sharedMesh; var binds = mesh.bindposes;
            Vector3? Bone(string n) { var i = System.Array.FindIndex(r.bones, b => b != null && b.name.EndsWith(n)); return i < 0 ? (Vector3?)null : binds[i].inverse.MultiplyPoint3x4(Vector3.zero); }
            Vector3? el = Bone("eye_L"), er = Bone("eye_R"), hips = Bone("Hips"), head = Bone("Head");
            if (el == null || er == null || hips == null || head == null) return;
            var gap = Vector3.Distance(el.Value, er.Value); if (gap < 1e-5f) return;
            var up = (head.Value - hips.Value).normalized; var mid = (el.Value + er.Value) / 2;
            var fwd = Vector3.ProjectOnPlane(mid - head.Value, up).normalized;

            var v = mesh.vertices; var region = Enumerable.Range(0, v.Length).Where(i =>
            {
                var o = v[i] - mid; var h = Vector3.Dot(o, up) / gap;
                return h > -2.1f && h < .75f && Vector3.Dot(o, fwd) > -1.1f * gap && o.magnitude < 2.4f * gap;
            }).ToArray();

            // Shading: area-weighted face normals, then a soft average, fading out before the hat and the jaw line
            var tri = mesh.triangles; var acc = new Vector3[v.Length];
            for (var t = 0; t < tri.Length; t += 3)
            {
                var n = Vector3.Cross(v[tri[t + 1]] - v[tri[t]], v[tri[t + 2]] - v[tri[t]]);
                for (var c = 0; c < 3; c++) acc[tri[t + c]] += n;
            }
            var normals = mesh.normals; var pos = region.Select(i => v[i]).ToArray(); var raw = region.Select(i => acc[i]).ToArray();
            for (var k = 0; k < region.Length; k++)
            {
                var i = region[k]; var h = Vector3.Dot(v[i] - mid, up) / gap;
                var w = Mathf.Clamp01((.55f - h) / .25f) * Mathf.Clamp01((h + 2.0f) / .4f);
                if (w <= 0f) continue;
                var n = Average(v[i], pos, raw, .11f * gap).normalized;
                if (n.sqrMagnitude > .5f && Vector3.Dot(n, normals[i]) > -.2f) normals[i] = Vector3.Slerp(normals[i], n, w).normalized;
            }
            mesh.normals = normals;
            Debug.Log($"[NpcFaceSmooth] {r.name}: {region.Length} face vertices");
        }

        private static Vector3 Average(Vector3 p, Vector3[] at, Vector3[] value, float sigma)
        {
            var sum = Vector3.zero; var total = 0f; var reach = sigma * sigma * 6.25f;
            for (var j = 0; j < at.Length; j++)
            {
                var d = (at[j] - p).sqrMagnitude; if (d > reach) continue;
                var w = Mathf.Exp(-d / (2f * sigma * sigma)); sum += value[j] * w; total += w;
            }
            return total > 0f ? sum / total : p;
        }
    }
}
