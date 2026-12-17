using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace AlbedoGambit.Prototype
{
    // Presentation only. Buttons delegate to existing commands; they never edit health or occupancy.
    public sealed class BattleHud : MonoBehaviour
    {
        [Serializable] public sealed class HeroArt
        {
            public string name;
            public Sprite avatar, portrait;
            public Color color;
            public Sprite[] icons;
            public string[] abilities;
            public Vector4 portraitCrop;
        }
        public PartyChainController party;
        public GameObject content, pauseOverlay;
        public Button[] heroButtons, abilityButtons;
        public Button menuButton, endTurnButton, resumeButton;
        public Image portrait, portraitBackground, healthFill;
        public Image[] abilityIcons, abilityBackgrounds;
        public Text heroName, healthLabel, manaLabel, hint, turnLabel;
        public Text[] abilityLabels;
        public HeroArt[] heroes;
        private BattlePrototypeController combat;
        private readonly Text[] allyStatus = new Text[4];
        private readonly Image[] manaSegments = new Image[3];
        private bool wired;
        private Text endTurnLabel;
        private string normalEndTurnLabel;
        private string notice = "";
        private float noticeUntil;
        private readonly List<RaycastResult> hits = new List<RaycastResult>();
        private static readonly int[] DisplayOrder = { 0, 2, 1, 3 };
        private static readonly int[] OrderedDisplayOrder = { 0, 1, 2, 3 };
        public bool IsShowingBattle => party != null && party.Mode == PartyMode.Chess;

        private void Awake() { if (party != null) Bind(party); else content.SetActive(false); }
        public void Bind(BattlePrototypeController controller) { combat = controller; Bind(controller.Party); }
        public void Bind(PartyChainController controller)
        {
            if (party != null && party.Hud == this) party.Hud = null;
            party = controller;
            if (party != null) party.Hud = this;
            if (!wired)
            {
                endTurnLabel = endTurnButton.GetComponentInChildren<Text>();
                if (endTurnLabel != null)
                {
                    normalEndTurnLabel = endTurnLabel.text;
                    endTurnLabel.resizeTextForBestFit = true;
                    endTurnLabel.resizeTextMinSize = 12;
                    endTurnLabel.resizeTextMaxSize = endTurnLabel.fontSize;
                }
                for (int i = 0; i < 4; i++)
                {
                    int actor = i;
                    heroButtons[i].onClick.AddListener(() => Inspect(actor));
                    var label = new GameObject("Ally status", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
                    label.transform.SetParent(heroButtons[i].transform, false);
                    label.rectTransform.anchorMin = Vector2.zero;
                    label.rectTransform.anchorMax = new Vector2(1, .25f);
                    label.rectTransform.sizeDelta = Vector2.zero;
                    label.rectTransform.anchoredPosition = Vector2.zero;
                    label.font = healthLabel.font;
                    label.fontSize = 20;
                    label.alignment = TextAnchor.MiddleCenter;
                    label.raycastTarget = false;
                    var outline = label.gameObject.AddComponent<Outline>();
                    outline.effectColor = Color.black;
                    allyStatus[i] = label;
                }
                for (int i = 0; i < 3; i++) { int slot = i; abilityButtons[i].onClick.AddListener(() => PreviewAbility(slot)); }
                menuButton.onClick.AddListener(ToggleMenu);
                resumeButton.onClick.AddListener(ToggleMenu);
                endTurnButton.onClick.AddListener(EndTurn);
                for (int i = 0; i < manaSegments.Length; i++)
                    manaSegments[i] = manaLabel.transform.parent.Find("Mana Unavailable " + i)?.GetComponent<Image>();
                wired = true;
            }
            Refresh();
        }
        private void LateUpdate() { Refresh(); }
        private void Inspect(int actor)
        {
            if (party == null) return;
            party.SelectMember(actor); notice = ""; Refresh();
        }
        private void ToggleMenu() { if (party != null) party.TogglePause(); Refresh(); }
        private void PreviewAbility(int slot)
        {
            if (party == null || party.Battle.Phase != BattlePhase.Battle) return;
            if (party.Battle.OrderedEnemyMovement)
            {
                if (party.BeginAbility(slot)) Notice(party.IsAimingAbility ? "" : "Aim cancelled");
                else if (slot == 1 && party.Battle.UsesMiaSkills(party.SelectedIndex))
                    Notice("Flame Strike needs an adjacent enemy");
                return;
            }
            Notice(heroes[party.SelectedIndex].abilities[slot] + " — not implemented yet");
        }
        public void ShowSupport(int hero, int slot, int hp)
        {
            string effect = slot == 1 ? "Shielded" : slot == 2 ? "Revived" : "Healed";
            Notice($"{effect} {heroes[hero].name} · {hp} HP");
        }
        public void ShowAbilityHit(int enemy, int health, int charge)
        { Notice("Enemy " + (enemy - 3) + ": " + health + " / 100 HP  ·  Ultimate " + charge + " / 3"); }
        public void ShowFlameStrike(int enemy, int health)
        { Notice($"Flame Strike hit the surrounding cells. Enemy {enemy - 3}: {health} HP"); }
        public void ShowAbilityFlight() { Notice("Ability in flight"); }
        public void ShowEnemyHit(int hero, int health) { Notice(heroes[hero].name + ": " + health + " / 100 HP"); }
        private void EndTurn()
        {
            if (party == null) return;
            if (party.Battle.Result != BattleResult.Ongoing)
            {
                bool completed = party.Battle.Result == BattleResult.Victory
                    ? party.ContinueAfterVictory() : party.RetryAfterDefeat();
                if (completed) { notice = ""; noticeUntil = 0; }
                Refresh();
                return;
            }
            bool ended = combat != null ? combat.EndTurn() : party.EndPreviewTurn();
            if (ended) Notice(party.Battle.OrderedEnemyMovement ? "" : combat == null ? "Next turn — enemy actions are not connected yet" : "Turn ended");
            Refresh();
        }
        private void Notice(string message) { notice = message; noticeUntil = Time.unscaledTime + 4; Refresh(); }
        public void Refresh()
        {
            bool visible = IsShowingBattle;
            content.SetActive(visible);
            if (!visible) return;
            var state = party.Battle;
            bool paused = state.Phase == BattlePhase.Paused;
            pauseOverlay.SetActive(paused);
            int selected = Mathf.Clamp(party.SelectedIndex, 0, 3);
            var art = heroes[selected];
            heroName.text = art.name;
            portrait.sprite = art.portrait; portraitBackground.color = art.color;
            // Crops supplied by the four Figma states, relative to the portrait frame.
            var crop = art.portraitCrop;
            float innerY = selected == 3 ? .28656f : 36.524f;
            float innerH = selected == 3 ? 369.713f : 333.476f;
            var pr = portrait.rectTransform;
            pr.anchoredPosition = new Vector2(382 * crop.z, -(innerY + innerH * crop.w));
            pr.sizeDelta = new Vector2(382 * crop.x, innerH * crop.y);
            healthLabel.text = (state.HasShield(selected) ? "Shield   " : "Health   ") + state.HealthOf(selected) + " / " + state.MaxHealth;
            float healthRatio = state.HealthOf(selected) / (float)state.MaxHealth;
            healthFill.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 382 * healthRatio);
            healthFill.enabled = healthRatio > 0;
            for (int i = 0; i < manaSegments.Length; i++)
                if (manaSegments[i] != null) manaSegments[i].color = i < state.UltimateChargeOf(selected)
                    ? new Color(.35f, .43f, .89f) : new Color(.81f, .80f, .85f);
            manaLabel.text = state.OrderedEnemyMovement
                ? "Ultimate Mana   " + state.UltimateChargeOf(selected) + " / 3"
                : "Ultimate Mana   — / 3";
            hint.text = state.OrderedEnemyMovement
                ? party.IsBattleMoving ? "Action in progress"
                : party.ChoosingFusionPartner ? "Click the highlighted partner"
                : party.ChoosingRescue ? "Choose a KO ally on a clear diagonal"
                : party.IsAimingAbility && !party.ChoosingFusionEnemy && state.UsesJosephSkills(selected) ? "Choose yourself or an ally on a clear diagonal"
                : party.IsAimingAbility ? "Click a highlighted enemy"
                : selected < 3 && state.CanAct(selected) && state.UltimateChargeOf(selected) == 3 && (state.MovementSpent || state.ActionSpent)
                    ? "Fusion requires an unused move and action"
                : selected < 3 && state.CanAct(selected) && !state.ActionSpent && state.UltimateChargeOf(selected) == 3 && !state.CanFuse(selected)
                    ? "Fusion: partner must be awake and reachable"
                : state.CanFuse(selected) && state.AbilityTargets(selected, 2) == 0
                    ? "Fusion: no valid target"
                : "Choose an ability or a move"
                : "Abilities not implemented yet";
            turnLabel.text = state.Side == BattleSide.Enemy
                ? "Enemy turn  ·  " + state.RoleOf(state.ActingMember)
                : state.OrderedEnemyMovement && !string.IsNullOrEmpty(notice) && Time.unscaledTime < noticeUntil
                ? notice
                : state.OrderedEnemyMovement
                ? "Turn " + state.PlayerTurn + "  ·  " + heroes[state.SelectedMember].name + " — your turn"
                : state.ActingMember >= 0 && state.Side == BattleSide.Player
                ? "Turn " + state.PlayerTurn + "  ·  " + heroes[state.ActingMember].name + " — hero locked"
                : !string.IsNullOrEmpty(notice) && Time.unscaledTime < noticeUntil ? notice : "Turn " + state.PlayerTurn + "  ·  click a highlighted cell";
            endTurnButton.interactable = !party.IsBattleMoving && state.Phase == BattlePhase.Battle && state.Side == BattleSide.Player && state.Result == BattleResult.Ongoing;
            if (endTurnLabel != null)
                endTurnLabel.text = state.Result == BattleResult.Victory ? "Continue"
                    : state.Result == BattleResult.PartyKnockedOut ? "Retry" : normalEndTurnLabel;
            if (state.Result != BattleResult.Ongoing)
            {
                endTurnButton.interactable = !party.IsBattleMoving && state.Phase == BattlePhase.Battle;
                turnLabel.text = state.Result == BattleResult.Victory ? "Victory" : "Defeat";
                hint.text = state.Result == BattleResult.Victory ? "All enemies knocked out" : "Party knocked out";
            }
            float x = 24;
            foreach (int actor in state.OrderedEnemyMovement ? OrderedDisplayOrder : DisplayOrder)
            {
                var rect = (RectTransform)heroButtons[actor].transform;
                float size = actor == selected ? 197 : 127;
                rect.anchoredPosition = new Vector2(x, -24); rect.sizeDelta = new Vector2(size, size);
                if (allyStatus[actor] != null)
                {
                    bool down = state.IsKnockedOut(actor);
                    allyStatus[actor].text = down ? "KO" : state.HasShield(actor) ? "SHIELD" : "";
                    allyStatus[actor].color = down ? new Color(1f, .55f, .45f) : Color.cyan;
                }
                heroButtons[actor].interactable = !party.IsBattleMoving && state.CanSelect(actor);
                x += size + 30;
            }
            for (int i = 0; i < 3; i++)
            {
                bool support = i < 2 && state.UsesJosephSkills(selected);
                abilityIcons[i].sprite = support ? heroes[2].icons[i]
                    : i < 2 && state.UsesMiaSkills(selected) ? heroes[1].icons[i] : art.icons[i];
                abilityLabels[i].text = state.OrderedEnemyMovement && i == 2 && selected < 3 ? "Fusion"
                    : support ? (i == 0 ? "Heal" : "Shield")
                    : state.OrderedEnemyMovement && i < 2 && state.UsesMiaSkills(selected) ? heroes[1].abilities[i]
                    : state.OrderedEnemyMovement && i < 2 ? "Orb " + (i + 1) : art.abilities[i];
                abilityBackgrounds[i].color = art.color;
                abilityButtons[i].interactable = state.Result == BattleResult.Ongoing && !party.IsBattleMoving && !paused && state.Phase == BattlePhase.Battle &&
                    state.Side == BattleSide.Player && (!state.OrderedEnemyMovement && i == 2 || i == 2 && state.AbilityTargets(selected, 2) != 0 || i < 2 && !state.ActionSpent && (!support || state.AbilityTargets(selected, i) != 0));
            }
        }
        public bool PointerOverUI(Vector2 position)
        {
            if (EventSystem.current == null || !IsShowingBattle) return false;
            hits.Clear(); EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = position }, hits);
            foreach (var hit in hits) if (hit.module is GraphicRaycaster) return true;
            return false;
        }
        private void OnDestroy() { if (party != null && party.Hud == this) party.Hud = null; }
    }
}
