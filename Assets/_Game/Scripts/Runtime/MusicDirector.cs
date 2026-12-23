using Jobsite.Core;
using UnityEngine;

namespace Jobsite.Runtime
{
    // Music by mood (Tools/audio/music.py): calm while walking, tension while a hazard the learner already reported is still
    // open, somebody got hurt, or the shift is nearly over, and a warm bed for the debrief. Tension never follows a hazard
    // that has not been found, so the music cannot be used as a detector (GDD pillar 1).
    public sealed class MusicDirector : MonoBehaviour
    {
        enum Mood { Calm, Tension, Debrief }
        const float Bed = .34f, Fade = 2.6f;
        static MusicDirector instance;

        private readonly AudioSource[] beds = new AudioSource[3];
        private ShiftDirector director; private EpisodeDirector episode;
        private float incidentUntil, stopUntil, nextLook; private Mood mood;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (instance != null) return;
            var go = new GameObject("MusicDirector"); DontDestroyOnLoad(go); instance = go.AddComponent<MusicDirector>();
        }

        public static void Incident() { if (instance != null) instance.incidentUntil = Time.unscaledTime + 25f; }

        private void Start()
        {
            var names = new[] { "music_calm", "music_tension", "music_debrief" };
            for (var i = 0; i < 3; i++)
            {
                var s = beds[i] = gameObject.AddComponent<AudioSource>();
                s.clip = Resources.Load<AudioClip>("Audio/" + names[i]); s.loop = true; s.spatialBlend = 0; s.volume = 0; s.ignoreListenerPause = true; s.priority = 0;
            }
        }

        private Mood Read()
        {
            if (director == null) director = FindFirstObjectByType<ShiftDirector>();
            if (episode == null) episode = FindFirstObjectByType<EpisodeDirector>();
            if (director == null || director.Session == null || episode != null && episode.Current != EpisodeDirector.State.Playing) return Mood.Calm;
            if (director.Current == ShiftDirector.Phase.Closed) return Mood.Debrief;
            if (director.Current != ShiftDirector.Phase.Shift) return Mood.Calm;
            var late = director.Session.Clock > ShiftDirector.ShiftLength - 75f || ArcadeMode.Active && ArcadeRules.RealSeconds - director.ArcadeRealUsed < 45f;
            return late || director.OpenCount > 0 || Time.unscaledTime < incidentUntil ? Mood.Tension : Mood.Calm;
        }

        private void Update()
        {
            if (Time.unscaledTime >= nextLook) { nextLook = Time.unscaledTime + .5f; mood = Read(); }
            var speaking = PauseMenu.Paused ? .45f : EpisodeDirector.Speaking ? .4f : 1f;       // under voices and the pause screen
            var step = Time.unscaledDeltaTime / Fade * Bed;
            for (var i = 0; i < 3; i++)
            {
                var s = beds[i]; if (s == null || s.clip == null) continue;
                var want = i == (int)mood ? Bed * GameSettings.MusicVolume * speaking : 0f;
                s.volume = Mathf.MoveTowards(s.volume, want, step);
                if (s.volume > 0f && !s.isPlaying) { s.Play(); }
                else if (s.volume <= 0f && s.isPlaying && want <= 0f) s.Pause();
            }
        }
    }
}
