using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Jobsite.Runtime
{
    // Real material response for every object that only had a flat colour (about 550 renderers). The colour stays the
    // builder's, because colours carry meaning on site (GFCI yellow, danger red, trench-box aluminium); the surface adds
    // measured grain, roughness and relief from CC0 scans (docs/AssetManifest.md). A hazard and its look-alike share the
    // same rule table, so the surface never gives an answer away (GDD: equal weathering).
    public static class SurfaceKit
    {
        public readonly struct Spec
        {
            public readonly string Map; public readonly float Metres, Variation, Bump, Metallic, Smooth, Wear, Grime; public readonly bool Upright;
            public Spec(string map, float metres, float variation, float bump, float metallic, float smooth, float wear = 0f, float grime = .35f, bool upright = false)
            { Map = map; Metres = metres; Variation = variation; Bump = bump; Metallic = metallic; Smooth = smooth; Wear = wear; Grime = grime; Upright = upright; }
        }

        static readonly Dictionary<string, Spec> specs = new Dictionary<string, Spec>
        {
            ["paint"]      = new Spec("Paint", 1.4f, .9f, .8f, .1f, .52f, .35f),            // painted steel, chipped
            ["machine"]    = new Spec("Paint", 1.8f, .7f, .5f, .1f, .62f, .25f),            // plant and lifts, glossier
            ["steel"]      = new Spec("Plate", 1.1f, 1.1f, .8f, .55f, .55f, .2f),
            ["primed"]     = new Spec("Rust", 1.5f, .9f, .8f, .25f, .38f, .4f),             // shop-primed structural steel
            ["galvanized"] = new Spec("Galvanized", .45f, .5f, .5f, .6f, .58f, 0f, .25f),
            ["aluminium"]  = new Spec("Galvanized", 1.3f, .8f, .6f, .55f, .52f, .1f, .5f),
            ["tread"]      = new Spec("Tread", .6f, .8f, 1f, .5f, .5f),
            ["corrugated"] = new Spec("Corrugated", 1.2f, .9f, 1f, .2f, .42f, .3f, .35f, true),
            ["concrete"]   = new Spec("Concrete", 2f, 1.1f, .9f, 0f, .2f),
            ["block"]      = new Spec("ConcreteWall", 2.2f, 1.2f, .9f, 0f, .18f),
            ["timber"]     = new Spec("Timber", .9f, 1.2f, 1f, 0f, .24f),
            ["timberUp"]   = new Spec("Timber", .9f, 1.2f, 1f, 0f, .24f, 0f, .35f, true),
            ["planks"]     = new Spec("Planks", 1.3f, 1.2f, 1f, 0f, .2f),
            ["plywood"]    = new Spec("Plywood", 1.5f, 1f, .7f, 0f, .26f),
            ["plastic"]    = new Spec("Plastic", .45f, .8f, .6f, 0f, .56f, 0f, .3f),
            ["rubber"]     = new Spec("Plastic", .3f, 1f, 1f, 0f, .32f, 0f, .4f),
            ["soil"]       = new Spec("Soil", 2.6f, 1.7f, 1.3f, 0f, .1f, 0f, 0f),
            ["cloth"]      = new Spec("Cloth", .25f, .9f, 1f, 0f, .1f, 0f, .1f),
            ["sign"]       = new Spec("Paint", 1.6f, .35f, .2f, 0f, .5f, 0f, .2f),
        };

        // First match wins: object name, then material name.
        static readonly (string key, string spec)[] byName =
        {
            ("conex", "corrugated"), ("trenchbox", "aluminium"), ("trench", "aluminium"), ("spreader", "steel"), ("screenbar", "galvanized"),
            ("rung", "machine"), ("ladder", "machine"), ("dowel", "primed"), ("rebar", "primed"), ("beam", "primed"), ("primedsteel", "primed"),
            ("column", "primed"), ("girder", "primed"), ("joist", "primed"), ("boom", "machine"), ("jib", "machine"), ("outrigger", "machine"), ("jack", "steel"), ("float", "steel"),
            ("cranemat", "timber"), ("mat_", "timber"), ("cleat", "timberUp"), ("stake", "timberUp"), ("lath", "timberUp"), ("signinpost", "timberUp"), ("signpost", "timberUp"),
            ("utilitypole", "timberUp"), ("crossarm", "timber"), ("plywood", "plywood"), ("toeboard", "timber"), ("plank", "planks"),
            ("cord", "rubber"), ("hose", "rubber"), ("jacket", "rubber"), ("gfci", "plastic"), ("spider", "plastic"), ("cooler", "plastic"), ("cups", "plastic"), ("cap", "plastic"), ("trough", "plastic"),
            ("ramp", "rubber"), ("cone", "plastic"), ("hardhat", "plastic"), ("glasses", "plastic"), ("tire", "rubber"), ("wheel", "rubber"),
            ("sling", "cloth"), ("vest", "cloth"), ("glove", "cloth"), ("lifeline", "cloth"), ("tagline", "cloth"), ("flagging", "cloth"), ("strap", "cloth"), ("tarp", "cloth"),
            ("hoistline", "galvanized"), ("wirerope", "galvanized"), ("wire", "galvanized"), ("cable", "galvanized"), ("conductor", "galvanized"),
            ("table", "steel"), ("rack", "paint"), ("board", "sign"), ("sign", "sign"), ("tag", "sign"), ("rail", "machine"), ("stanchion", "galvanized"), ("fuel", "paint"),
            ("scaffold", "galvanized"), ("galv", "galvanized"), ("parapet", "block"), ("block", "block"), ("concrete", "concrete"), ("slab", "concrete"), ("floor", "concrete"), ("footing", "concrete"),
            ("chute", "plastic"), ("lift", "machine"), ("tank", "paint"), ("panel", "paint"), ("orange", "plastic"), ("steel", "steel"),
        };

        // Marks, wires and see-through parts that must stay as authored.
        static readonly string[] keep = { "acrylic", "glass", "water", "sky", "impostor", "decal", "pink", "beacon", "marker", "ground", "terrain", "soil", "spoil", "rut", "npc_", "eye", "body", "face", "hair" };

        static readonly Dictionary<string, Material> cache = new Dictionary<string, Material>();
        static readonly Dictionary<string, Texture2D> maps = new Dictionary<string, Texture2D>();
        static Shader shader;
        public static int Dressed { get; private set; }

        public static Shader SurfaceShader => shader != null ? shader : shader = Resources.Load<Shader>("Shaders/JobsiteSurface");

        public static int Apply(Scene scene)
        {
            Dressed = 0;
            if (!scene.IsValid() || !scene.isLoaded) return 0;
            foreach (var root in scene.GetRootGameObjects())
                foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
                    if (SoilPile.Shape(r.GetComponent<MeshFilter>()) || Dress(r)) Dressed++;
            return Dressed;
        }

        public static bool Dress(Renderer r, string spec = null)
        {
            if (r == null || SurfaceShader == null) return false;
            var mats = r.sharedMaterials; var changed = false;
            for (var i = 0; i < mats.Length; i++)
            {
                if (Bleached(mats[i])) { mats[i] = Toned(mats[i]); changed = true; continue; }
                if (!Flat(mats[i])) continue;
                var s = spec ?? Pick(r.name, mats[i].name);
                if (s == null) continue;
                mats[i] = From(mats[i], s); changed = true;
            }
            if (changed) r.sharedMaterials = mats;
            return changed;
        }

        // A new surface in a given colour, for objects built at runtime.
        public static Material Make(string spec, Color c, float? metallic = null, float? smooth = null)
        {
            var s = specs[spec];
            var metal = metallic ?? s.Metallic; var sm = smooth ?? s.Smooth;
            var key = $"{spec}|{ColorUtility.ToHtmlStringRGB(c)}|{metal:F2}|{sm:F2}";
            if (cache.TryGetValue(key, out var m) && m != null) return m;
            if (SurfaceShader == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "M_Surf_" + spec };
                m.SetColor("_BaseColor", c); m.SetFloat("_Metallic", metal); m.SetFloat("_Smoothness", sm);
                return cache[key] = m;
            }
            m = new Material(SurfaceShader) { name = "M_Surf_" + spec, enableInstancing = true };
            m.SetColor("_BaseColor", c); m.SetTexture("_Detail", Map(s.Map));
            m.SetFloat("_Metres", s.Metres); m.SetFloat("_Variation", s.Variation); m.SetFloat("_Bump", s.Bump);
            m.SetFloat("_Metallic", metal); m.SetFloat("_Smoothness", sm); m.SetFloat("_Wear", s.Wear); m.SetFloat("_Grime", s.Grime);
            m.SetFloat("_Upright", s.Upright ? 1f : 0f);
            return cache[key] = m;
        }

        static Material From(Material src, string spec)
        {
            var c = src.HasProperty("_BaseColor") ? src.GetColor("_BaseColor") : src.color;
            var m = Make(spec, Natural(c, spec == "concrete" || spec == "block" ? .66f : .76f));
            if (src.IsKeywordEnabled("_EMISSION") && src.HasProperty("_EmissionColor") && src.GetColor("_EmissionColor").maxColorComponent > .01f)
            { m = new Material(m); m.SetColor("_EmissionColor", src.GetColor("_EmissionColor")); }
            return m;
        }

        // Pure white and near-black read as holes in the picture once lit; pull both into a physically plausible range.
        static Color Natural(Color c, float top)
        {
            float P(float v) => Mathf.Clamp(v, .045f, top);
            return new Color(P(c.r), P(c.g), P(c.b), 1f);
        }

        // Photographed deck, slab and siding textures are near white as painted; in full sun they lost all detail.
        static bool Bleached(Material m) => m != null && m.name.StartsWith("M_HF_") && !m.name.EndsWith("_Toned") && m.HasProperty("_BaseColor") && Mathf.Min(m.GetColor("_BaseColor").r, m.GetColor("_BaseColor").b) > .9f
            && (m.name.Contains("MetalDeck") || m.name.Contains("ConcreteSlab") || m.name.Contains("TrailerSiding"));
        static readonly Dictionary<Material, Material> toned = new Dictionary<Material, Material>();
        static Material Toned(Material m)
        {
            if (toned.TryGetValue(m, out var t) && t != null) return t;
            t = new Material(m) { name = m.name + "_Toned" }; t.SetColor("_BaseColor", m.name.Contains("Trailer") ? new Color(.8f, .79f, .76f) : new Color(.67f, .68f, .69f));
            return toned[m] = t;
        }

        static bool Flat(Material m)
        {
            if (m == null || m.shader == null || m.shader.name != "Universal Render Pipeline/Lit") return false;
            if (m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap") != null) return false;
            if (m.HasProperty("_BumpMap") && m.GetTexture("_BumpMap") != null) return false;
            if (m.HasProperty("_Surface") && m.GetFloat("_Surface") > .5f) return false;
            if (m.HasProperty("_AlphaClip") && m.GetFloat("_AlphaClip") > .5f) return false;
            return m.renderQueue < 2450;
        }

        public static string Pick(string obj, string mat)
        {
            string o = (obj ?? "").ToLowerInvariant(), m = (mat ?? "").ToLowerInvariant();
            foreach (var k in keep) if (o.Contains(k) || m.Contains(k)) return null;
            foreach (var (key, spec) in byName) if (o.Contains(key)) return spec;
            foreach (var (key, spec) in byName) if (m.Contains(key)) return spec;
            return "paint";
        }

        static Texture2D Map(string name)
        {
            if (maps.TryGetValue(name, out var t) && t != null) return t;
            return maps[name] = Resources.Load<Texture2D>("Surfaces/T_Surf_" + name);
        }
    }
}
