using System.Collections.Generic;
using UnityEngine;

namespace ScrapFactory
{
    internal sealed class FactoryAudio : MonoBehaviour
    {
        private static FactoryAudio instance;
        private readonly Dictionary<string, AudioClip> clips = new();
        private AudioSource effects, ambience, music;
        private const string RunMusic = "P09A";
        private FactoryGame owner;
        private ResourceRequest runMusicRequest;

        private static FactoryAudio Get()
        {
            if (instance) return instance;
            var root = new GameObject("Scrap Factory Audio");
            DontDestroyOnLoad(root);
            instance = root.AddComponent<FactoryAudio>();
            instance.effects = root.AddComponent<AudioSource>();
            instance.ambience = root.AddComponent<AudioSource>();
            instance.music = root.AddComponent<AudioSource>();
            FactoryInterface.ApplySound();
            return instance;
        }

        private AudioClip Clip(string id)
        {
            if (!clips.TryGetValue(id, out var clip))
                clips[id] = clip = Resources.Load<AudioClip>("FactoryAudio/" + id);
            return clip;
        }

        internal static void Play(string id, float volume = .55f)
        {
            var audio = Get();
            var clip = audio.Clip(id);
            if (clip) audio.effects.PlayOneShot(clip, volume);
        }

        internal static void Bind(FactoryGame game)
        {
            var audio = Get();
            audio.owner = game;
            if (audio.runMusicRequest == null && !audio.clips.ContainsKey(RunMusic))
                audio.runMusicRequest = Resources.LoadAsync<AudioClip>("FactoryAudio/" + RunMusic);
        }

        private void Update()
        {
            if (runMusicRequest != null && runMusicRequest.isDone)
            {
                var clip = runMusicRequest.asset as AudioClip;
                clips[RunMusic] = clip;
                if (clip) clip.LoadAudioData();
                runMusicRequest = null;
            }
            Loop(ambience, "N16A", owner, owner && !owner.IsPaused, .13f);
            bool timedRun = owner && !owner.IsPractice && owner.State == FactoryGame.RunState.Playing;
            if (runMusicRequest != null) return;
            if (timedRun && clips.TryGetValue(RunMusic, out var runClip) && runClip &&
                runClip.loadState != AudioDataLoadState.Loaded) return;
            Loop(music, RunMusic, timedRun, timedRun && !owner.IsPaused, .17f);
        }

        private void Loop(AudioSource source, string id, bool inUse, bool active, float volume)
        {
            if (!inUse)
            {
                if (source.clip)
                {
                    source.Stop();
                    source.clip = null;
                }
                return;
            }

            if (!active)
            {
                if (source.isPlaying) source.Pause();
                return;
            }

            if (source.isPlaying) return;
            if (source.clip)
            {
                source.UnPause();
                return;
            }

            source.clip = Clip(id);
            source.loop = true;
            source.volume = volume;
            if (source.clip) source.Play();
        }
    }
}
