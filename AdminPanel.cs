using System;
using System.Collections.Generic;
using RoR2;
using UnityEngine;
using UnityEngine.Networking;

namespace StatsOverlay;

public static class AdminPanel
{
    private const int WindowId = 0xADF00D;

    private static bool _isOpen;
    private static Rect _windowRect = new Rect(Screen.width - 520, 60, 500, 660);

    private static readonly HashSet<CharacterMaster> _selectedMasters = new HashSet<CharacterMaster>();
    private static bool _initializedSelection;

    private static readonly Dictionary<string, bool> _sectionExpanded = new Dictionary<string, bool>
    {
        ["Argent"] = true,
        ["Santé"] = false,
        ["Misc (combat / mouvement)"] = false,
        ["Run"] = false,
        ["Téléportation"] = false,
        ["Inventaire"] = false,
    };

    private static Vector2 _scrollPos;

    private static string _invSearchQuery = "";
    private static readonly Dictionary<ItemTier, bool> _invTierOpen = new Dictionary<ItemTier, bool>();
    private static bool _invTierFoldoutsInitialized;
    private static bool _invEquipmentOpen = true;
    private static bool _invSubtractMode;

    /// <summary>
    /// Si false, aucun TextField inventaire — les touches WASD restent pour le jeu.
    /// True après clic sur la zone recherche ; Terminer / Effacer / Échap pour sortir.
    /// </summary>
    private static bool _invSearchTyping;
    private static bool _invSearchFocusPending;

    private const string InvSearchControlName = "StatsOverlay_AdminInvSearch";

    private const float InvIconCellSize = 48f;
    private const int InvIconsPerRow = 8;

    private static GUIStyle _windowStyle;
    private static GUIStyle _buttonStyle;
    private static GUIStyle _sectionHeaderStyle;
    private static GUIStyle _sectionBoxStyle;
    private static GUIStyle _toggleStyle;
    private static GUIStyle _targetInfoStyle;
    private static GUIStyle _topHeaderStyle;
    private static GUIStyle _tinyBtnStyle;
    private static GUIStyle _searchFieldStyle;
    private static GUIStyle _invTierHeaderStyle;
    private static GUIStyle _invIconSlotStyle;
    private static Texture2D _sectionBg;

    public static void Toggle()
    {
        _isOpen = !_isOpen;
        if (!_isOpen)
        {
            _invSearchTyping = false;
            _invSearchFocusPending = false;
            GUI.FocusControl("");
        }
    }

    private static void EnsureStyles()
    {
        if (_windowStyle != null) return;

        _sectionBg = new Texture2D(1, 1);
        _sectionBg.SetPixel(0, 0, new Color(1f, 1f, 1f, 0.04f));
        _sectionBg.Apply();

        _windowStyle = new GUIStyle(GUI.skin.window)
        {
            fontSize = 14,
            fontStyle = FontStyle.Bold,
        };

        _buttonStyle = new GUIStyle(GUI.skin.button)
        {
            fontSize = 12,
            padding = new RectOffset(8, 8, 6, 6),
            margin = new RectOffset(2, 2, 2, 2),
        };

        _sectionHeaderStyle = new GUIStyle(GUI.skin.button)
        {
            fontSize = 13,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft,
            padding = new RectOffset(10, 10, 6, 6),
            margin = new RectOffset(0, 0, 4, 2),
            normal = { textColor = new Color(1f, 0.78f, 0.2f) },
            hover = { textColor = Color.white },
        };

        _topHeaderStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 13,
            fontStyle = FontStyle.Bold,
            normal = { textColor = new Color(1f, 0.78f, 0.2f) },
            padding = new RectOffset(0, 0, 6, 4),
        };

        _sectionBoxStyle = new GUIStyle(GUI.skin.box)
        {
            normal = { background = _sectionBg },
            border = new RectOffset(0, 0, 0, 0),
            padding = new RectOffset(8, 8, 6, 8),
            margin = new RectOffset(0, 0, 0, 4),
        };

        _toggleStyle = new GUIStyle(GUI.skin.toggle)
        {
            fontSize = 12,
            normal = { textColor = Color.white },
            onNormal = { textColor = Color.white },
            hover = { textColor = new Color(1f, 0.95f, 0.7f) },
            onHover = { textColor = new Color(1f, 0.95f, 0.7f) },
            padding = new RectOffset(20, 4, 2, 2),
            margin = new RectOffset(2, 2, 2, 2),
        };

        _targetInfoStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 11,
            fontStyle = FontStyle.Italic,
            normal = { textColor = new Color(0.7f, 0.7f, 0.7f) },
        };

        _tinyBtnStyle = new GUIStyle(_buttonStyle)
        {
            fontSize = 11,
            fixedHeight = 22,
            fixedWidth = 44,
            padding = new RectOffset(4, 4, 3, 3),
            margin = new RectOffset(2, 2, 2, 2),
        };

        _searchFieldStyle = new GUIStyle(GUI.skin.textField)
        {
            fontSize = 12,
            margin = new RectOffset(2, 2, 4, 4),
        };

        _invTierHeaderStyle = new GUIStyle(_targetInfoStyle)
        {
            fontStyle = FontStyle.Bold,
            normal = { textColor = new Color(1f, 0.82f, 0.38f) },
        };

        _invIconSlotStyle = new GUIStyle(GUI.skin.box)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 18,
            fontStyle = FontStyle.Bold,
            normal = { textColor = new Color(0.85f, 0.85f, 0.85f, 1f) },
        };
    }

    public static void Draw()
    {
        if (!_isOpen) return;
        if (!NetworkServer.active) return;
        if (Run.instance == null) return;

        EnsureStyles();

        _windowRect = GUI.Window(WindowId, _windowRect, DrawWindow, "Admin Panel — Host only", _windowStyle);
    }

    private static void DrawWindow(int id)
    {
        GUILayout.Space(4);

        DrawTargetSection();

        _scrollPos = GUILayout.BeginScrollView(_scrollPos, GUILayout.ExpandHeight(true));

        DrawSection("Argent", DrawMoneySection);
        DrawSection("Santé", DrawHealthSection);
        DrawSection("Misc (combat / mouvement)", DrawMiscSection);
        DrawSection("Run", DrawRunSection);
        DrawSection("Téléportation", DrawTeleportSection);
        DrawSection("Inventaire", DrawInventorySection);

        GUILayout.EndScrollView();

        GUI.DragWindow(new Rect(0, 0, 10000, 24));
    }

    private static void DrawTargetSection()
    {
        GUILayout.Label("Cible", _topHeaderStyle);
        GUILayout.BeginVertical(_sectionBoxStyle);

        if (!_initializedSelection)
        {
            var self = AdminActions.GetLocalMaster();
            if (self != null)
            {
                _selectedMasters.Add(self);
                _initializedSelection = true;
            }
        }

        var localMaster = AdminActions.GetLocalMaster();

        foreach (var pcmc in PlayerCharacterMasterController.instances)
        {
            if (pcmc == null || pcmc.master == null) continue;

            string name = pcmc.networkUser != null && !string.IsNullOrEmpty(pcmc.networkUser.userName)
                ? pcmc.networkUser.userName
                : "Joueur";
            string label = pcmc.master == localMaster ? $"{name} (toi)" : name;

            bool wasSelected = _selectedMasters.Contains(pcmc.master);
            bool isSelected = GUILayout.Toggle(wasSelected, " " + label, _toggleStyle);

            if (isSelected && !wasSelected) _selectedMasters.Add(pcmc.master);
            else if (!isSelected && wasSelected) _selectedMasters.Remove(pcmc.master);
        }

        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Tous", _buttonStyle))
        {
            foreach (var pcmc in PlayerCharacterMasterController.instances)
                if (pcmc != null && pcmc.master != null) _selectedMasters.Add(pcmc.master);
        }
        if (GUILayout.Button("Aucun", _buttonStyle))
        {
            _selectedMasters.Clear();
        }
        GUILayout.EndHorizontal();

        _selectedMasters.RemoveWhere(m => m == null);
        GUILayout.Label($"→ {_selectedMasters.Count} joueur(s) affecté(s)", _targetInfoStyle);

        GUILayout.EndVertical();
        GUILayout.Space(4);
    }

    private static void DrawSection(string title, Action body)
    {
        bool expanded = _sectionExpanded.TryGetValue(title, out var v) && v;
        string arrow = expanded ? "▼" : "▶";

        if (GUILayout.Button($"  {arrow}   {title}", _sectionHeaderStyle))
        {
            _sectionExpanded[title] = !expanded;
        }

        if (expanded)
        {
            GUILayout.BeginVertical(_sectionBoxStyle);
            body();
            GUILayout.EndVertical();
        }
    }

    private static void ApplyToTargets(Action<CharacterMaster> action)
    {
        var snapshot = new List<CharacterMaster>(_selectedMasters);
        foreach (var master in snapshot)
        {
            if (master == null) continue;
            action(master);
        }
    }

    private static void DrawMoneySection()
    {
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("+1 000$", _buttonStyle))
            ApplyToTargets(m => AdminActions.GiveMoney(m, 1000));
        if (GUILayout.Button("+10 000$", _buttonStyle))
            ApplyToTargets(m => AdminActions.GiveMoney(m, 10000));
        if (GUILayout.Button("+100 000$", _buttonStyle))
            ApplyToTargets(m => AdminActions.GiveMoney(m, 100000));
        GUILayout.EndHorizontal();

        GUILayout.BeginHorizontal();
        if (GUILayout.Button("-1 000$", _buttonStyle))
            ApplyToTargets(m => AdminActions.TakeMoney(m, 1000));
        if (GUILayout.Button("-10 000$", _buttonStyle))
            ApplyToTargets(m => AdminActions.TakeMoney(m, 10000));
        if (GUILayout.Button("Reset à 0$", _buttonStyle))
            ApplyToTargets(m => AdminActions.SetMoney(m, 0));
        GUILayout.EndHorizontal();
    }

    private static void DrawHealthSection()
    {
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Godmode ON", _buttonStyle))
            ApplyToTargets(m => AdminActions.SetGodMode(m, true));
        if (GUILayout.Button("Godmode OFF", _buttonStyle))
            ApplyToTargets(m => AdminActions.SetGodMode(m, false));
        GUILayout.EndHorizontal();

        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Soigner 100%", _buttonStyle))
            ApplyToTargets(m => AdminActions.HealFull(m));
        if (GUILayout.Button("Tuer", _buttonStyle))
            ApplyToTargets(m => AdminActions.Kill(m));
        GUILayout.EndHorizontal();

        GUILayout.BeginHorizontal();
        if (GUILayout.Button("1 HP", _buttonStyle))
            ApplyToTargets(m => AdminActions.SetHealthToOne(m));
        if (GUILayout.Button("HP à 10%", _buttonStyle))
            ApplyToTargets(m => AdminActions.SetHealthFraction(m, 0.1f));
        GUILayout.EndHorizontal();
    }

    private static void DrawRunSection()
    {
        if (GUILayout.Button("Stage suivant", _buttonStyle))
            AdminActions.AdvanceToNextStage();
    }

    private static void DrawMiscSection()
    {
        GUILayout.Label("Invisibilité : buff Intangible (répliqué) — ennemis ignorent + meshes masqués pour tous.", _targetInfoStyle);
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Invisible ON", _buttonStyle))
            ApplyToTargets(m => AdminActions.SetInvisible(m, true));
        if (GUILayout.Button("Invisible OFF", _buttonStyle))
            ApplyToTargets(m => AdminActions.SetInvisible(m, false));
        GUILayout.EndHorizontal();

        GUILayout.Label("No gravity", _targetInfoStyle);
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("No gravity ON", _buttonStyle))
            ApplyToTargets(m => AdminActions.SetNoGravity(m, true));
        if (GUILayout.Button("No gravity OFF", _buttonStyle))
            ApplyToTargets(m => AdminActions.SetNoGravity(m, false));
        GUILayout.EndHorizontal();

        GUILayout.Label("No clip (vol libre, traverse les murs)", _targetInfoStyle);
        GUILayout.Label("Entrées du joueur ciblé : WASD + saut (↑), sprint plus vite ; touche C pour descendre (sur cette machine si tu contrôles ce perso ; coop distant : entrée « bas » répliquée).", _targetInfoStyle);
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("No clip ON", _buttonStyle))
            ApplyToTargets(m => AdminActions.SetNoClip(m, true));
        if (GUILayout.Button("No clip OFF", _buttonStyle))
            ApplyToTargets(m => AdminActions.SetNoClip(m, false));
        GUILayout.EndHorizontal();

        GUILayout.Label("Compétences sans cooldown", _targetInfoStyle);
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Instant skills ON", _buttonStyle))
            ApplyToTargets(m => AdminActions.SetInstantSkills(m, true));
        if (GUILayout.Button("Instant skills OFF", _buttonStyle))
            ApplyToTargets(m => AdminActions.SetInstantSkills(m, false));
        GUILayout.EndHorizontal();

        GUILayout.Label("Multiplicateur de dégâts", _targetInfoStyle);
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("x1 (off)", _buttonStyle))
            ApplyToTargets(m => AdminActions.SetDamageMultiplier(m, 1f));
        if (GUILayout.Button("x5", _buttonStyle))
            ApplyToTargets(m => AdminActions.SetDamageMultiplier(m, 5f));
        if (GUILayout.Button("x100", _buttonStyle))
            ApplyToTargets(m => AdminActions.SetDamageMultiplier(m, 100f));
        if (GUILayout.Button("Insta-kill", _buttonStyle))
            ApplyToTargets(m => AdminActions.SetDamageMultiplier(m, 100000f));
        GUILayout.EndHorizontal();

        GUILayout.Label("Multiplicateur de vitesse d'attaque (après calcul des stats)", _targetInfoStyle);
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("x1 (off)", _buttonStyle))
            ApplyToTargets(m => AdminActions.SetAttackSpeedMultiplier(m, 1f));
        if (GUILayout.Button("x2", _buttonStyle))
            ApplyToTargets(m => AdminActions.SetAttackSpeedMultiplier(m, 2f));
        if (GUILayout.Button("x5", _buttonStyle))
            ApplyToTargets(m => AdminActions.SetAttackSpeedMultiplier(m, 5f));
        if (GUILayout.Button("x10", _buttonStyle))
            ApplyToTargets(m => AdminActions.SetAttackSpeedMultiplier(m, 10f));
        GUILayout.EndHorizontal();
    }

    private static void DrawTeleportSection()
    {
        GUILayout.Label(
            "Les joueurs cochés dans « Cible » sont déplacés (serveur). Perso vivant requis. Si le téléporteur ou le spawn n'existe pas encore sur ce stage, le clic est ignoré.",
            _targetInfoStyle);

        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Vers téléporteur", _buttonStyle))
        {
            if (AdminActions.TryGetTeleporterFootPosition(out Vector3 p))
                ApplyToTargets(m => AdminActions.TeleportBodyToFootPosition(m, p));
        }

        if (GUILayout.Button("Vers spawn d'entrée", _buttonStyle))
        {
            if (AdminActions.TryGetStageEntrySpawnFootPosition(out Vector3 p))
                ApplyToTargets(m => AdminActions.TeleportBodyToFootPosition(m, p));
        }

        GUILayout.EndHorizontal();

        CharacterBody localBody = AdminActions.GetLocalMaster()?.GetBody();
        if (localBody != null)
        {
            if (GUILayout.Button("Vers moi (joueur local / hôte)", _buttonStyle))
            {
                Vector3 foot = localBody.footPosition;
                ApplyToTargets(m => AdminActions.TeleportBodyToFootPosition(m, foot));
            }
        }
        else
        {
            GUILayout.Label("Vers moi : pas de corps pour le joueur local (menu ou spectateur).", _targetInfoStyle);
        }

        GUILayout.Label("Vers la position d'un joueur vivant :", _targetInfoStyle);
        bool anyLivePlayer = false;
        foreach (var pcmc in PlayerCharacterMasterController.instances)
        {
            if (pcmc?.master == null) continue;
            CharacterBody body = pcmc.master.GetBody();
            if (body == null) continue;

            anyLivePlayer = true;
            string playerName = pcmc.networkUser != null && !string.IsNullOrEmpty(pcmc.networkUser.userName)
                ? pcmc.networkUser.userName
                : "Joueur";

            if (GUILayout.Button($"Vers « {Trunc(playerName, 22)} »", _buttonStyle))
            {
                Vector3 destFoot = body.footPosition;
                ApplyToTargets(m => AdminActions.TeleportBodyToFootPosition(m, destFoot));
            }
        }

        if (!anyLivePlayer)
            GUILayout.Label("Aucun joueur avec corps sur ce stage.", _targetInfoStyle);
    }

    private static void DrawInventorySection()
    {
        GUILayout.Label("Objets permanents et équipement — répliqués aux joueurs sélectionnés.", _targetInfoStyle);

        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Vider tous les items", _buttonStyle))
            ApplyToTargets(m => AdminActions.ClearAllPermanentItems(m));
        if (GUILayout.Button("Retirer équipement", _buttonStyle))
            ApplyToTargets(m => AdminActions.ClearAllEquipment(m));
        GUILayout.EndHorizontal();

        GUILayout.Space(6);
        GUILayout.Label(
            "Recherche : par défaut le clavier va au jeu — clique la zone ci‑dessous pour taper un filtre (nom ou token). Vide = tout afficher. Échap ou « Terminer » rend les touches au jeu.",
            _targetInfoStyle);
        DrawInventorySearchRow();

        _invSubtractMode = GUILayout.Toggle(_invSubtractMode, "Mode retirer : clic sur une icône d'item = −1 stack", _toggleStyle);
        GUILayout.Label("Items : clic sur l'icône = +1 (ou −1 si mode retirer). Équipements : clic = donner (remplace l'actif). Survole une icône pour le nom.", _targetInfoStyle);

        EnsureInventoryTierFoldouts();

        GUILayout.Space(8);
        DrawInventoryEquipmentPanel();

        GUILayout.Space(10);
        GUILayout.Label("Items par tier", _invTierHeaderStyle);
        DrawInventoryItemsByTierPanel();
    }

    private static void DrawInventorySearchRow()
    {
        GUILayout.BeginHorizontal();

        if (!_invSearchTyping)
        {
            string q = (_invSearchQuery ?? "").Trim();
            string preview = q.Length == 0
                ? "Filtrer… (clique ici pour activer le clavier)"
                : $"« {Trunc(q, 36)} » — clique pour modifier";
            if (GUILayout.Button(preview, _searchFieldStyle, GUILayout.Height(28), GUILayout.ExpandWidth(true)))
            {
                _invSearchTyping = true;
                _invSearchFocusPending = true;
            }
        }
        else
        {
            GUI.SetNextControlName(InvSearchControlName);
            Rect searchRect = GUILayoutUtility.GetRect(GUIContent.none, _searchFieldStyle, GUILayout.Height(28), GUILayout.ExpandWidth(true));
            _invSearchQuery = GUI.TextField(searchRect, _invSearchQuery ?? "", _searchFieldStyle);

            if (_invSearchFocusPending && Event.current.type == EventType.Repaint)
            {
                GUI.FocusControl(InvSearchControlName);
                _invSearchFocusPending = false;
            }

            Event ev = Event.current;
            if (_invSearchTyping && ev.type == EventType.KeyDown && ev.keyCode == KeyCode.Escape)
            {
                _invSearchTyping = false;
                GUI.FocusControl("");
                ev.Use();
            }

            if (GUILayout.Button("Terminer", _buttonStyle, GUILayout.Width(76), GUILayout.Height(28)))
            {
                _invSearchTyping = false;
                GUI.FocusControl("");
            }
        }

        if (GUILayout.Button("Effacer", _buttonStyle, GUILayout.Width(72), GUILayout.Height(28)))
        {
            _invSearchQuery = "";
            _invSearchTyping = false;
            GUI.FocusControl("");
        }

        GUILayout.EndHorizontal();
    }

    private static void EnsureInventoryTierFoldouts()
    {
        if (_invTierFoldoutsInitialized) return;
        _invTierFoldoutsInitialized = true;
        foreach (ItemTier tier in Enum.GetValues(typeof(ItemTier)))
        {
            if (!_invTierOpen.ContainsKey(tier))
                _invTierOpen[tier] = tier == ItemTier.Tier1 || tier == ItemTier.Tier2;
        }
    }

    private static void DrawInventoryEquipmentPanel()
    {
        GUILayout.BeginHorizontal();
        string arrow = _invEquipmentOpen ? "▼" : "▶";
        if (GUILayout.Button($"{arrow}   Équipements", _sectionHeaderStyle))
            _invEquipmentOpen = !_invEquipmentOpen;
        GUILayout.EndHorizontal();

        if (!_invEquipmentOpen)
            return;

        GUILayout.BeginVertical(_sectionBoxStyle);

        var equipRows = new List<(EquipmentIndex ei, EquipmentDef def)>();
        for (int i = 0; i < EquipmentCatalog.equipmentCount; i++)
        {
            var ei = (EquipmentIndex)i;
            if (ei == EquipmentIndex.None || !EquipmentCatalog.IsIndexValid(ei))
                continue;
            var edef = EquipmentCatalog.GetEquipmentDef(ei);
            if (edef == null) continue;

            string label = LocalizedEquipmentName(edef);
            string tokens = $"{edef.nameToken} {edef.pickupToken}";
            if (!InventoryMatchesSearch(label, tokens))
                continue;

            equipRows.Add((ei, edef));
        }

        equipRows.Sort((a, b) =>
            string.Compare(LocalizedEquipmentName(a.def), LocalizedEquipmentName(b.def), StringComparison.OrdinalIgnoreCase));

        DrawEquipmentIconGridRows(equipRows);

        GUILayout.EndVertical();
    }

    private static void DrawInventoryItemsByTierPanel()
    {
        var grouped = BuildFilteredItemsByTier();

        foreach (ItemTier tier in OrderedInventoryTiers())
        {
            if (!grouped.TryGetValue(tier, out var list) || list.Count == 0)
                continue;

            GUILayout.BeginHorizontal();
            bool wasOpen = _invTierOpen.TryGetValue(tier, out var open) && open;
            string a = wasOpen ? "▼" : "▶";
            if (GUILayout.Button(a, GUILayout.Width(26)))
                _invTierOpen[tier] = !wasOpen;
            GUILayout.Label($"{TierFrenchLabel(tier)}   ({list.Count})", _invTierHeaderStyle);
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();

            if (!_invTierOpen[tier])
                continue;

            GUILayout.BeginVertical(_sectionBoxStyle);
            DrawItemIconGridRows(list);
            GUILayout.EndVertical();

            GUILayout.Space(6);
        }
    }

    private static Dictionary<ItemTier, List<ItemDef>> BuildFilteredItemsByTier()
    {
        var map = new Dictionary<ItemTier, List<ItemDef>>();

        foreach (var def in ItemCatalog.allItemDefs)
        {
            if (def == null || def.hidden) continue;

            string label = LocalizedItemName(def);
            string tokens = $"{def.nameToken} {def.pickupToken}";
            if (!InventoryMatchesSearch(label, tokens))
                continue;

            ItemTier tier = def.tier;
            if (!map.TryGetValue(tier, out var list))
            {
                list = new List<ItemDef>();
                map[tier] = list;
            }

            list.Add(def);
        }

        foreach (var list in map.Values)
            list.Sort((a, b) => string.Compare(LocalizedItemName(a), LocalizedItemName(b), StringComparison.OrdinalIgnoreCase));

        return map;
    }

    private static IEnumerable<ItemTier> OrderedInventoryTiers()
    {
        var preferred = new[]
        {
            ItemTier.Tier1,
            ItemTier.Tier2,
            ItemTier.Tier3,
            ItemTier.Boss,
            ItemTier.Lunar,
            ItemTier.VoidTier1,
            ItemTier.VoidTier2,
            ItemTier.VoidTier3,
            ItemTier.VoidBoss,
            ItemTier.FoodTier,
            ItemTier.NoTier,
            ItemTier.AssignedAtRuntime,
        };

        var seen = new HashSet<ItemTier>();
        foreach (var t in preferred)
        {
            seen.Add(t);
            yield return t;
        }

        foreach (ItemTier t in Enum.GetValues(typeof(ItemTier)))
        {
            if (seen.Contains(t))
                continue;
            yield return t;
        }
    }

    private static string TierFrenchLabel(ItemTier tier)
    {
        return tier switch
        {
            ItemTier.Tier1 => "Blanc",
            ItemTier.Tier2 => "Vert",
            ItemTier.Tier3 => "Rouge",
            ItemTier.Boss => "Boss",
            ItemTier.Lunar => "Lunaire",
            ItemTier.NoTier => "Sans tier",
            ItemTier.VoidTier1 => "Void — blanc",
            ItemTier.VoidTier2 => "Void — vert",
            ItemTier.VoidTier3 => "Void — rouge",
            ItemTier.VoidBoss => "Void — boss",
            ItemTier.FoodTier => "Nourriture",
            ItemTier.AssignedAtRuntime => "Tier dynamique",
            _ => tier.ToString(),
        };
    }

    private static bool InventoryMatchesSearch(string displayName, string tokenHaystack)
    {
        string q = (_invSearchQuery ?? "").Trim();
        if (q.Length == 0)
            return true;

        q = q.ToLowerInvariant();
        return (displayName ?? "").ToLowerInvariant().Contains(q)
               || (tokenHaystack ?? "").ToLowerInvariant().Contains(q);
    }

    private static void DrawInventorySprite(Rect r, Sprite sprite)
    {
        Texture tex = sprite.texture;
        Rect tr = sprite.textureRect;
        float tw = tex.width;
        float th = tex.height;
        Rect uv = new Rect(tr.x / tw, tr.y / th, tr.width / tw, tr.height / th);

        Color prev = GUI.color;
        GUI.color = Color.white;
        GUI.DrawTextureWithTexCoords(r, tex, uv);
        GUI.color = prev;
    }

    private static void InventoryItemIconCell(ItemDef def)
    {
        Rect r = GUILayoutUtility.GetRect(
            InvIconCellSize,
            InvIconCellSize,
            GUILayout.ExpandWidth(false),
            GUILayout.ExpandHeight(false));

        Sprite sp = def.pickupIconSprite;
        bool hasSprite = sp != null && sp.texture != null;

        if (Event.current.type == EventType.Repaint)
        {
            GUI.Box(r, hasSprite ? GUIContent.none : new GUIContent("?"), _invIconSlotStyle);
            if (hasSprite)
            {
                Rect inner = new Rect(r.x + 3f, r.y + 3f, r.width - 6f, r.height - 6f);
                DrawInventorySprite(inner, sp);
            }
        }

        string tip = LocalizedItemName(def);
        if (!GUI.Button(r, new GUIContent("", tip), GUIStyle.none))
            return;

        ItemIndex ix = def.itemIndex;
        if (_invSubtractMode)
            ApplyToTargets(m => AdminActions.RemoveItem(m, ix, 1));
        else
            ApplyToTargets(m => AdminActions.GiveItem(m, ix, 1));
    }

    private static void InventoryEquipmentIconCell(EquipmentIndex ei, EquipmentDef edef)
    {
        Rect r = GUILayoutUtility.GetRect(
            InvIconCellSize,
            InvIconCellSize,
            GUILayout.ExpandWidth(false),
            GUILayout.ExpandHeight(false));

        Sprite sp = edef.pickupIconSprite;
        bool hasSprite = sp != null && sp.texture != null;

        if (Event.current.type == EventType.Repaint)
        {
            GUI.Box(r, hasSprite ? GUIContent.none : new GUIContent("?"), _invIconSlotStyle);
            if (hasSprite)
            {
                Rect inner = new Rect(r.x + 3f, r.y + 3f, r.width - 6f, r.height - 6f);
                DrawInventorySprite(inner, sp);
            }
        }

        string tip = LocalizedEquipmentName(edef);
        if (!GUI.Button(r, new GUIContent("", tip), GUIStyle.none))
            return;

        ApplyToTargets(m => AdminActions.GiveEquipment(m, ei));
    }

    private static void DrawItemIconGridRows(List<ItemDef> list)
    {
        for (int i = 0; i < list.Count; i += InvIconsPerRow)
        {
            GUILayout.BeginHorizontal(GUILayout.MinHeight(InvIconCellSize));
            int end = Mathf.Min(i + InvIconsPerRow, list.Count);
            for (int j = i; j < end; j++)
                InventoryItemIconCell(list[j]);
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            GUILayout.Space(4);
        }
    }

    private static void DrawEquipmentIconGridRows(List<(EquipmentIndex ei, EquipmentDef def)> rows)
    {
        for (int i = 0; i < rows.Count; i += InvIconsPerRow)
        {
            GUILayout.BeginHorizontal(GUILayout.MinHeight(InvIconCellSize));
            int end = Mathf.Min(i + InvIconsPerRow, rows.Count);
            for (int j = i; j < end; j++)
            {
                var pair = rows[j];
                InventoryEquipmentIconCell(pair.ei, pair.def);
            }

            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            GUILayout.Space(4);
        }
    }

    private static string LocalizedItemName(ItemDef def)
    {
        if (def == null)
            return "?";

        foreach (var tok in new[] { def.pickupToken, def.nameToken })
        {
            if (string.IsNullOrEmpty(tok))
                continue;
            string s = Language.GetString(tok);
            if (!string.IsNullOrEmpty(s))
                return s;
        }

        return def.name;
    }

    private static string LocalizedEquipmentName(EquipmentDef def)
    {
        if (def == null)
            return "?";

        foreach (var tok in new[] { def.pickupToken, def.nameToken })
        {
            if (string.IsNullOrEmpty(tok))
                continue;
            string s = Language.GetString(tok);
            if (!string.IsNullOrEmpty(s))
                return s;
        }

        return def.name;
    }

    private static string Trunc(string s, int maxChars)
    {
        if (string.IsNullOrEmpty(s))
            return "";
        return s.Length <= maxChars ? s : s.Substring(0, maxChars - 1) + "…";
    }
}
