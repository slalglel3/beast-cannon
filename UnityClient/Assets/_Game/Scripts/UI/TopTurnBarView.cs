using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using BeastCannon.UnityClient.Data;

namespace BeastCannon.UnityClient.UI
{
    /// <summary>
    /// Top battle bar: up to 8-player round-robin turn queue with team badges,
    /// 15s countdown timer, wind gauge, weather forecast icon, ping & emote buttons.
    /// </summary>
    public sealed class TopTurnBarView : MonoBehaviour
    {
        [Header("Turn Queue")]
        [SerializeField] private Transform badgeContainer;
        [SerializeField] private Text timerText;
        [SerializeField] private Image timerFillRing;

        [Header("Wind & Weather Forecast")]
        [SerializeField] private RectTransform windArrow;
        [SerializeField] private Text windValueText;
        [SerializeField] private Image currentWeatherIcon;
        [SerializeField] private Image nextWeatherForecastIcon;
        [SerializeField] private Text weatherLabelText;

        [Header("Weather Sprites")]
        [SerializeField] private Sprite clearSprite;
        [SerializeField] private Sprite rainSprite;
        [SerializeField] private Sprite gustSprite;
        [SerializeField] private Sprite highTideSprite;
        [SerializeField] private Sprite lowTideSprite;

        public event Action<string> OnPingClicked;
        public event Action<string> OnEmoteClicked;

        public void SetTurnQueue(IReadOnlyList<TurnPlayerBadgeDto> players)
        {
            // Scene prefab populates pooled badge widgets matching player count (2..8)
            // Keep UI references lightweight without per-frame allocations.
            if (badgeContainer == null || players == null) return;
            for (int i = 0; i < badgeContainer.childCount; i++)
            {
                var child = badgeContainer.GetChild(i).gameObject;
                bool show = i < players.Count;
                child.SetActive(show);
                if (!show) continue;
                var p = players[i];
                var label = child.GetComponentInChildren<Text>();
                if (label != null)
                {
                    label.text = $"{p.displayName} {(p.hasBleedAlert ? "⚠" : "")}".Trim();
                }
                var img = child.GetComponent<Image>();
                if (img != null && ColorUtility.TryParseHtmlString(p.teamColorHex ?? "#3aa8e8", out Color col))
                {
                    col.a = p.isAlive ? (p.isActive ? 1f : 0.65f) : 0.25f;
                    img.color = col;
                }
            }
        }

        public void SetTimer(float remainingSec, float maxSec = 15f)
        {
            float clamped = Mathf.Max(0f, remainingSec);
            if (timerText != null) timerText.text = $"{Mathf.CeilToInt(clamped)}s";
            if (timerFillRing != null)
            {
                timerFillRing.fillAmount = maxSec > 0.01f ? clamped / maxSec : 0f;
                timerFillRing.color = clamped <= 4f
                    ? new Color(1f, 0.56f, 0.14f)
                    : new Color(0.24f, 0.88f, 0.56f);
            }
        }

        public void SetWind(float windStrength)
        {
            if (windValueText != null)
            {
                string dir = windStrength > 0.05f ? "→" : (windStrength < -0.05f ? "←" : "•");
                windValueText.text = $"{dir} {Mathf.Abs(windStrength):0.0}";
            }
            if (windArrow != null)
            {
                float scaleX = windStrength < 0f ? -1f : 1f;
                windArrow.localScale = new Vector3(scaleX, 1f, 1f);
            }
        }

        public void SetWeather(WeatherKind current, WeatherKind nextForecast)
        {
            if (currentWeatherIcon != null) currentWeatherIcon.sprite = SpriteFor(current);
            if (nextWeatherForecastIcon != null) nextWeatherForecastIcon.sprite = SpriteFor(nextForecast);
            if (weatherLabelText != null) weatherLabelText.text = $"{current} → {nextForecast}";
        }

        public void TriggerPing(string pingType) => OnPingClicked?.Invoke(pingType);
        public void TriggerEmote(string emoteType) => OnEmoteClicked?.Invoke(emoteType);

        private Sprite SpriteFor(WeatherKind w)
        {
            switch (w)
            {
                case WeatherKind.RainShower: return rainSprite;
                case WeatherKind.Gust: return gustSprite;
                case WeatherKind.HighTide: return highTideSprite;
                case WeatherKind.LowTide: return lowTideSprite;
                default: return clearSprite;
            }
        }
    }
}
