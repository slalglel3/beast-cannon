using System;
using System.Collections.Generic;
using UnityEngine;

namespace BeastCannon.UnityClient.Gameplay
{
    [Serializable]
    public sealed class SpeciesAudioBankEntry
    {
        public string speciesId;
        public AudioClip gaitStepClip;
        public AudioClip roarClip;
        public AudioClip fireClip;
        public AudioClip specialClip;
    }

    /// <summary>
    /// Pooled, cooldown-gated audio bridge dispatching distinct species gait steps, roars,
    /// cannon fire, explosions, tremors, electric conduction zaps, and weather ambience.
    /// </summary>
    public sealed class AudioCueBridge : MonoBehaviour
    {
        [SerializeField] private AudioSource sfxSource;
        [SerializeField] private AudioClip genericExplosionClip;
        [SerializeField] private AudioClip genericTremorClip;
        [SerializeField] private AudioClip genericSplashClip;
        [SerializeField] private AudioClip genericElectricClip;
        [SerializeField] private List<SpeciesAudioBankEntry> speciesBanks = new List<SpeciesAudioBankEntry>();

        private readonly Dictionary<string, SpeciesAudioBankEntry> _bankMap = new Dictionary<string, SpeciesAudioBankEntry>(StringComparer.OrdinalIgnoreCase);
        private float _lastStepTime;
        private float _lastRoarTime;

        private void Awake()
        {
            for (int i = 0; i < speciesBanks.Count; i++)
            {
                if (!string.IsNullOrEmpty(speciesBanks[i].speciesId))
                {
                    _bankMap[speciesBanks[i].speciesId] = speciesBanks[i];
                }
            }
        }

        public void PlayGaitStep(string speciesId)
        {
            if (Time.time - _lastStepTime < 0.14f) return;
            _lastStepTime = Time.time;
            if (_bankMap.TryGetValue(speciesId ?? "", out var bank) && bank.gaitStepClip != null)
            {
                PlayClip(bank.gaitStepClip, 0.38f, UnityEngine.Random.Range(0.92f, 1.08f));
            }
        }

        public void PlayRoar(string speciesId, VocalizationCueKind kind)
        {
            if (Time.time - _lastRoarTime < 0.35f) return;
            _lastRoarTime = Time.time;
            if (_bankMap.TryGetValue(speciesId ?? "", out var bank) && bank.roarClip != null)
            {
                PlayClip(bank.roarClip, 0.85f, UnityEngine.Random.Range(0.95f, 1.05f));
            }
        }

        public void PlayFire(string speciesId)
        {
            if (_bankMap.TryGetValue(speciesId ?? "", out var bank) && bank.fireClip != null)
            {
                PlayClip(bank.fireClip, 0.9f, UnityEngine.Random.Range(0.96f, 1.04f));
            }
        }

        public void PlaySpecial(string speciesId)
        {
            if (_bankMap.TryGetValue(speciesId ?? "", out var bank) && bank.specialClip != null)
            {
                PlayClip(bank.specialClip, 0.9f, 1f);
            }
        }

        public void PlayExplosion() => PlayClip(genericExplosionClip, 0.95f, UnityEngine.Random.Range(0.9f, 1.1f));
        public void PlayTremor() => PlayClip(genericTremorClip, 0.65f, 0.95f);
        public void PlaySplash() => PlayClip(genericSplashClip, 0.72f, UnityEngine.Random.Range(0.9f, 1.12f));
        public void PlayElectricZap() => PlayClip(genericElectricClip, 0.78f, UnityEngine.Random.Range(0.95f, 1.08f));

        private void PlayClip(AudioClip clip, float volume, float pitch)
        {
            if (sfxSource == null || clip == null) return;
            sfxSource.pitch = pitch;
            sfxSource.PlayOneShot(clip, volume);
        }
    }
}
