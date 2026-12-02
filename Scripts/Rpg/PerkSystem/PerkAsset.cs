using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using Kuantech.Core;
using Kuantech.Rpg.Skills;
using Kuantech.Utils;
using UnityEngine;
using ColorUtility = UnityEngine.ColorUtility;

namespace Kuantech.Rpg
{
    [CreateAssetMenu(fileName = "Perk", menuName="Kuantech/Rpg/Perk")]
    public class PerkAsset : MetadataAsset
    {
        // Declared first on purpose: the inspector lists a subclass's fields after the base's, so this
        // sits right below MainColor.
        [Header("Colors")]
        [Tooltip("Extra colors for the perk card, after Main Color. A card part picks one by index: 0 = Main Color, " +
                 "1 = the first element here, 2 = the second... An index with no color here (or an empty " +
                 "one) falls back to Main Color.")]
        public List<Color> AdditionalColors = new List<Color>();

        [Header("Perk class")]
        [SerializeField] private string PerkClassName;
        [SerializeReference] public PerkConfig PerkConfig;
        
        [Tooltip("For description building. Same type skills use, so a value can live in either place.")]
        public List<SkillVariableData> PerkVariables;
        public int MaxRank = 5;
        [Tooltip("Relative weight for the level-up perk pool's weighted draw. Lives here (not per-pool-" +
                 "entry) so a perk's odds are authored once and stay the same wherever it's offered from " +
                 "(common pool, weapon pool, utility belt).")]
        public float PerkAppearChance = 1f;

        [Header("Ownership")]
        [Tooltip("The player has the perk from the start: it is offered in runs without being bought. Stat perks are always " +
                 "owned. Off = it must be bought in the perks menu first (Unlock Price).")]
        public bool StartsOwned = true;
        [Tooltip("Gold to buy the perk, when it does not start owned.")]
        public int UnlockPrice = 100;

        [Header("Upgrades")]
        [Tooltip("Each permanent upgrade level multiplies the perk's upgradable numbers by (1 + this) again: 0.1 = x1.1 " +
                 "per level, compounding (level 10 = x2.6, level 20 = x6.7). Which numbers are upgradable is set on each variable (Scales With Upgrade); a stat perk's " +
                 "own value always is.")]
        public float UpgradeBonusPerLevel = 0.1f;
        [Tooltip("Gold for the first upgrade (level 0 to 1).")]
        public int UpgradeBasePrice = 100;
        [Tooltip("Each level costs this many times the one before: 1.5 = +50% per level. 1 = every level costs the same. " +
                 "Price of level L to L+1 = Base Price x Growth ^ L, rounded.")]
        public float UpgradePriceGrowth = 1.5f;
        [Tooltip("The top upgrade level. 0 = no top, the perk can be upgraded forever.")]
        public int MaxUpgradeLevel = 0;

        [Header("Perk Dependencies")]
        [Tooltip("Perk required to get this perk")]
        public PerkAsset DependentPerk; 
        [Tooltip("Perks that depends on this")]
        public List<PerkAsset> SubPerks; //Perks that depend on this

        public PerkCategory Category => PerkConfig != null ? PerkConfig.Category : PerkCategory.Stat;

        /// <summary>
        /// The perk's own icon; a stat perk with none borrows the icon of the attribute it modifies, so one
        /// icon per attribute serves the perk card, the garage stat rows and the trait tree.
        /// </summary>
        public override Sprite GetIcon()
        {
            Sprite own = base.GetIcon();
            if (own != null) return own;
            return PerkConfig is StatModifierPerkConfig stat && stat.Stat != null ? stat.Stat.GetIcon() : null;
        }

        /// <summary>
        /// Fills the list with the perk's color palette: [MainColor, AdditionalColors[0], AdditionalColors[1]...].
        /// A caller-owned list, so building the palette doesn't allocate each time.
        /// </summary>
        public void GetPalette(List<Color> palette)
        {
            palette.Clear();
            palette.Add(MainColor);
            if (AdditionalColors != null) palette.AddRange(AdditionalColors);
        }

        /// <summary>Whether the level is the top one (never, when the perk has no top).</summary>
        public bool IsMaxUpgradeLevel(int upgradeLevel) => MaxUpgradeLevel > 0 && upgradeLevel >= MaxUpgradeLevel;

        /// <summary>Gold to go from this upgrade level to the next, or -1 at the top level.</summary>
        public int GetUpgradePrice(int upgradeLevel)
        {
            if (IsMaxUpgradeLevel(upgradeLevel)) return -1;
            double price = UpgradeBasePrice * System.Math.Pow(Mathf.Max(1f, UpgradePriceGrowth), Mathf.Max(0, upgradeLevel));
            return (int)System.Math.Min(System.Math.Round(price), int.MaxValue);
        }

        /// <summary>The factor the upgradable numbers are multiplied by at this upgrade level.</summary>
        public float GetUpgradeMultiplier(int upgradeLevel) =>
            Mathf.Pow(1f + Mathf.Max(0f, UpgradeBonusPerLevel), Mathf.Max(0, upgradeLevel));

        /// <summary>Whether the upgrade level changes this variable: the ones marked so, and the value of a stat perk.</summary>
        public bool VariableScalesWithUpgrade(SkillVariableData variable)
        {
            if (variable == null) return false;
            if (variable.ScalesWithUpgrade) return true;
            return PerkConfig is StatModifierPerkConfig stat && stat.ValueVariableName == variable.VariableId;
        }

        /// <summary>
        /// Finds a variable by id: <paramref name="externalOverride"/> first (if it matches), then the
        /// perk's own list, then whatever the config can resolve (a skill-granting perk forwards to the
        /// granted skill, so those numbers are never duplicated here).
        ///
        /// The override lets a caller substitute one variable's numbers without writing into this shared
        /// asset — e.g. a utility item rescaling its modifier perk by its own (gem-bought) rank. Pass null
        /// for the plain, asset-only lookup.
        /// </summary>
        public SkillVariableData GetPerkVariable(string variableId, SkillVariableData externalOverride = null)
        {
            if (externalOverride != null && externalOverride.VariableId == variableId) return externalOverride;

            SkillVariableData own = PerkVariables != null ? PerkVariables.Find(v => v.VariableId == variableId) : null;
            if (own != null) return own;

            if (PerkConfig != null && PerkConfig.TryGetVariable(variableId, out SkillVariableData fromConfig)) return fromConfig;
            return null;
        }
        
        /// <summary>
        /// Builds the display description for a given rank by filling the description template's
        /// {Placeholders} from <see cref="PerkVariables"/>.
        ///
        /// The asset's Description is a template, e.g. "Increases Max Health by {HealthIncrease}".
        /// Every {Name} is looked up in PerkVariables by Name and replaced with that variable's value at
        /// this rank (BaseValue + ValuePerRank * rank, or just BaseValue when DisplayOnlyBaseValue),
        /// wrapped in the variable's TextColor as rich text, and suffixed with '%' when IsPercentage.
        /// A "{Name:format}" suffix applies any standard numeric format string (e.g. "{Damage:F1}").
        /// Placeholders with no matching variable are replaced with an empty string.
        ///
        /// A placeholder is resolved from PerkVariables first, then from the config (see
        /// PerkConfig.TryGetVariable) — so a skill-granting perk prints the granted skill's own numbers
        /// instead of keeping a second copy of them here.
        /// </summary>
        /// <param name="rank">Rank to show values for — usually the rank the player would end up at.</param>
        /// <param name="variableOverrides">See <see cref="GetPerkVariable"/> — substitutes one or more
        /// variables' numbers (e.g. a utility item's gem-rank-scaled values) without touching this asset.
        /// A utility can rescale several variables at once, so this is a collection, not a single value.</param>
        /// <param name="upgradeLevel">The permanent upgrade level whose numbers are to be shown (upgradable variables only).</param>
        /// <param name="attributeValues">The value of an attribute on the owner (the vehicle), so the numbers that scale with
        /// an attribute (damage with the vehicle's damage) are shown as they would be played. Null = those are left out.</param>
        public string BuildDescription(int rank, IEnumerable<SkillVariableData> variableOverrides = null, int upgradeLevel = 0,
            Func<AttributeAsset, float> attributeValues = null, Func<string, string> placeholderSource = null)
        {
            string descriptionTemplate = GetDescription();
            var rx = new Regex(@"\{([A-Za-z_][A-Za-z0-9_]*)\s*(?::([^}]+))?\}", RegexOptions.Compiled);
            string result = rx.Replace(descriptionTemplate, m =>
            {
                string varName = m.Groups[1].Value;
                string fmt     = m.Groups[2].Success ? m.Groups[2].Value : null;

                // Placeholders the caller knows (a weapon's damage lives on the weapon, not in a variable) win.
                string given = placeholderSource?.Invoke(varName);
                if (given != null) return given;

                SkillVariableData externalOverride = null;
                if (variableOverrides != null)
                {
                    foreach (var over in variableOverrides)
                    {
                        if (over != null && over.VariableId == varName) { externalOverride = over; break; }
                    }
                }

                SkillVariableData variable = GetPerkVariable(varName, externalOverride);
                if (variable == null) return "";

                float value = variable.GetDisplayValue(rank);
                if (attributeValues != null && variable.AttributeToScaleWith != null)
                    value += variable.AttributeScalingFactor * attributeValues(variable.AttributeToScaleWith);
                if (upgradeLevel > 0 && VariableScalesWithUpgrade(variable)) value *= GetUpgradeMultiplier(upgradeLevel);
                if (variable.IsPercentage) value *= 100f;

                // Optional "{Name:format}" suffix — any standard numeric format string (F1, N0, ...).
                string valueString = string.IsNullOrEmpty(fmt)
                    ? value.Stringfy()
                    : value.ToString(fmt.Trim(), CultureInfo.InvariantCulture);
                if (variable.IsPercentage) valueString += '%';
                return "<color=#" + ColorUtility.ToHtmlStringRGBA(variable.TextColor) + ">" + valueString + "</color>";
            
            });
            return result;
        }

        public Perk CreatePerk()
        {
            if (string.IsNullOrEmpty(PerkClassName))
            {
                Debug.LogWarning($"PerkAsset ({name}): PerkClassName is empty — no perk created, so it will never be acquired or ranked up.");
                return null;
            }

            string fullClassName = PerkClassName;

            Type perkType = Type.GetType(fullClassName);

            if (perkType == null)
            {
                Debug.LogError($"PerkAsset ({name}): '{fullClassName}' adında bir sınıf bulunamadı! Yazım hatasını kontrol et.");
                return null;
            }

            Perk instance = (Perk)Activator.CreateInstance(perkType);

            instance.Initialize(this); 

            return instance;
        }

        /// <summary>Applies balance data from Skills.json (see SkillBalancer) onto this asset.</summary>
        public void LoadFromSkillData(SkillData data)
        {
            SkillVariableData.RebuildBalancable(PerkVariables, data.VariableDatas);
        }
    }
}