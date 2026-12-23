using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Jobsite.Runtime
{
    // Site soundscape (Resources/Audio, synthesized by Tools/audio/synth.py and music.py): ambience bed, 3D equipment loops
    // that tell you where the energy is (excavator diesel, saw whine, generator hum, backup alarm), and UI one-shots.
    public sealed class AudioDirector : MonoBehaviour
    {
        private static AudioDirector instance;
        private readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        private AudioSource ui, ambience;
        private static readonly List<(AudioSource s, float v)> loops = new List<(AudioSource, float)>();
        private float shownSfx = -1f;

        // Sound captions (GameSettings.SoundCaptions): sound-only cues as short bracketed text, bottom left, ~2.5 s.
        static readonly Dictionary<string, string> Captions = new Dictionary<string, string>
        {
            ["radio"] = "[radio chirp]", ["shutter"] = "[camera shutter]", ["alarm"] = "[alarm sounding]",
            ["success"] = "[confirmation chime]", ["thunder"] = "[thunder]", ["whistle"] = "[stop-work whistle]",
        };
        private UnityEngine.UI.Text captionText;
        private float captionUntil;
        public static string LastCaption { get; private set; } = "";

        private void ShowCaption(string text)
        {
            LastCaption = text;
            if (captionText == null)
            {
                var go = new GameObject("SoundCaptions", typeof(Canvas), typeof(UnityEngine.UI.CanvasScaler));
                var c = go.GetComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = 400;
                var sc = go.GetComponent<UnityEngine.UI.CanvasScaler>(); sc.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
                sc.referenceResolution = new Vector2(1920, 1080) / GameSettings.TextScale; sc.matchWidthOrHeight = 1;
                go.transform.SetParent(transform, false);
                var chip = UiKit.Strip(go.transform, "Caption", new Vector2(.02f, .175f), new Vector2(0, 0), Vector2.zero, 10, new RectOffset(12, 16, 6, 7));
                UiKit.Skin(chip.gameObject.AddComponent<UnityEngine.UI.Image>(), UiKit.A(UiKit.Surface, .8f), 9f).raycastTarget = false;
                captionText = UiKit.Label(chip, "", 22, UiKit.Soft, Vector2.zero, Vector2.one); captionText.horizontalOverflow = HorizontalWrapMode.Overflow;
            }
            captionText.text = text; captionText.transform.parent.gameObject.SetActive(true); captionUntil = Time.unscaledTime + 2.5f;
        }

        private void LateUpdate()
        {
            if (shownSfx != GameSettings.SfxVolume)
            {
                shownSfx = GameSettings.SfxVolume;
                if (ambience != null) ambience.volume = BedVolume * shownSfx;
                loops.RemoveAll(l => l.s == null); foreach (var (s, v) in loops) s.volume = v * shownSfx;
            }
            if (captionText != null && Time.unscaledTime > captionUntil) captionText.transform.parent.gameObject.SetActive(false);
        }

        public static void Play(string name, float volume = 1f)
        {
            if (instance == null) instance = new GameObject("AudioDirector").AddComponent<AudioDirector>();
            var clip = instance.Clip(name);
            if (clip != null) instance.ui.PlayOneShot(clip, volume * OneShotGain * GameSettings.SfxVolume);
            // Sound captions: sound-only cues also appear as text (the clicks are feedback for a visible press, skip them).
            if (GameSettings.SoundCaptions && Captions.TryGetValue(name, out var caption)) instance.ShowCaption(caption);
        }

        // Headroom: the bed, equipment loops and one-shots can overlap; keeping each below full scale stops the sum
        // from clipping in the browser (heard as crackle). Files are peak-normalised by Tools/audio/declick.py.
        public const float OneShotGain = 0.8f, LoopGain = 0.75f, BedVolume = 0.28f;

        private AudioClip Clip(string name)
        {
            if (!clips.TryGetValue(name, out var c)) clips[name] = c = Resources.Load<AudioClip>("Audio/" + name);
            return c;
        }

        private void Awake()
        {
            instance = this;
            ui = gameObject.AddComponent<AudioSource>(); ui.spatialBlend = 0; ui.playOnAwake = false;
        }

        private void Start()
        {
            var bed = gameObject.AddComponent<AudioSource>();
            ambience = bed; bed.clip = Clip("ambience"); bed.loop = true; bed.volume = BedVolume * GameSettings.SfxVolume; bed.spatialBlend = 0; bed.Play();
            // Equipment loops sit on the equipment the learner can see this day.
            foreach (var rig in FindObjectsByType<ExcavatorRig>(FindObjectsSortMode.None)) Loop(rig.transform, "engine_loop", 0.9f, 6, 60);
            foreach (var v in FindObjectsByType<VehicleController>(FindObjectsSortMode.None).Where(v => v.name.Contains("Dump"))) Loop(v.transform, "backup_loop", 0.5f, 5, 45);
            foreach (var c in FindObjectsByType<SiteCondition>(FindObjectsSortMode.None))
            {
                if (c.Id == "tue-dry-cutting" && c.IsHazard) Loop(c.transform, "saw_loop", 0.7f, 3, 35);
                if (c.Id.StartsWith("mon-") && c.Energy == Jobsite.Core.EnergySource.Electrical) Loop(c.transform, "generator_loop", 0.35f, 2, 18);
            }
        }

        private static void Loop(Transform at, string clip, float volume, float min, float max)
        {
            var s = at.gameObject.AddComponent<AudioSource>();
            s.clip = Resources.Load<AudioClip>("Audio/" + clip); s.loop = true; s.volume = volume * LoopGain * GameSettings.SfxVolume; loops.Add((s, volume * LoopGain));
            s.spatialBlend = 1; s.rolloffMode = AudioRolloffMode.Linear; s.minDistance = min; s.maxDistance = max;
            s.dopplerLevel = 0; s.time = Random.Range(0f, 1f) * (s.clip != null ? s.clip.length : 0); s.Play();
        }
    }
}
