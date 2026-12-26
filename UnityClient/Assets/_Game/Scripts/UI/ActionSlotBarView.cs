using System;
using UnityEngine;
using UnityEngine.UI;

namespace BeastCannon.UnityClient.UI
{
    [Serializable]
    public sealed class ActionSlotUiRefs
    {
        public Button button;
        public Image icon;
        public Image cooldownOverlay;
        public Image activeBorder;
        public Text labelText;
    }

    /// <summary>
    /// 6-slot metallic action bar: Basic, Special, Ultimate/Context, and 3 Consumable items.
    /// </summary>
    public sealed class ActionSlotBarView : MonoBehaviour
    {
        [SerializeField] private ActionSlotUiRefs[] slots = new ActionSlotUiRefs[6];

        public event Action<int> OnSlotClicked;

        private void Awake()
        {
            for (int i = 0; i < slots.Length; i++)
            {
                int idx = i;
                if (slots[i]?.button != null)
                {
                    slots[i].button.onClick.AddListener(() => OnSlotClicked?.Invoke(idx));
                }
            }
        }

        public void SetSlot(int index, Sprite icon, string label, bool selected, bool usable, float cooldown01 = 0f)
        {
            if (index < 0 || index >= slots.Length || slots[index] == null) return;
            var s = slots[index];
            if (s.icon != null && icon != null) s.icon.sprite = icon;
            if (s.labelText != null) s.labelText.text = label ?? string.Empty;
            if (s.activeBorder != null) s.activeBorder.enabled = selected;
            if (s.cooldownOverlay != null)
            {
                s.cooldownOverlay.fillAmount = Mathf.Clamp01(cooldown01);
                s.cooldownOverlay.enabled = cooldown01 > 0.01f;
            }
            if (s.button != null) s.button.interactable = usable && cooldown01 <= 0.01f;
        }
    }
}
