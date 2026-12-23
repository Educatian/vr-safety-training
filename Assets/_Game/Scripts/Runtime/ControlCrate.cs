using UnityEngine;

namespace Jobsite.Runtime
{
    // The control kit in the learner's hands: a strapped supply crate instead of a default cube (which drew magenta in the
    // browser because its built-in material is not part of the build). About 0.45 x 0.25 x 0.35 m.
    public static class ControlCrate
    {
        public static GameObject Build(Transform parent)
        {
            var root = new GameObject("CarriedControlKit");
            root.transform.SetParent(parent, false);
            var shell = SurfaceKit.Make("plastic", new Color(.95f, .62f, .06f)); var dark = SurfaceKit.Make("rubber", new Color(.09f, .10f, .11f)); var steel = SurfaceKit.Make("steel", new Color(.62f, .64f, .66f));
            Part(root.transform, new Vector3(0, -.02f, 0), new Vector3(.45f, .19f, .35f), shell);
            Part(root.transform, new Vector3(0, .095f, 0), new Vector3(.47f, .05f, .37f), dark);
            foreach (var x in new[] { -.14f, .14f })
            {
                Part(root.transform, new Vector3(x, -.01f, 0), new Vector3(.035f, .215f, .362f), dark);
                Part(root.transform, new Vector3(x, .06f, -.186f), new Vector3(.055f, .05f, .02f), steel);
            }
            Part(root.transform, new Vector3(0, .135f, 0), new Vector3(.2f, .022f, .03f), steel);
            foreach (var x in new[] { -.09f, .09f }) Part(root.transform, new Vector3(x, .125f, 0), new Vector3(.02f, .04f, .03f), steel);
            return root;
        }

        static void Part(Transform parent, Vector3 at, Vector3 size, Material m)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "CratePart"; Object.Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false); go.transform.localPosition = at; go.transform.localScale = size;
            var r = go.GetComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            PrimitivePolish.Polish(go.GetComponent<MeshFilter>());
        }
    }
}
