using UnityEngine;

namespace Jobsite.Runtime
{
    // What the learner collects control kits from: a steel shelf unit with stock on it, standing where the scene keeps a
    // plain 2 x 1.8 x 0.6 m block. The block stays as the collider the E ray hits; only its drawing is replaced.
    public static class SupplyRack
    {
        public static void Dress(ControlSupply supply)
        {
            var block = supply.GetComponent<MeshRenderer>();
            if (block == null || !block.enabled) return;
            block.enabled = false;
            var root = new GameObject("SupplyRackDrawing").transform;
            root.SetPositionAndRotation(supply.transform.position, supply.transform.rotation); root.SetParent(supply.transform.parent, true);
            var post = SurfaceKit.Make("paint", new Color(.10f, .24f, .44f)); var beam = SurfaceKit.Make("paint", new Color(.90f, .42f, .08f));
            var deck = SurfaceKit.Make("plywood", new Color(.72f, .56f, .38f)); var bin = SurfaceKit.Make("plastic", new Color(.95f, .66f, .08f));
            var dark = SurfaceKit.Make("rubber", new Color(.10f, .11f, .12f)); var steel = SurfaceKit.Make("steel", new Color(.62f, .64f, .66f)); var orange = SurfaceKit.Make("plastic", new Color(.93f, .33f, .06f));
            foreach (var x in new[] { -.96f, .96f }) foreach (var z in new[] { -.26f, .26f })
            {
                Part(root, new Vector3(x, 0, z), new Vector3(.07f, 1.8f, .07f), post);
                Part(root, new Vector3(x, -.885f, z), new Vector3(.13f, .03f, .13f), steel);
            }
            foreach (var x in new[] { -.96f, .96f }) foreach (var y in new[] { -.55f, .1f, .7f }) Part(root, new Vector3(x, y, 0), new Vector3(.04f, .04f, .5f), post);
            foreach (var y in new[] { -.68f, -.08f, .5f })
            {
                foreach (var z in new[] { -.26f, .26f }) Part(root, new Vector3(0, y, z), new Vector3(1.86f, .09f, .045f), beam);
                Part(root, new Vector3(0, y + .055f, 0), new Vector3(1.86f, .025f, .5f), deck);
            }
            // Stock: kit crates, guardrail posts, cones' worth of colour. Nothing here is a hazard or a clue.
            foreach (var (x, y, w, h, m) in new[] { (-.62f, -.61f, .5f, .3f, bin), (-.04f, -.61f, .5f, .26f, dark), (.58f, -.61f, .56f, .34f, bin), (-.55f, -.01f, .62f, .28f, dark), (.2f, -.01f, .42f, .32f, orange), (.68f, -.01f, .4f, .24f, bin) })
            {
                Part(root, new Vector3(x, y + h / 2, 0), new Vector3(w, h, .42f), m);
                Part(root, new Vector3(x, y + h + .012f, 0), new Vector3(w + .02f, .03f, .44f), m == dark ? bin : dark);
                foreach (var z in new[] { -.215f, .215f }) Part(root, new Vector3(x, y + h * .55f, z), new Vector3(.12f, .05f, .02f), steel);
            }
            for (var i = 0; i < 6; i++) Part(root, new Vector3(-.05f + (i % 2) * .02f, .6f + (i / 3) * .06f, -.12f + (i % 3) * .09f), new Vector3(1.6f, .05f, .05f), i % 2 == 0 ? steel : bin);
        }

        static void Part(Transform parent, Vector3 at, Vector3 size, Material m)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "RackPart"; Object.Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false); go.transform.localPosition = at; go.transform.localScale = size;
            go.GetComponent<MeshRenderer>().sharedMaterial = m;
            PrimitivePolish.Polish(go.GetComponent<MeshFilter>());
        }
    }
}
