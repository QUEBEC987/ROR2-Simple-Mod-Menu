using System.Collections.Generic;
using RoR2;
using UnityEngine;

namespace StatsOverlay;

public static class StatsHud
{
    private static GUIStyle _labelStyle;
    private static GUIStyle _boxStyle;
    private static Texture2D _bgTexture;

    private static void EnsureStyles()
    {
        if (_labelStyle != null) return;

        _bgTexture = new Texture2D(1, 1);
        _bgTexture.SetPixel(0, 0, new Color(0f, 0f, 0f, 0.55f));
        _bgTexture.Apply();

        _boxStyle = new GUIStyle(GUI.skin.box)
        {
            normal = { background = _bgTexture },
            border = new RectOffset(0, 0, 0, 0),
            padding = new RectOffset(12, 12, 10, 10),
        };

        _labelStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 15,
            fontStyle = FontStyle.Bold,
            normal = { textColor = Color.white },
            padding = new RectOffset(0, 0, 1, 1),
        };
    }

    public static void Draw()
    {
        if (Run.instance == null) return;

        var localUser = LocalUserManager.GetFirstLocalUser();
        if (localUser?.cachedMaster == null) return;

        EnsureStyles();

        ulong totalGold = 0;
        var statsComp = localUser.cachedMaster.playerStatsComponent;
        if (statsComp != null && statsComp.currentStats != null)
        {
            totalGold = statsComp.currentStats.GetStatValueULong(RoR2.Stats.StatDef.goldCollected);
        }

        int chests = 0;
        int equipments = 0;
        int robotsToRepair = 0;
        int shops = 0;
        var seenShops = new HashSet<MultiShopController>();

        foreach (var pi in InstanceTracker.GetInstancesList<PurchaseInteraction>())
        {
            if (!pi.available) continue;

            string token = pi.displayNameToken ?? "";

            if (pi.GetComponent<SummonMasterBehavior>() != null)
            {
                robotsToRepair++;
                continue;
            }

            if (pi.GetComponent<ShopTerminalBehavior>() != null)
            {
                var msc = pi.GetComponentInParent<MultiShopController>();
                if (msc != null)
                {
                    if (seenShops.Add(msc)) shops++;
                }
                else
                {
                    shops++;
                }
                continue;
            }

            if (token.Contains("EQUIPMENT") || token.Contains("BARREL"))
            {
                equipments++;
                continue;
            }

            if (pi.GetComponent<ChestBehavior>() != null
                || pi.GetComponent<RouletteChestController>() != null
                || pi.GetComponent<OptionChestBehavior>() != null)
            {
                chests++;
                continue;
            }
        }

        bool highlightOn = Plugin.HighlightAllOn;
        float height = highlightOn ? 175 : 150;
        var rect = new Rect(10, 10, 240, height);
        GUI.Box(rect, GUIContent.none, _boxStyle);

        GUILayout.BeginArea(new Rect(rect.x + 12, rect.y + 10, rect.width - 24, rect.height - 20));
        GUILayout.Label($"Argent total : ${totalGold}", _labelStyle);
        GUILayout.Label($"Coffres : {chests}", _labelStyle);
        GUILayout.Label($"Équipements : {equipments}", _labelStyle);
        GUILayout.Label($"Shops : {shops}", _labelStyle);
        GUILayout.Label($"Robots à réparer : {robotsToRepair}", _labelStyle);
        if (highlightOn)
        {
            GUILayout.Label("● Highlight ON", _labelStyle);
        }
        GUILayout.EndArea();
    }
}
