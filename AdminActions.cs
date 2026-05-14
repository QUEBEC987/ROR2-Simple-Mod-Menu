using System.Collections.Generic;
using RoR2;
using UnityEngine.Networking;
using UnityEngine;

namespace StatsOverlay;

public static class AdminActions
{
    public static CharacterMaster GetLocalMaster()
    {
        var localUser = LocalUserManager.GetFirstLocalUser();
        return localUser?.cachedMaster;
    }

    public static CharacterMaster GetOtherPlayerMaster()
    {
        var local = GetLocalMaster();
        foreach (var pcmc in PlayerCharacterMasterController.instances)
        {
            if (pcmc != null && pcmc.master != null && pcmc.master != local)
                return pcmc.master;
        }
        return null;
    }

    public static void GiveMoney(CharacterMaster target, uint amount)
    {
        if (!NetworkServer.active || target == null) return;
        target.GiveMoney(amount);
    }

    public static void TakeMoney(CharacterMaster target, uint amount)
    {
        if (!NetworkServer.active || target == null) return;
        target.money = target.money > amount ? target.money - amount : 0;
    }

    public static void SetMoney(CharacterMaster target, uint amount)
    {
        if (!NetworkServer.active || target == null) return;
        target.money = amount;
    }

    public static void SetGodMode(CharacterMaster target, bool value)
    {
        if (!NetworkServer.active || target == null) return;
        var body = target.GetBody();
        if (body == null || body.healthComponent == null) return;
        body.healthComponent.godMode = value;
    }

    public static void HealFull(CharacterMaster target)
    {
        if (!NetworkServer.active || target == null) return;
        var body = target.GetBody();
        if (body == null || body.healthComponent == null) return;
        body.healthComponent.HealFraction(1f, default(ProcChainMask));
    }

    public static void Kill(CharacterMaster target)
    {
        if (!NetworkServer.active || target == null) return;
        var body = target.GetBody();
        if (body == null || body.healthComponent == null) return;
        body.healthComponent.Suicide(null, null, default(DamageTypeCombo));
    }

    public static void SetHealthToOne(CharacterMaster target)
    {
        if (!NetworkServer.active || target == null) return;
        var body = target.GetBody();
        if (body == null || body.healthComponent == null) return;
        body.healthComponent.health = 1f;
    }

    public static void SetHealthFraction(CharacterMaster target, float fraction)
    {
        if (!NetworkServer.active || target == null) return;
        var body = target.GetBody();
        if (body == null || body.healthComponent == null) return;
        body.healthComponent.health = Mathf.Max(1f, body.healthComponent.fullHealth * fraction);
    }

    public static void AdvanceToNextStage()
    {
        if (!NetworkServer.active) return;
        var run = Run.instance;
        if (run == null) return;
        if (run.nextStageScene == null)
            run.PickNextStageSceneFromCurrentSceneDestinations();
        if (run.nextStageScene != null)
            run.AdvanceStage(run.nextStageScene);
    }

    /// <summary>Masque KCC sauvegardé par joueur ; la référence CharacterMotor permet de détecter un respawn.</summary>
    private static readonly Dictionary<CharacterMaster, (int collidableMask, CharacterMotor motor)> NoClipLayerBackup =
        new Dictionary<CharacterMaster, (int, CharacterMotor)>();

    public static readonly HashSet<CharacterMaster> InvisibleMasters = new HashSet<CharacterMaster>();
    public static readonly HashSet<CharacterMaster> NoGravityMasters = new HashSet<CharacterMaster>();
    public static readonly HashSet<CharacterMaster> NoClipMasters = new HashSet<CharacterMaster>();
    public static readonly HashSet<CharacterMaster> InstantSkillsMasters = new HashSet<CharacterMaster>();
    public static readonly Dictionary<CharacterMaster, float> DamageMultMasters = new Dictionary<CharacterMaster, float>();
    public static readonly Dictionary<CharacterMaster, float> AttackSpeedMultMasters = new Dictionary<CharacterMaster, float>();

    public static void SetInvisible(CharacterMaster target, bool value)
    {
        if (target == null) return;
        if (value)
        {
            InvisibleMasters.Add(target);
            if (NetworkServer.active)
            {
                var body = target.GetBody();
                if (body != null && !body.HasBuff(RoR2Content.Buffs.Intangible))
                    body.AddBuff(RoR2Content.Buffs.Intangible);
            }
        }
        else
        {
            InvisibleMasters.Remove(target);
            var body = target.GetBody();
            if (body != null && NetworkServer.active)
            {
                body.RemoveBuff(RoR2Content.Buffs.Intangible);
                RestoreInvisibleVisualLocal(body);
            }
        }
    }

    public static void SetNoGravity(CharacterMaster target, bool value)
    {
        if (target == null) return;
        if (value) NoGravityMasters.Add(target);
        else
        {
            NoGravityMasters.Remove(target);
            var body = target.GetBody();
            if (body != null && body.characterMotor != null)
                body.characterMotor.gravityScale = 1f;
        }
    }

    public static void SetNoClip(CharacterMaster target, bool value)
    {
        if (target == null) return;
        if (value)
            NoClipMasters.Add(target);
        else
        {
            NoClipMasters.Remove(target);
            RestoreNoClipPhysics(target);
        }
    }

    private static void RestoreNoClipPhysics(CharacterMaster master)
    {
        var motor = master.GetBody()?.characterMotor;
        if (motor?.Motor != null && NoClipLayerBackup.TryGetValue(master, out var backup))
        {
            motor.Motor.CollidableLayers = new LayerMask { value = backup.collidableMask };
        }

        NoClipLayerBackup.Remove(master);

        if (!NoGravityMasters.Contains(master) && motor != null)
            motor.gravityScale = 1f;
    }

    private static void EnsureNoClipLayerBackup(CharacterMaster master, CharacterMotor motor)
    {
        if (!NoClipLayerBackup.TryGetValue(master, out var prev) || prev.motor != motor)
            NoClipLayerBackup[master] = (motor.Motor.CollidableLayers.value, motor);
    }

    /// <summary>No clip : sans collisions KCC + gravité off + déplacement libre selon les entrées du joueur cible.</summary>
    private static void ApplyNoClipFlight(CharacterBody body, float dt)
    {
        var motor = body.characterMotor;
        var master = body.master;
        var ib = body.inputBank;
        if (motor?.Motor == null || master == null || ib == null) return;

        EnsureNoClipLayerBackup(master, motor);

        motor.gravityScale = 0f;
        motor.velocity = Vector3.zero;

        motor.Motor.CollidableLayers = default;

        Vector3 wish = ib.moveVector;
        float vy = 0f;
        if (ib.jump.down)
            vy += 1f;
        if (IsNoClipDescendPressed(master))
            vy -= 1f;
        wish.y = vy;

        float speed = ib.sprint.down ? 42f : 22f;
        if (wish.sqrMagnitude > 1f)
            wish.Normalize();

        motor.AddDisplacement(wish * speed * dt);
    }

    public static void SetInstantSkills(CharacterMaster target, bool value)
    {
        if (target == null) return;
        if (value) InstantSkillsMasters.Add(target);
        else InstantSkillsMasters.Remove(target);
    }

    public static void SetDamageMultiplier(CharacterMaster target, float multiplier)
    {
        if (target == null) return;
        if (multiplier <= 1f) DamageMultMasters.Remove(target);
        else DamageMultMasters[target] = multiplier;
    }

    public static void SetAttackSpeedMultiplier(CharacterMaster target, float multiplier)
    {
        if (target == null) return;
        if (multiplier <= 1f) AttackSpeedMultMasters.Remove(target);
        else AttackSpeedMultMasters[target] = multiplier;

        var body = target.GetBody();
        if (body != null && NetworkServer.active)
            body.RecalculateStats();
    }

    public static void GiveItem(CharacterMaster target, ItemIndex itemIndex, int count)
    {
        if (!NetworkServer.active || target?.inventory == null || count <= 0) return;
        target.inventory.GiveItemPermanent(itemIndex, count);
    }

    public static void RemoveItem(CharacterMaster target, ItemIndex itemIndex, int count)
    {
        if (!NetworkServer.active || target?.inventory == null || count <= 0) return;
        target.inventory.RemoveItemPermanent(itemIndex, count);
    }

    public static void ClearAllPermanentItems(CharacterMaster target)
    {
        if (!NetworkServer.active || target?.inventory == null) return;
        var inv = target.inventory;
        foreach (ItemIndex ix in System.Enum.GetValues(typeof(ItemIndex)))
        {
            if (ix == ItemIndex.None) continue;
            var itemDef = ItemCatalog.GetItemDef(ix);
            if (itemDef == null || itemDef.hidden) continue;
            int n = inv.GetItemCountPermanent(ix);
            if (n > 0)
                inv.RemoveItemPermanent(ix, n);
        }
    }

    public static void GiveEquipment(CharacterMaster target, EquipmentIndex equipmentIndex)
    {
        if (!NetworkServer.active || target?.inventory == null) return;
        if (equipmentIndex == EquipmentIndex.None) return;
        target.inventory.SetEquipmentIndex(equipmentIndex, false);
    }

    public static void ClearAllEquipment(CharacterMaster target)
    {
        if (!NetworkServer.active || target?.inventory == null) return;
        target.inventory.SetEquipmentIndex(EquipmentIndex.None, true);
    }

    /// <summary>Déplace le corps serveur à une position monde approximative (pieds). Répliqué via le jeu.</summary>
    public static void TeleportBodyToFootPosition(CharacterMaster target, Vector3 targetFootPosition)
    {
        if (!NetworkServer.active || target == null) return;
        CharacterBody body = target.GetBody();
        if (body == null) return;
        TeleportHelper.TeleportBody(body, targetFootPosition, true);
    }

    public static bool TryGetTeleporterFootPosition(out Vector3 footPosition)
    {
        footPosition = default;
        TeleporterInteraction ti = TeleporterInteraction.instance;
        if (ti == null) return false;
        footPosition = ti.transform.position;
        return true;
    }

    public static bool TryGetStageEntrySpawnFootPosition(out Vector3 footPosition)
    {
        footPosition = default;
        Stage stage = Stage.instance;
        if (stage == null) return false;
        Transform spawn = stage.GetPlayerSpawnTransform();
        if (spawn == null) return false;
        footPosition = spawn.position;
        return true;
    }

    public static void Tick()
    {
        if (!NetworkServer.active) return;

        InvisibleMasters.RemoveWhere(m => m == null);
        NoGravityMasters.RemoveWhere(m => m == null);
        NoClipMasters.RemoveWhere(m => m == null);
        InstantSkillsMasters.RemoveWhere(m => m == null);

        foreach (var m in InvisibleMasters)
        {
            var body = m.GetBody();
            if (body != null && !body.HasBuff(RoR2Content.Buffs.Intangible))
                body.AddBuff(RoR2Content.Buffs.Intangible);
        }

        foreach (var pcmc in PlayerCharacterMasterController.instances)
        {
            if (pcmc?.master == null) continue;
            pcmc.master.hideAllyCard = InvisibleMasters.Contains(pcmc.master);
        }

        foreach (var m in NoGravityMasters)
        {
            var body = m.GetBody();
            if (body != null && body.characterMotor != null)
                body.characterMotor.gravityScale = 0f;
        }

        float dt = Time.fixedDeltaTime;
        foreach (var m in NoClipMasters)
        {
            var body = m.GetBody();
            if (body != null)
                ApplyNoClipFlight(body, dt);
        }

        foreach (var m in InstantSkillsMasters)
        {
            var body = m.GetBody();
            if (body == null || body.skillLocator == null) continue;
            ResetSkill(body.skillLocator.primary);
            ResetSkill(body.skillLocator.secondary);
            ResetSkill(body.skillLocator.utility);
            ResetSkill(body.skillLocator.special);
        }
    }

    private static void ResetSkill(GenericSkill skill)
    {
        if (skill == null) return;
        skill.stock = skill.maxStock;
        skill.rechargeStopwatch = 10000f;
    }

    /// <summary>C pour descendre si ce CharacterMaster correspond à un utilisateur local sur cette machine ; sinon entrée « bas » répliquée (coop).</summary>
    private static bool IsNoClipDescendPressed(CharacterMaster master)
    {
        foreach (var lu in LocalUserManager.readOnlyLocalUsersList)
        {
            if (lu?.cachedMaster != master) continue;
            return Input.GetKey(KeyCode.C);
        }

        var ib = master.GetBody()?.inputBank;
        return ib != null && ib.rawMoveDown.down;
    }

    private static readonly Dictionary<int, Renderer[]> InvisibleRendererCache = new Dictionary<int, Renderer[]>();

    /// <summary>
    /// À appeler sur chaque machine : masque les meshes joueurs avec buff Intangible (répliqué par le serveur).
    /// Sans ça, <see cref="CharacterBody.CharacterIsVisible"/> ne suffit pas — ce champ n'est pas un SyncVar.
    /// </summary>
    public static void SyncInvisibleVisuals()
    {
        foreach (var pcmc in PlayerCharacterMasterController.instances)
        {
            var body = pcmc?.master?.GetBody();
            if (body == null) continue;

            bool intangible = body.HasBuff(RoR2Content.Buffs.Intangible);
            body.CharacterIsVisible = !intangible;

            foreach (var r in GetCachedBodyRenderers(body))
            {
                if (r != null)
                    r.enabled = !intangible;
            }

            var cm = body.modelLocator?.modelTransform?.GetComponent<CharacterModel>();
            if (cm != null)
            {
                cm.visibility = intangible ? VisibilityLevel.Invisible : VisibilityLevel.Visible;
                cm.SetVisible(!intangible);
            }
        }
    }

    private static Renderer[] GetCachedBodyRenderers(CharacterBody body)
    {
        int id = body.gameObject.GetInstanceID();
        if (!InvisibleRendererCache.TryGetValue(id, out var arr)
            || arr == null
            || arr.Length == 0
            || arr[0] == null)
        {
            var root = body.modelLocator?.modelTransform;
            arr = root != null ? root.GetComponentsInChildren<Renderer>(true) : System.Array.Empty<Renderer>();
            InvisibleRendererCache[id] = arr;
        }

        return arr;
    }

    private static void RestoreInvisibleVisualLocal(CharacterBody body)
    {
        body.CharacterIsVisible = true;
        foreach (var r in GetCachedBodyRenderers(body))
        {
            if (r != null)
                r.enabled = true;
        }

        var cm = body.modelLocator?.modelTransform?.GetComponent<CharacterModel>();
        if (cm != null)
        {
            cm.visibility = VisibilityLevel.Visible;
            cm.SetVisible(true);
        }
    }
}
