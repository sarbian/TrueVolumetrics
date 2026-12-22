using UnityEngine;

namespace TrueVolumetrics
{
    /// <summary>The pop, made in memory and played flat, as loud as the game's ambience.</summary>
    internal sealed class PopSound
    {
        private const int Rate = 44100;

        private readonly GameObject  _object;
        private readonly AudioClip   _clip;
        private readonly AudioSource _source;

        public PopSound()
        {
            float[] wave = PopWave.Samples(Rate);

            _clip = AudioClip.Create("TrueVolumetrics pop", wave.Length, 1, Rate, false);
            _clip.SetData(wave, 0);

            _object = new GameObject("TrueVolumetrics pop");
            Object.DontDestroyOnLoad(_object);

            _source              = _object.AddComponent<AudioSource>();
            _source.playOnAwake  = false;
            _source.spatialBlend = 0;
            _source.clip         = _clip;
        }

        public void Play()
        {
            _source.volume = GameSettings.AMBIENCE_VOLUME;
            _source.Play();
        }

        public void Destroy()
        {
            // Not by way of the source: when the game quits, it can be destroyed already, and then has no gameObject.
            Object.Destroy(_object);
            Object.Destroy(_clip);
        }
    }
}
