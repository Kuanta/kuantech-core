using System.Collections.Generic;
using Kuantech.Core.UI;
using Kuantech.Midcore;
using Kuantech.Rpg;
using Kuantech.Rpg.Skills;
using Kuantech.Utils;
using Sirenix.OdinInspector;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Kuantech.RogueLike
{
    public class PerkSelectionCard : UIElement
    {
        [Header("Components")]
        [SerializeField] private TMP_Text PerkName;
        [SerializeField] private TMP_Text PerkRank;
        [SerializeField] private TMP_Text PerkDescription;
        [SerializeField] private Image PerkIcon;

        [Header("Button")]
        [SerializeField] private Button SelectButton;

        public UnityAction<PerkSelectionData> OnSelect;

        private PerkSelectionData _selectionData;
        private PerkColorifier[] _colorifiers;
        private readonly List<Color> _palette = new List<Color>();

        private void Start()
        {
            SelectButton.onClick.AddListener(OnClickedHandler);
        }  
        public void SetPerk(PerkSelectionData selectionData)
        {
            _selectionData = selectionData;
            // PerkRank is zero-based (0 = the first rank, see PerkSelectionHandler), the player reads it from 1.
            int displayRank = _selectionData.PerkRank + 1;
            if(PerkName != null) PerkName.text = $"{_selectionData.PerkAsset.GetName()} {displayRank}";
            // BuildDescription, not GetDescription: the raw description is a template with {Placeholders}
            // that must be filled with this rank's values.
            //
            // Ask the game's progression for any overrides it would apply to this perk (e.g. an equipped,
            // ranked-up item that rescales the perk it grants) -- otherwise the card would show stale
            // asset-authored numbers while picking it actually applies the scaled ones.
            List<SkillVariableData> variableOverrides = ProgressionManager.GetPerkVariableOverrides(_selectionData.PerkAsset);
            if(PerkDescription != null) PerkDescription.text = _selectionData.PerkAsset.BuildDescription(_selectionData.PerkRank, variableOverrides);
            if(PerkRank != null) PerkRank.text = displayRank.Stringfy();
            if(PerkIcon != null) PerkIcon.sprite = _selectionData.PerkAsset.GetIcon();

            // A perk with no main color set (all zero) keeps the card as authored, instead of going black.
            // Alpha is not checked: most perks were authored with alpha 0 and a real color, and the
            // colorifiers set their own alpha anyway.
            _selectionData.PerkAsset.GetPalette(_palette);
            if (!PerkColorifier.IsUnset(_palette[0])) Colorify(_palette);
        }

        /// <summary>
        /// Paints every <see cref="PerkColorifier"/> under this card. The palette is
        /// [Main color, Additional color 0, Additional color 1...]; each colorifier picks its own index.
        /// </summary>
        public void Colorify(IReadOnlyList<Color> palette)
        {
            if (_colorifiers == null) _colorifiers = GetComponentsInChildren<PerkColorifier>(true);
            foreach (PerkColorifier colorifier in _colorifiers)
            {
                colorifier.Colorify(palette);
            }
        }

        /// <summary>
        /// Editor test: paints the card exactly as the game does when this perk arrives (its main and
        /// additional colors). It paints the real graphics, so saving the prefab afterwards keeps those colors.
        /// </summary>
        [Button("Test Colorify (Perk)")]
        private void TestColorifyPerk(PerkAsset perk)
        {
            if (perk == null) return;
            _colorifiers = null; // colorifiers may have been added since the last run
            perk.GetPalette(_palette);
            Colorify(_palette);
        }

        /// <summary>Editor test with one color only: every colorifier falls back to it.</summary>
        [Button("Test Colorify (Color)")]
        private void TestColorify(Color mainColor)
        {
            _colorifiers = null;
            _palette.Clear();
            _palette.Add(mainColor);
            Colorify(_palette);
        }

        private void OnClickedHandler()
        {
            OnSelect?.Invoke(_selectionData);    
        }
    }
}