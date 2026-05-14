using System;
using System.Collections.Generic;
using BepInEx;
using HarmonyLib;
using RoR2;
using UnityEngine;

namespace StatsOverlay;

[BepInPlugin(PluginGuid, "StatsOverlay", "0.1.0")]
public class Plugin : BaseUnityPlugin
{
    public const string PluginGuid = "com.bardown.statsoverlay";

    public static bool HighlightAllOn { get; private set; }

    private static readonly Dictionary<Highlight, (Highlight.HighlightColor color, Color custom)> _overridden = new Dictionary<Highlight, (Highlight.HighlightColor, Color)>();
    private static readonly HashSet<Highlight> _currentFrameSet = new HashSet<Highlight>();
    private static readonly List<Highlight> _toRestore = new List<Highlight>();

    private static AccessTools.FieldRef<CharacterBody, float> _attackSpeedBackingField;
    private static bool _attackSpeedHackReady;

    private void Awake()
    {
        Logger.LogInfo($"{Info.Metadata.Name} v{Info.Metadata.Version} chargé.");

        TryWireAttackSpeedHack();

        On.RoR2.HealthComponent.TakeDamage += (orig, self, damageInfo) =>
        {
            if (damageInfo != null && damageInfo.attacker != null)
            {
                var attackerBody = damageInfo.attacker.GetComponent<CharacterBody>();
                if (attackerBody != null && attackerBody.master != null
                    && AdminActions.DamageMultMasters.TryGetValue(attackerBody.master, out var mult))
                {
                    damageInfo.damage *= mult;
                }
            }
            orig(self, damageInfo);
        };
    }

    private void TryWireAttackSpeedHack()
    {
        try
        {
            _attackSpeedBackingField = AccessTools.FieldRefAccess<CharacterBody, float>("<attackSpeed>k__BackingField");
            On.RoR2.CharacterBody.RecalculateStats += CharacterBody_RecalculateStats_AttackSpeedAdmin;
            _attackSpeedHackReady = true;
            Logger.LogInfo("StatsOverlay : bonus vitesse d'attaque admin (post RecalculateStats) actif.");
        }
        catch (Exception ex)
        {
            Logger.LogWarning($"StatsOverlay : bonus vitesse d'attaque désactivé ({ex.Message})");
        }
    }

    private static void CharacterBody_RecalculateStats_AttackSpeedAdmin(On.RoR2.CharacterBody.orig_RecalculateStats orig, CharacterBody self)
    {
        orig(self);
        if (!_attackSpeedHackReady || self.master == null) return;
        if (!AdminActions.AttackSpeedMultMasters.TryGetValue(self.master, out float mult) || mult <= 1f) return;

        ref float backing = ref _attackSpeedBackingField(self);
        backing *= mult;
    }

    private void FixedUpdate()
    {
        AdminActions.Tick();
    }

    private void LateUpdate()
    {
        AdminActions.SyncInvisibleVisuals();
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.F2))
        {
            HighlightAllOn = !HighlightAllOn;
            Logger.LogInfo($"[Highlight] {(HighlightAllOn ? "ON" : "OFF")}");
        }

        bool ctrl = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
        bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
        if (ctrl && shift && Input.GetKeyDown(KeyCode.D))
        {
            AdminPanel.Toggle();
        }

        UpdateHighlights();
    }

    private static void UpdateHighlights()
    {
        _currentFrameSet.Clear();

        if (HighlightAllOn && Run.instance != null)
        {
            foreach (var pi in InstanceTracker.GetInstancesList<PurchaseInteraction>())
            {
                if (pi == null || !pi.available) continue;
                CollectHighlights(pi.gameObject, _currentFrameSet);
            }
            foreach (var bi in InstanceTracker.GetInstancesList<BarrelInteraction>())
            {
                if (bi == null || bi.Networkopened) continue;
                CollectHighlights(bi.gameObject, _currentFrameSet);
            }
        }

        _toRestore.Clear();
        foreach (var kv in _overridden)
        {
            if (kv.Key == null || !_currentFrameSet.Contains(kv.Key))
                _toRestore.Add(kv.Key);
        }
        foreach (var hl in _toRestore)
        {
            if (hl != null && _overridden.TryGetValue(hl, out var orig))
            {
                hl.highlightColor = orig.color;
                hl.CustomColor = orig.custom;
                hl.isOn = false;
            }
            _overridden.Remove(hl);
        }

        foreach (var hl in _currentFrameSet)
        {
            if (hl == null) continue;
            if (!_overridden.ContainsKey(hl))
                _overridden[hl] = (hl.highlightColor, hl.CustomColor);
            hl.isOn = true;
            hl.highlightColor = Highlight.HighlightColor.custom;
            hl.CustomColor = Color.yellow;
        }
    }

    private static void CollectHighlights(GameObject go, HashSet<Highlight> set)
    {
        foreach (var hl in go.GetComponentsInChildren<Highlight>(true))
        {
            if (hl != null) set.Add(hl);
        }
    }

    private void OnGUI()
    {
        StatsHud.Draw();
        AdminPanel.Draw();
    }
}
