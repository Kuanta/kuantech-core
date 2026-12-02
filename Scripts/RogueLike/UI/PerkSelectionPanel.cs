using System.Collections.Generic;
using DG.Tweening;
using Kuantech.Core.UI;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Kuantech.RogueLike
{
    public class PerkSelectionPanel : KtUIPanel
    {
        [SerializeField] private PerkSelectionCard PerkCardPrefab;

        [SerializeField] private RectTransform PerkCardsParent;

        [Header("Open animation")]
        [Tooltip("The dim layer behind the cards. Fades from 0 up to Tint Target Alpha; the alpha it has in the " +
                 "prefab doesn't matter, so it can stay 0 there.")]
        [SerializeField] private Image Tint;
        [SerializeField, Range(0f, 1f)] private float TintTargetAlpha = 0.5f;
        [SerializeField] private float TintFadeDuration = 0.25f;
        [Tooltip("How far below their place the cards start, in canvas units. Large enough to be off screen.")]
        [SerializeField] private float CardEnterOffset = 1500f;
        [SerializeField] private float CardEnterDuration = 0.45f;
        [Tooltip("Extra wait before each next card starts, so they arrive one after another.")]
        [SerializeField] private float CardEnterStagger = 0.08f;
        [Tooltip("Wait before the first card starts, so the tint has begun to fade in.")]
        [SerializeField] private float CardEnterDelay = 0.05f;
        [SerializeField] private Ease CardEnterEase = Ease.OutBack;

        [Header("Select animation")]
        [SerializeField] private float SelectedScale = 1.15f;
        [SerializeField] private float SelectedScaleDuration = 0.25f;
        [SerializeField] private Ease SelectedScaleEase = Ease.OutBack;

        private UnityAction<PerkSelectionData> _onSelectRelay = null;

        private readonly List<PerkSelectionCard> _cards = new List<PerkSelectionCard>();
        private readonly List<Vector2> _finalPositions = new List<Vector2>();
        private Tween _openTween;
        private Tween _selectTween;
        private bool _selecting;

        public void SetCards(List<PerkSelectionData> selectionDatas, UnityAction<PerkSelectionData> onSelect)
        {
            KillAnimations();

            // Destroy only takes effect at the end of the frame, and the panel opens in this same frame:
            // the old cards would still be in the layout and push the new ones sideways. Inactive
            // children are ignored by the layout group, so they are switched off first.
            for (int i = PerkCardsParent.childCount - 1; i >= 0; i--)
            {
                GameObject old = PerkCardsParent.GetChild(i).gameObject;
                old.SetActive(false);
                Destroy(old);
            }
            _cards.Clear();
            _selecting = false;

            foreach(var perkSelectionData in selectionDatas)
            {
                PerkSelectionCard card = CreatePerkCard(perkSelectionData);
                _cards.Add(card);
            }

            _onSelectRelay = onSelect;
        }

        /// <summary>The cards are set before the panel opens, so the open animation starts when it is shown.</summary>
        public override void Show()
        {
            base.Show();
            PlayOpenAnimation();
        }

        public override void Hide()
        {
            KillAnimations();
            base.Hide();
        }

        private PerkSelectionCard CreatePerkCard(PerkSelectionData perkSelectionData)
        {
            PerkSelectionCard card = Instantiate(PerkCardPrefab, PerkCardsParent, false);
            card.SetPerk(perkSelectionData);
            card.OnSelect += data => OnCardSelect(card, data);
            return card;
        }

        private void PlayOpenAnimation()
        {
            KillAnimations();

            // All animations run on unscaled time, the game is paused while the player picks.
            if (Tint != null)
            {
                Color color = Tint.color;
                color.a = 0f;
                Tint.color = color;
                // DOTween's UI shortcuts (DOFade...) live in the plugin's own assembly, which this one can't
                // see, so the generic tweens are used.
                Image tint = Tint;
                DOTween.ToAlpha(() => tint.color, c => tint.color = c, TintTargetAlpha, TintFadeDuration)
                    .SetUpdate(true).SetLink(tint.gameObject);
            }

            if (_cards.Count == 0) return;

            // Let the layout finish now, including the rebuild the activation queued, so nothing resets the
            // cards' places later, then read where the layout put them.
            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(PerkCardsParent);

            _finalPositions.Clear();
            foreach (PerkSelectionCard card in _cards)
            {
                _finalPositions.Add(((RectTransform)card.transform).anchoredPosition);
            }

            // One tween drives every card. Each frame it writes the cards' positions outright (not "move
            // from where you are"), so it doesn't matter what the layout group did in between.
            float total = CardEnterDelay + (_cards.Count - 1) * CardEnterStagger + CardEnterDuration;
            float time = 0f;
            ApplyCardPositions(0f);
            _openTween = DOTween.To(() => time, x => { time = x; ApplyCardPositions(x); }, total, total)
                .SetEase(Ease.Linear)
                .SetUpdate(true)
                .SetLink(gameObject);
        }

        /// <summary>Puts each card where it should be at the given time of the open animation.</summary>
        private void ApplyCardPositions(float time)
        {
            for (int i = 0; i < _cards.Count; i++)
            {
                if (_cards[i] == null) continue;

                float t = Mathf.Clamp01((time - CardEnterDelay - i * CardEnterStagger) / CardEnterDuration);
                float eased = DOVirtual.EasedValue(0f, 1f, t, CardEnterEase);

                Vector2 final = _finalPositions[i];
                Vector2 start = final + Vector2.down * CardEnterOffset;
                ((RectTransform)_cards[i].transform).anchoredPosition = Vector2.LerpUnclamped(start, final, eased);
            }
        }

        private void OnCardSelect(PerkSelectionCard card, PerkSelectionData perkSelectionData)
        {
            if (_selecting) return; // a card is already growing; ignore further clicks
            _selecting = true;

            // Cards still flying in stop at their places, the chosen one then grows and the panel closes.
            if (_openTween != null && _openTween.IsActive())
            {
                _openTween.Kill();
                _openTween = null;
                ApplyCardPositions(float.MaxValue);
            }

            _selectTween = card.transform.DOScale(SelectedScale, SelectedScaleDuration)
                .SetEase(SelectedScaleEase)
                .SetUpdate(true)
                .SetLink(card.gameObject)
                .OnComplete(() => ConfirmAndClose(perkSelectionData));
        }

        private void ConfirmAndClose(PerkSelectionData perkSelectionData)
        {
            if(_onSelectRelay != null)
            {
                _onSelectRelay(perkSelectionData);
            }
            Close();
        }

        private void KillAnimations()
        {
            _openTween?.Kill();
            _openTween = null;
            _selectTween?.Kill();
            _selectTween = null;
        }
    }
}
