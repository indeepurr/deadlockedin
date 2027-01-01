using DeadworksManaged.Api;
using DeadworksManaged.Api.UI;
using System.Drawing;
using System.Numerics;
using static CCitadelClientCachedPlayerStats.Types;

namespace deadlockShit
{
    public class DeadLockedPlugin : DeadworksPluginBase
    {
        public override string Name => "Deadlocked";

        [ConVar("dw_deadbots_defend_anchor_radius", Description = "Patrol radius around the guardian assigned by the Defend order")]
        public float DefendAnchorRadius { get; set; } = 600f;

        [ConVar("dw_deadbots_navgoal_timeout", Description = "Seconds before a bot abandons an unfinished navigation goal; 0 disables the timeout")]
        public float NavGoalTimeout { get; set; } = 10f;

        [ConVar("dw_deadbots_enemy_strafe_radius", Description = "Distance to circle enemy heroes and bosses")]
        public float EnemyStrafeRadius { get; set; } = 650f;

        [ConVar("dw_deadbots_friendly_strafe_min_duration", Description = "Minimum seconds before choosing another friendly trooper to strafe around")]
        public float FriendlyStrafeMinDuration { get; set; } = 2f;

        [ConVar("dw_deadbots_friendly_strafe_max_duration", Description = "Maximum seconds before choosing another friendly trooper to strafe around")]
        public float FriendlyStrafeMaxDuration { get; set; } = 5f;

        [ConVar("dw_deadbots_tier1_strafe_radius", Description = "Strafe radius around npc_trooper_boss objectives")]
        public float Tier1StrafeRadius { get; set; } = 1200f;

        [ConVar("dw_deadbots_tier2_strafe_radius", Description = "Strafe radius around npc_boss_tier2 objectives")]
        public float Tier2StrafeRadius { get; set; } = 1500f;

        [ConVar("dw_deadbots_tier3_strafe_radius", Description = "Strafe radius around npc_barrack_boss objectives")]
        public float Tier3StrafeRadius { get; set; } = 1700f;

        [ConVar("dw_deadbots_retreat_pct", Description = "Recent percentage of max health lost that triggers a retreat; 0 disables")]
        public float RetreatDamagePercent { get; set; } = 15f;

        [ConVar("dw_deadbots_retreat_interval", Description = "Seconds in which retreat damage is accumulated; 0 disables")]
        public float RetreatDamageInterval { get; set; } = 1f;

        [ConVar("dw_deadbots_lane_push_margin", Description = "Progress margin around the tower threshold for switching between lane push and defense")]
        public float LanePushMarginPercent { get; set; } = 2f;

        [ConVar("dw_deadbots_melee_enabled", Description = "Enable or disable melee attacks for all bots (1 = enabled, 0 = disabled)")]
        public bool MeleeAttacksEnabled { get; set; } = true;

        [ConVar("dw_deadbots_melee_chance_pct", Description = "Chance percentage for a bot to attempt melee when in combat melee range")]
        public float MeleeChancePercent { get; set; } = 60f;

        [ConVar("dw_deadbots_heavy_melee_chance_pct", Description = "Chance percentage to choose heavy melee when a bot decides to melee")]
        public float HeavyMeleeChancePercent { get; set; } = 25f;

        [ConVar("dw_deadbots_ability_chance_pct", Description = "Chance percentage to use an available ability when a valid enemy hero target is visible")]
        public float AbilityChancePercent { get; set; } = 60f;

        [ConVar("dw_deadbots_ability_prediction_distance", Description = "Distance in world units to lead moving ability targets along their current direction")]
        public float AbilityPredictionDistance { get; set; } = 150f;

        [ConVar("dw_deadbots_nurse_heal_threshold_pct", Description = "Nurse Harrow enables Healing Needles for teammates at or below this health percentage")]
        public float NurseHealThresholdPercent { get; set; } = 70f;

        [ConVar("dw_deadbots_parry_chance_pct", Description = "Chance percentage to parry a close, facing hostile hero's apparent heavy melee windup")]
        public float ParryChancePercent { get; set; } = 70f;

        [ConVar("dw_deadbots_senses_aim_smooth", Description = "Aim smoothing time constant in seconds; 0 disables smoothing")]
        public float AimSmoothTime { get; set; } = 0.065f;

        [ConVar("dw_deadbots_senses_aim_tolerance", Description = "Maximum aim error in degrees for a bot to count as aiming at its target")]
        public float AimTolerance { get; set; } = 10f;

        [ConVar("dw_deadbots_senses_headaim_pct", Description = "Chance percentage to aim at a target's head instead of its body")]
        public float HeadAimPercent { get; set; } = 15f;

        [ConVar("dw_deadbots_senses_hostile_scan_interval", Description = "Milliseconds between hostile target selections; invalid or removed targets trigger an immediate reselection")]
        public float HostileScanIntervalMs { get; set; } = 700f;

        [ConVar("dw_deadbots_senses_target_swap_cooldown", Description = "Seconds a bot prefers to keep its current hostile target")]
        public float TargetSwapCooldownSeconds { get; set; } = 2f;

        [ConVar("dw_deadbots_ignore_players", Description = "Ignore human-controlled players in bot targeting and director decisions (1 = enabled, 0 = disabled)")]
        public bool IgnorePlayers { get; set; } = true;

        [ConVar("dw_deadbots_debug_boss_buddha", Description = "Make selected boss entities immune to all damage (1 = enabled, 0 = disabled)")]
        public bool DebugBossBuddha { get; set; } = true;

        [ConVar("dw_deadbots_debug_buddha", Description = "Make all bots immune to all damage (1 = enabled, 0 = disabled)")]
        public bool DebugBuddha { get; set; } = false;

        [ConVar("dw_deadbots_enemy_ignore", Description = "Make bots ignore enemy bots as hostile targets (1 = enabled, 0 = disabled)")]
        public bool EnemyIgnore { get; set; } = false;

        [ConVar("dw_deadbots_debug_instantspawn", Description = "Instantly respawn bots when they die")]
        public bool DebugInstantSpawn { get; set; } = true;

        private static readonly SchemaAccessor<short> ZiplineNodeLane =
            new("CCitadelZipLineNode"u8, "m_iPrimaryLane"u8);
        private static readonly SchemaAccessor<float> ZiplineNodeCumulativeDistance =
            new("CCitadelZipLineNode"u8, "m_flCumulativeDistance"u8);

        public enum BotMainState
        {
            Idle,
            Following,
            Farming,
            Attacking,
            Defending,
            Retreating,
            SecuringKill,
            Jumping,
            Incapacitated,
            Dead
        }

        [Flags]
        public enum BotSecState
        {
            None = 0,
            Idle = 1 << 0,          // 1
            Moving = 1 << 1,        // 2
            Shooting = 1 << 2,      // 4
            LightMeleeing = 1 << 3, // 8
            HeavyMeleeing = 1 << 4, // 16
            Parrying = 1 << 5,      // 32
            PreparingItem = 1 << 6, // 64
            UsingItem = 1 << 7      // 128
        }

        public enum BotOrderState
        {
            Free,
            Cautious,
            AttackCamps,
            Bodyguard,
            PatrolLane,
            TakeCover,
            ReturnToBase,
            Recover,
            ConfidentChase,
            CautiousChase
        }

        private sealed class BotState
        {
            public uint botHandle;
            public BotMainState mainState = BotMainState.Following;
            public BotSecState secondaryState = BotSecState.Idle;
            public BotOrderState orderState = BotOrderState.Free;
            public bool hasManualOrder;
            public bool hasDirectorAssignment;
            public bool directorAssignmentIgnoredPlayers;
            public int assignedLane = -1;

            // --- moving state ---
            public CBaseEntity? anchorTarget;
            public Vector3? patrolGoal;
            public float PatrolGoalStartedAt = -1f;
            public Vector3? enemyStrafeGoal;
            public Vector3 enemyStrafeAnchorOffset;
            public Vector3 enemyStrafeOrbitOffset;
            public float EnemyStrafeSpotExpiresAt = -1f;
            public float enemyStrafeOrbitAngle;
            public int enemyStrafeOrbitDirection = 1;
            public uint strafeTargetHandle;
            public float EnemyStrafeGoalStartedAt = -1f;
            public CBaseEntity? directorPushTrooper;
            public bool directorIsPushingLane;
            public float DirectorPushTargetUntil = -1f;
            public Vector3? directorPushGoal;
            public float DirectorPushGoalStartedAt = -1f;
            public int directorPushStrafeDirection = 1;
            public bool OrderIssued;
            public Vector3 LastGoal;
            public float LastOrderTime = -999f;
            public int OrderCount;
            public int FalseRun;
            public int NoMoveReissues;
            public int FailedOrderCount;

            // --- attack logic ---
            public float MeleePressUntil = -999f;
            public float LastMeleeTime = -999f;
            public float FarmingStartTime = -999f;
            public float MeleeCD = -999f;
            public float NextMeleeDecisionTime = -999f;
            public float NextParryAttemptTime = -999f;
            public float ParryPressUntil = -999f;
            public float LastDamageDebugChatTime = -999f;

            // --- aim & threat control (Direct CBaseEntity references) ---
            public CBaseEntity? protectedTarget;
            public CBaseEntity? aimTarget;
            public CBaseEntity? threatTarget;
            public CBaseEntity? pendingThreatTarget;
            public int ThreatPriority = int.MaxValue;
            public int PendingThreatPriority = int.MaxValue;
            public float TargetSwapCooldownRemaining;
            public float LastTargetSwapUpdateTime = -1f;
            public float ThreatExpireTime = -999f;
            public float LastHostileSelectionTime = -999f;
            public float LastGuardianAssignmentTime = -999f;
            public float TowerRetreatUntil = -999f;
            public CBaseEntity? TowerRetreatTarget;
            public bool PreserveCombatDuringRetreat;
            public BotMainState MainStateBeforeRetreat = BotMainState.Idle;
            public bool HasMainStateBeforeRetreat;
            public Queue<(float Time, float Damage)> RecentDamage = new();
            public Vector3 SmoothedAimAngles;
            public bool HasSmoothedAimAngles;
            public float LastAimUpdateTime = -999f;
            public uint AimTargetHandle;
            public uint AimPartTargetHandle;
            public float NextAimPartRollTime = -1f;
            public bool AimAtHead;
            public bool isAimingAtTarget;
            public bool hasLineOfSight;
            public float LastLineOfSightTraceTime = -999f;
            public uint LineOfSightTargetHandle;
            public float LastAbilityContextUpdateTime = -999f;
            public float NextAbilityDecisionTime = -999f;
            public float AbilityPressUntil = -999f;
            public Vector3? AbilityAimOverride;
            public bool NurseHealingMode;
            public bool NurseHealingAssignment;
            public uint NurseHealingTargetHandle;
            public uint NurseHealingStrafeTargetHandle;
            public Vector3? NurseHealingStrafeGoal;
            public float NurseHealingStrafeGoalStartedAt = -1f;
            public InputButton PendingAbilityButton;
            public string? PendingAbilityName;
            public int PendingAbilityChargesBefore;
            public float PendingAbilityVerifyAt = -999f;
            public List<CCitadelPlayerPawn> NearbyTeammates = new();
            public List<CNPC_Trooper> NearbyFriendlyTroopers = new();
            public List<CCitadelPlayerPawn> NearbyEnemies = new();
            public List<CNPC_Trooper> NearbyEnemyTroopers = new();
            public bool AbilityTargetHasLineOfSight;
            public int AbilityTargetHealth;
            public float AbilityTargetStamina;
            public float NextAbilityUpgradeCheck = -999f;
            public bool AbilitiesFullyUpgraded;

            // --- relevant scans ---
            // leaving this for reference as pickups should also be recovered by the bot:
            // citadel_pickup_gold = souls from crates
            // citadel_pickup_modifier = permanent buffs from statues
            // citadel_item_powerup_spawner = bridge buff
            // citadel_item_pickup_revuj* = rejuvenator
            public List<CBaseEntity> cratesNearby = new();
            public List<List<CBeam>> crateOutlines = new();

            // --- debug ---
            public List<CBeam> lookLine = new();
            public CPointWorldText? stateText;
        }

        private sealed class ZiplineLaneData
        {
            public List<(CBaseEntity Entity, short Lane, float CumulativeDistance)> Nodes { get; } = new();
            public float FirstDistance { get; init; }
            public float TotalDistance { get; init; }
            public bool ReverseForTeam2 { get; init; }
        }

        private enum AbilityTargetKind
        {
            EnemyHero,
            FriendlyHero,
            FriendlyTrooper,
            FriendlyTrooperThenHero
        }

        private enum AbilityAimPoint
        {
            Center,
            Feet
        }

        private sealed record AbilityUsagePolicy(
            int MinimumTeammates = 0,
            int MinimumFriendlyTroopers = 0,
            int MinimumEnemies = 1,
            int MinimumEnemyTroopers = 0,
            int? TargetHealthAtMost = null,
            bool AimAtHead = false,
            AbilityTargetKind TargetKind = AbilityTargetKind.EnemyHero,
            bool RequiresLineOfSight = true,
            AbilityAimPoint AimPoint = AbilityAimPoint.Center,
            bool Predictive = false,
            bool Toggle = false);

        /// <summary>
        /// Owns shared world knowledge and the single periodic nearby-breakable scan.
        /// BotState remains responsible for each bot's individual decisions and actions.
        /// </summary>
        private sealed class BotDirector
        {
            public sealed record HostileInfo(CBaseEntity Entity, int Priority, int Lane = -1);

            public sealed record GuardianLaneInfo(
                CBaseEntity Entity,
                int TeamNum,
                int Lane,
                string DesignerName)
            {
                public Vector3 Position => Entity.Position;
                public bool IsAlive => Entity.IsValid && Entity.Health > 0;
            }

            private static readonly SchemaAccessor<int> TrooperBossLane =
                new("CNPC_TrooperBoss"u8, "m_iLane"u8);
            private static readonly SchemaAccessor<int> Tier2BossLane =
                new("CNPC_Boss_Tier2"u8, "m_iLane"u8);
            private static readonly SchemaAccessor<int> BarrackBossLane =
                new("CNPC_BarrackBoss"u8, "m_iLane"u8);
            private static readonly string[] HostileBossNames =
                { "npc_trooper_boss", "npc_barrack_boss", "npc_boss_tier2" };

            private readonly List<CBaseEntity> _breakables = new();
            private readonly List<HostileInfo> _hostiles = new();
            private readonly HashSet<uint> _hostileHandles = new();
            private readonly Dictionary<uint, GuardianLaneInfo> _guardianInfo = new();
            private readonly Dictionary<int, List<GuardianLaneInfo>> _guardianLanesByTeam = new()
            {
                [2] = new(), // Amber
                [3] = new()  // Sapphire
            };
            private readonly Dictionary<uint, CBaseEntity> _guardianBlockers = new();
            private readonly Dictionary<uint, List<CBeam>> _guardianOutlines = new();
            private readonly Dictionary<int, int[]> _laneProgressByTeam = new()
            {
                [2] = new int[3],
                [3] = new int[3]
            };
            private readonly Dictionary<(uint Guardian, int Lane, int AttackingTeam), (float Time, int Count)>
                _guardianTrooperCountCache = new();

            public int BreakableCount => _breakables.Count;
            public bool ShowOutlines { get; private set; }
            public IReadOnlyDictionary<int, List<GuardianLaneInfo>> GuardianLanesByTeam => _guardianLanesByTeam;
            public IReadOnlyList<HostileInfo> Hostiles => _hostiles;

            public int GetLaneProgress(int teamNum, int lane)
                => _laneProgressByTeam.TryGetValue(teamNum, out var laneProgress)
                    && lane >= 0 && lane < laneProgress.Length
                    ? laneProgress[lane]
                    : 0;

            public void SetLaneProgress(int teamNum, IReadOnlyDictionary<int, int> laneProgress)
            {
                if (!_laneProgressByTeam.TryGetValue(teamNum, out var storedProgress))
                    _laneProgressByTeam[teamNum] = storedProgress = new int[3];

                Array.Clear(storedProgress);
                foreach (var (lane, progress) in laneProgress)
                    if (lane >= 0 && lane < storedProgress.Length)
                        storedProgress[lane] = Math.Clamp(progress, 0, 100);
            }

            public IEnumerable<GuardianLaneInfo> GetLivingGuardianLanesForTeam(int teamNum)
                => _guardianLanesByTeam.TryGetValue(teamNum, out var guardians)
                    ? guardians.Where(guardian => guardian.IsAlive)
                    : Enumerable.Empty<GuardianLaneInfo>();

            public GuardianLaneInfo? FindNearestGuardian(int teamNum, Vector3 position)
            {
                GuardianLaneInfo? nearest = null;
                float nearestDistanceSquared = float.MaxValue;
                foreach (var guardian in GetLivingGuardianLanesForTeam(teamNum))
                {
                    float distanceSquared = Vector3.DistanceSquared(position, guardian.Position);
                    if (distanceSquared >= nearestDistanceSquared) continue;
                    nearest = guardian;
                    nearestDistanceSquared = distanceSquared;
                }
                return nearest;
            }

            public GuardianLaneInfo? FindGuardianInLane(int teamNum, int lane, Vector3 position)
                => GetLivingGuardianLanesForTeam(teamNum)
                    .Where(guardian => guardian.Lane == lane)
                    .OrderBy(guardian => Vector3.DistanceSquared(position, guardian.Position))
                    .FirstOrDefault();

            public GuardianLaneInfo? FindPriorityGuardian(int teamNum, int lane)
                => GetLivingGuardianLanesForTeam(teamNum)
                    .Where(guardian => guardian.Lane == lane)
                    .OrderBy(guardian => guardian.DesignerName switch
                    {
                        "npc_trooper_boss" => 0,
                        "npc_boss_tier2" => 1,
                        "npc_barrack_boss" => 2,
                        _ => int.MaxValue
                    })
                    .FirstOrDefault();

            public void Reset()
            {
                foreach (var blocker in _guardianBlockers.Values)
                    if (blocker != null && blocker.IsValid) blocker.Remove();
                foreach (var outlines in _guardianOutlines.Values) CBeam.RemoveAll(outlines);
                _guardianInfo.Clear();
                foreach (var guardians in _guardianLanesByTeam.Values) guardians.Clear();
                _guardianBlockers.Clear();
                _guardianOutlines.Clear();
                _breakables.Clear();
                _hostiles.Clear();
                _hostileHandles.Clear();
                _guardianTrooperCountCache.Clear();
                foreach (var laneProgress in _laneProgressByTeam.Values)
                    Array.Clear(laneProgress);
            }

            public void RefreshHostiles(bool ignorePlayers, bool ignoreEnemyBots)
            {
                _hostiles.Clear();
                _hostileHandles.Clear();

                foreach (var hero in Entities.ByClass<CCitadelPlayerPawn>())
                    if (IsLiveTeamEntity(hero)
                        && (!ignorePlayers || hero.Controller?.IsBot == true)
                        && (!ignoreEnemyBots || hero.Controller?.IsBot != true))
                        AddHostile(hero, 0);

                foreach (var name in HostileBossNames)
                    foreach (var boss in Entities.ByDesignerName(name))
                        if (IsLiveTeamEntity(boss))
                        {
                            int lane = _guardianInfo.TryGetValue(boss.EntityHandle, out var info)
                                ? info.Lane
                                : -1;
                            int attackingTeam = boss.TeamNum == 2 ? 3 : 2;
                            if (lane >= 0
                                && !IsGuardianEngagedByLaneTroopers(boss, lane, attackingTeam)) continue;
                            AddHostile(boss, 1, lane);
                        }

                foreach (var trooper in Entities.ByClass<CNPC_Trooper>())
                    if (!trooper.IsDormant && IsLiveTeamEntity(trooper))
                        AddHostile(trooper, 2, trooper.Lane);
            }

            public bool ContainsHostile(uint entityHandle) => _hostileHandles.Contains(entityHandle);

            public int? GetHostilePriority(uint entityHandle)
                => _hostiles.FirstOrDefault(hostile => hostile.Entity.EntityHandle == entityHandle)?.Priority;

            private void AddHostile(CBaseEntity entity, int priority, int lane = -1)
            {
                _hostiles.Add(new HostileInfo(entity, priority, lane));
                _hostileHandles.Add(entity.EntityHandle);
            }

            public bool IsGuardianEngagedByLaneTroopers(
                CBaseEntity guardian,
                int lane,
                int attackingTeam)
                => CountLaneTroopersAttackingGuardian(guardian, lane, attackingTeam) > 0;

            public int CountLaneTroopersAttackingGuardian(
                CBaseEntity guardian,
                int lane,
                int attackingTeam)
            {
                var key = (guardian.EntityHandle, lane, attackingTeam);
                float now = GlobalVars.CurTime;
                if (_guardianTrooperCountCache.TryGetValue(key, out var cached)
                    && now - cached.Time < 0.2f)
                    return cached.Count;

                int count = Entities.ByClass<CNPC_Trooper>().Count(trooper =>
                    !trooper.IsDormant && trooper.IsValid && trooper.Health > 0
                    && trooper.TeamNum == attackingTeam && trooper.Lane == lane
                    && trooper.UsingBossWeapon
                    && Vector3.DistanceSquared(trooper.Position, guardian.Position) <= 1200f * 1200f);
                _guardianTrooperCountCache[key] = (now, count);
                return count;
            }

            private static bool IsLiveTeamEntity(CBaseEntity entity)
                => entity != null && entity.IsValid && entity.Health > 0
                    && (entity.TeamNum == 2 || entity.TeamNum == 3);

            public void ScanGuardians()
            {
                foreach (var name in new[] {
                        "npc_boss_tier2",
                        //"npc_boss_tier3",
                        //"npc_base_defense_sentry",
                        "npc_barrack_boss",
                        //"npc_super_neutral",
                        //"npc_trooper_neutral",
                        //"npc_neutral_bug",
                        "npc_trooper_boss",
                    })
                {
                    foreach (var guardian in Entities.ByDesignerName(name))
                    {
                        if (guardian == null || !guardian.IsValid || guardian.Health <= 0 || guardian.Collision == null) continue;
                        if (_guardianInfo.ContainsKey(guardian.EntityHandle)) continue;

                        int lane = ReadGuardianLane(guardian);
                        var guardianInfo = new GuardianLaneInfo(guardian, guardian.TeamNum, lane, name);
                        _guardianInfo[guardian.EntityHandle] = guardianInfo;
                        if (!_guardianLanesByTeam.TryGetValue(guardian.TeamNum, out var teamGuardians))
                            _guardianLanesByTeam[guardian.TeamNum] = teamGuardians = new();
                        teamGuardians.Add(guardianInfo);

                        var mins = guardian.Collision.WorldMins;
                        var maxs = guardian.Collision.WorldMaxs;
                        var center = (mins + maxs) * 0.5f;
                        var halfExtents = (maxs - mins) * 0.5f;
                        uint handle = guardian.EntityHandle;
                        var blocker = Nav.CreateBlocker(center, halfExtents);
                        if (blocker != null) _guardianBlockers[handle] = blocker;
                        if (ShowOutlines) CreateGuardianOutline(handle, guardian);
                    }
                }
            }

            public void OnEntityDeleted(CBaseEntity entity)
            {
                uint handle = entity.EntityHandle;
                if (_guardianBlockers.Remove(handle, out var blocker))
                {
                    if (blocker != null && blocker.IsValid) blocker.Remove();
                }

                if (_guardianInfo.Remove(handle, out var guardianInfo)
                    && _guardianLanesByTeam.TryGetValue(guardianInfo.TeamNum, out var teamGuardians))
                    teamGuardians.Remove(guardianInfo);
                RemoveGuardianOutline(handle);

                RemoveBreakable(entity);
                _hostiles.RemoveAll(hostile => hostile.Entity.EntityHandle == handle);
            }

            public void RefreshBreakables()
            {
                _breakables.Clear();
                foreach (var entity in Entities.All)
                {
                    if (entity == null || !entity.IsValid || entity.Health <= 0) continue;

                    var name = entity.SubclassVData?.Name ?? "";
                    if (name.Contains("crate", StringComparison.OrdinalIgnoreCase)
                        || name.Contains("candy_cauldron", StringComparison.OrdinalIgnoreCase)
                        || name.Contains("item_container", StringComparison.OrdinalIgnoreCase)
                        || name.Contains("statue", StringComparison.OrdinalIgnoreCase))
                        _breakables.Add(entity);
                }
            }

            public void RemoveBreakable(CBaseEntity entity)
                => _breakables.RemoveAll(e => e == null || !e.IsValid || e.EntityHandle == entity.EntityHandle);

            public bool ToggleOutlines(Dictionary<uint, BotState> botStates)
            {
                ShowOutlines = !ShowOutlines;
                if (ShowOutlines)
                {
                    UpdateNearbyCrates(botStates);
                    foreach (var (handle, guardianInfo) in _guardianInfo)
                        if (guardianInfo.IsAlive) CreateGuardianOutline(handle, guardianInfo.Entity);
                }
                else
                {
                    ClearCrateOutlines(botStates.Values);
                    foreach (var handle in _guardianOutlines.Keys.ToArray()) RemoveGuardianOutline(handle);
                }

                return ShowOutlines;
            }

            private void CreateGuardianOutline(uint handle, CBaseEntity guardian)
            {
                if (guardian.Collision == null || _guardianOutlines.ContainsKey(handle)) return;
                _guardianOutlines[handle] = CBeam.CreateBox(
                    guardian.Collision.WorldMins,
                    guardian.Collision.WorldMaxs,
                    width: 2f,
                    color: Color.Red);
            }

            private void RemoveGuardianOutline(uint handle)
            {
                if (!_guardianOutlines.TryGetValue(handle, out var outlines)) return;
                CBeam.RemoveAll(outlines);
                _guardianOutlines.Remove(handle);
            }

            private static int ReadGuardianLane(CBaseEntity guardian)
                => guardian.DesignerName switch
                {
                    "npc_trooper_boss" => TrooperBossLane.Get(guardian.Handle),
                    "npc_boss_tier2" => Tier2BossLane.Get(guardian.Handle),
                    "npc_barrack_boss" => BarrackBossLane.Get(guardian.Handle),
                    _ => -1
                };

            private static void ClearCrateOutlines(IEnumerable<BotState> botStates)
            {
                foreach (var state in botStates)
                {
                    foreach (var outline in state.crateOutlines) CBeam.RemoveAll(outline);
                    state.crateOutlines.Clear();
                }
            }

            public void UpdateNearbyCrates(Dictionary<uint, BotState> botStates)
            {
                if (botStates.Count == 0) return;

                foreach (var state in botStates.Values)
                {
                    var current = CBaseEntity.FromHandle<CCitadelPlayerPawn>(state.botHandle);
                    if (current == null || !current.IsValid) continue;

                    var position = current.Position;
                    state.cratesNearby.Clear();
                    foreach (var outline in state.crateOutlines) CBeam.RemoveAll(outline);
                    state.crateOutlines.Clear();

                    foreach (var breakable in _breakables)
                    {
                        if (breakable == null || !breakable.IsValid || breakable.Health <= 0) continue;
                        if (Vector3.DistanceSquared(position, breakable.Position) > 250f * 250f) continue;

                        state.cratesNearby.Add(breakable);
                        if (ShowOutlines && breakable.Collision != null)
                            state.crateOutlines.Add(CBeam.CreateBox(
                                breakable.Collision.WorldMins,
                                breakable.Collision.WorldMaxs,
                                width: 2f,
                                color: Color.Yellow));
                    }
                }
            }
        }

        // ------------------| TUNING CONSTANTS |------------------ //
        private const float FollowStopDistance = 100f;
        private const float FollowResumeDistance = 250f;
        private const float HostileScanRadius = 1800f;
        private const float VeryCloseTargetDistance = 300f;
        private const float DefenderLowHealthPercent = 30f;
        private const float GuardianAssignmentRefreshInterval = 0.5f;
        private const float EnemyStrafeMinimumRadiusFraction = 0.75f;
        private const float EnemyStrafeSpotMinDuration = 4f;
        private const float EnemyStrafeSpotMaxDuration = 8f;
        private const float EnemyStrafeOrbitMinRadius = 90f;
        private const float EnemyStrafeOrbitMaxRadius = 130f;
        private const float EnemyStrafeWaypointReachedDistance = 65f;
        private const float TowerDamageRetreatMinDuration = 0.5f;
        private const float TowerDamageRetreatMaxDuration = 2f;
        private const float ZiplineNodeNearbyDistance = 400f;
        private const float TrooperWaveGroupRadius = 900f;
        private const float RepathGoalDrift = 150f;
        private const float RepathMinInterval = 0.5f;
        private const int ArrivedFalseRun = 8;

        private const float LightMeleePressTime = 0.05f;
        private const float LightMeleeInterval = 0.8f;
        private const float HeavyMeleePressTime = 0.6f;
        private const float HeavyMeleeInterval = 1.5f;
        private const float HeavyMeleeHoldDetectionTime = 0.15f;
        private const float LineOfSightCacheDuration = 0.1f;

        private const float LookLineLength = 500f;
        private const float LookLineInterval = 0.1f;
        private const float LookLineWidth = 2f;
        private const bool LookLineShowTarget = true;

        private readonly Dictionary<uint, BotState> _botStates = new();
        private readonly Dictionary<Heroes, Dictionary<string, AbilityUsagePolicy>> _abilityUsageByHero =
            CreateAbilityUsagePolicies();
        private List<(CBaseEntity Entity, short Lane, float CumulativeDistance)>? _cachedZiplineNodes;
        private readonly Dictionary<short, ZiplineLaneData> _ziplineLanes = new();
        private readonly BotDirector _director = new();
        private IHandle? _directorScanTimer;

        private static Dictionary<Heroes, Dictionary<string, AbilityUsagePolicy>> CreateAbilityUsagePolicies()
        {
            var policies = Enum.GetValues<Heroes>().ToDictionary(
                hero => hero,
                _ => new Dictionary<string, AbilityUsagePolicy>(StringComparer.OrdinalIgnoreCase));
            // Familiar (Rem)
            policies[Heroes.Familiar]["ability_familiar_ability01"] = new AbilityUsagePolicy(
                MinimumEnemies: 1,
                TargetKind: AbilityTargetKind.EnemyHero,
                AimPoint: AbilityAimPoint.Feet,
                Predictive: true);
            policies[Heroes.Familiar]["ability_familiar_ability02"] = new AbilityUsagePolicy(
                MinimumTeammates: 1,
                MinimumEnemies: 0,
                TargetKind: AbilityTargetKind.FriendlyHero,
                AimPoint: AbilityAimPoint.Center);
            policies[Heroes.Familiar]["ability_familiar_ability03"] = new AbilityUsagePolicy(
                MinimumEnemies: 0,
                TargetKind: AbilityTargetKind.FriendlyTrooperThenHero,
                AimPoint: AbilityAimPoint.Center);
            // Nurse (Harrow)
            policies[Heroes.Nurse]["ability_nurse_leech_therapy"] = new AbilityUsagePolicy(
                MinimumEnemies: 1,
                TargetKind: AbilityTargetKind.EnemyHero,
                AimPoint: AbilityAimPoint.Feet,
                Predictive: true
            );
            policies[Heroes.Nurse]["ability_nurse_adrenaline_rush"] = new AbilityUsagePolicy(
                MinimumTeammates: 1,
                MinimumEnemies: 1,
                TargetKind: AbilityTargetKind.FriendlyHero,
                AimPoint: AbilityAimPoint.Center
            );
            policies[Heroes.Nurse]["ability_nurse_healing_needles"] = new AbilityUsagePolicy(
                MinimumTeammates: 1,
                MinimumEnemies: 0,
                TargetKind: AbilityTargetKind.FriendlyHero,
                AimPoint: AbilityAimPoint.Center,
                RequiresLineOfSight: false,
                Toggle: true
            );

            return policies;
        }
        private IHandle? _laneProgressTimer;
        private IHandle? _laneProgressScanTimer;
        private bool _laneProgressDebugEnabled;
        private bool _drawLookLines;
        private bool _showBotStateText;
        private const string BotRadialPanelId = "deadlocked-bot-radial";
        private const float RadialMenuToggleCooldown = 1.0f;
        private readonly HashSet<int> _cosmetic1HeldSlots = new();
        private readonly HashSet<int> _radialMenuOpenSlots = new();
        private readonly Dictionary<int, float> _radialMenuToggleTimes = new();
        private readonly Dictionary<int, float> _meleeButtonHeldSince = new();
        private float _lastLookLineTime = -999f;

        private const float BlockHalfWidth = 150f;
        private const float BlockHalfHeight = 150f;
        private CBaseEntity? _testBlocker;
        private List<CBeam>? _blockerOutline;

        // --------------------------------| DEADWORKS CALLBACKS |-------------------------------- //
        public override void OnLoad(bool isReload)
        {
            Console.WriteLine($"Deadlocked loaded (reload={isReload})");

            UI.Panel(BotRadialPanelId).On("select", e =>
            {
                var selection = e.ArgAt(0, "Unknown");
                string result = selection.ToLowerInvariant() switch
                {
                    "follow" => OrderBotsToFollow(e.Caller),
                    "defend" => OrderBotsToDefendNearestGuardians(),
                    "attack" => OrderBotsToAttackPriorityTarget(e.Caller),
                    _ => $"Selected: {selection} (no order is assigned for this option yet)"
                };

                UI.Panel(BotRadialPanelId).Set(
                    e.Caller.Recipients,
                    "selection",
                    result);
            });

            UI.Panel(BotRadialPanelId).On("close", e => CloseRadialMenuFromUi(e.Caller));
        }

        public override void OnStartupServer()
        {
            _cosmetic1HeldSlots.Clear();
            _radialMenuOpenSlots.Clear();
            _radialMenuToggleTimes.Clear();
            ConVar.Find("sv_cheats")?.SetInt(1);
            Log($"SetAiEnabled(false) on server startup -> {Bots.SetAiEnabled(false)}");
            ConVar.Find("citadel_rapid_stamina_regen")?.SetBool(true);
            ConVar.Find("citadel_allow_purchasing_anywhere")?.SetInt(1);

            StopDirectorScanning();
            StopLaneProgressScanning();
            _laneProgressDebugEnabled = false;
            StopLaneProgressReporting();
            _director.Reset();
            _cachedZiplineNodes = null;
            _ziplineLanes.Clear();

            Timer.Once(5.Seconds(), () => {
                _director.RefreshBreakables();
                _director.ScanGuardians();
                UpdateDirectorLaneProgress();
                StartLaneProgressScanning();
                AssignDirectorOrders();
                if (_laneProgressDebugEnabled) StartLaneProgressReporting();
            });

        }

        public override void OnUnload()
        {
            StopDirectorScanning();
            StopLaneProgressScanning();
            _laneProgressDebugEnabled = false;
            StopLaneProgressReporting();
            foreach (var controller in Players.GetAll())
                if (_radialMenuOpenSlots.Contains(controller.Slot)) CloseRadialMenu(controller);
            _cosmetic1HeldSlots.Clear();
            Server.ExecuteCommand("trooper_kill_all");
            Server.ExecuteCommand("bot_kick_all");

            foreach (var handle in _botStates.Keys.ToArray())
            {
                if (_botStates.TryGetValue(handle, out var state))
                {
                    CleanupBotState(state, "plugin unload");
                    _botStates.Remove(handle);
                }
            }

            _testBlocker?.Remove();
            _testBlocker = null;
            CBeam.RemoveAll(_blockerOutline ?? []);

            _director.Reset();
            _cachedZiplineNodes = null;
            _ziplineLanes.Clear();
        }

        public override void OnEntityDeleted(EntityDeletedEvent args)
        {
            var entity = args.Entity;
            if (entity == null) return;

            _director.OnEntityDeleted(entity);
        }

        public override void OnGameFrame(bool simulating, bool firstTick, bool lastTick)
        {
            if (!simulating || _botStates == null) return;

            UpdateLookLines();

            foreach (var handle in _botStates.Keys.ToArray())
            {
                var pawn = CBaseEntity.FromHandle<CCitadelPlayerPawn>(handle);

                if (pawn == null || !pawn.IsValid)
                {
                    if (_botStates.TryGetValue(handle, out var state))
                    {
                        CleanupBotState(state, "bot no longer valid");
                        _botStates.Remove(handle);
                    }
                    continue;
                }

                var botstate = _botStates[handle];
                if (botstate == null) return;
                EnsureBotAbilitiesUpgraded(pawn, botstate, GlobalVars.CurTime);
                float now = GlobalVars.CurTime;

                if (IsIgnoredHeroTarget(botstate.anchorTarget)
                    || IsIgnoredHeroTarget(botstate.protectedTarget)
                    || IsIgnoredHeroTarget(botstate.aimTarget)
                    || IsIgnoredHeroTarget(botstate.threatTarget)
                    || IsIgnoredHeroTarget(botstate.pendingThreatTarget))
                {
                    botstate.anchorTarget = null;
                    botstate.protectedTarget = null;
                    botstate.aimTarget = null;
                    botstate.threatTarget = null;
                    botstate.pendingThreatTarget = null;
                    botstate.ThreatPriority = int.MaxValue;
                    botstate.PendingThreatPriority = int.MaxValue;
                    botstate.ThreatExpireTime = -999f;
                    botstate.mainState = BotMainState.Following;
                    botstate.orderState = BotOrderState.Free;
                    botstate.hasDirectorAssignment = false;
                    botstate.directorAssignmentIgnoredPlayers = false;
                    botstate.assignedLane = -1;
                    botstate.OrderIssued = false;
                    botstate.LastOrderTime = -999f;
                    botstate.strafeTargetHandle = 0;
                    botstate.enemyStrafeGoal = null;
                }

                botstate.cratesNearby?.RemoveAll(c => c == null || !c.IsValid || c.Health <= 0);
                bool hasNearbyCrates = botstate.cratesNearby != null && botstate.cratesNearby.Count > 0;

                UpdateAbilityWorldContext(pawn, botstate, now);
                UpdateNurseHealingMode(pawn, botstate, now);
                UpdateAbilityUsage(pawn, botstate, now);
                float targetSwapDeltaTime = botstate.LastTargetSwapUpdateTime < 0f
                    ? 0f
                    : MathF.Max(0f, now - botstate.LastTargetSwapUpdateTime);
                botstate.LastTargetSwapUpdateTime = now;

                var currentThreat = botstate.threatTarget;
                bool currentTargetLost = currentThreat != null
                    && (!currentThreat.IsValid || currentThreat.Health <= 0
                        || IsIgnoredHeroTarget(currentThreat)
                        || currentThreat.TeamNum == pawn.TeamNum
                        || !_director.ContainsHostile(currentThreat.EntityHandle));
                if (currentTargetLost)
                {
                    botstate.threatTarget = null;
                    botstate.ThreatPriority = int.MaxValue;
                    botstate.ThreatExpireTime = -999f;
                    botstate.pendingThreatTarget = null;
                    botstate.PendingThreatPriority = int.MaxValue;
                }

                bool currentThreatValid = botstate.threatTarget != null
                    && botstate.threatTarget.IsValid
                    && botstate.threatTarget.Health > 0
                    && now < botstate.ThreatExpireTime;
                float hostileScanIntervalSeconds = MathF.Max(0f, HostileScanIntervalMs) / 1000f;
                if (!botstate.NurseHealingAssignment && (currentTargetLost
                    || now - botstate.LastHostileSelectionTime >= hostileScanIntervalSeconds))
                {
                    botstate.LastHostileSelectionTime = now;
                    var candidate = FindBestHostileTarget(
                        pawn,
                        botstate.assignedLane >= 0 ? botstate.assignedLane : null,
                        IsDefendingTower(botstate));
                    if (candidate == null)
                    {
                        botstate.pendingThreatTarget = null;
                        botstate.PendingThreatPriority = int.MaxValue;
                        bool dropDistantDefenderHero = IsDefendingTower(botstate)
                            && botstate.threatTarget is CCitadelPlayerPawn currentHero
                            && !ShouldDefenderEngageHero(pawn, botstate, currentHero);
                        if (!currentThreatValid || dropDistantDefenderHero)
                        {
                            botstate.threatTarget = null;
                            botstate.ThreatPriority = int.MaxValue;
                            botstate.ThreatExpireTime = -999f;
                        }
                    }
                    else
                    {
                        int candidatePriority = _director.GetHostilePriority(candidate.EntityHandle)
                            ?? (candidate is CCitadelPlayerPawn ? 0 : int.MaxValue - 1);
                        bool switchDefenderToTrooper = IsDefendingTower(botstate)
                            && candidate is CNPC_Trooper
                            && botstate.threatTarget is CCitadelPlayerPawn currentHero
                            && !ShouldDefenderEngageHero(pawn, botstate, currentHero);
                        if (!currentThreatValid
                            || botstate.threatTarget!.EntityHandle == candidate.EntityHandle
                            || switchDefenderToTrooper)
                        {
                            SetThreatTarget(botstate, candidate, candidatePriority, now);
                        }
                        else
                        {
                            botstate.pendingThreatTarget = candidate;
                            botstate.PendingThreatPriority = candidatePriority;
                            botstate.ThreatExpireTime = now + 1.0f;
                        }
                    }
                }

                var pendingThreat = botstate.pendingThreatTarget;
                if (pendingThreat != null
                    && (!pendingThreat.IsValid || pendingThreat.Health <= 0
                        || IsIgnoredHeroTarget(pendingThreat)
                        || pendingThreat.TeamNum == pawn.TeamNum
                        || !_director.ContainsHostile(pendingThreat.EntityHandle)))
                {
                    botstate.pendingThreatTarget = null;
                    botstate.PendingThreatPriority = int.MaxValue;
                    pendingThreat = null;
                }

                currentThreatValid = botstate.threatTarget != null
                    && botstate.threatTarget.IsValid
                    && botstate.threatTarget.Health > 0
                    && now < botstate.ThreatExpireTime;
                if (pendingThreat != null && botstate.threatTarget != null)
                {
                    if (!currentThreatValid)
                    {
                        SetThreatTarget(botstate, pendingThreat, botstate.PendingThreatPriority, now);
                    }
                    else if (pendingThreat.EntityHandle == botstate.threatTarget.EntityHandle)
                    {
                        botstate.ThreatExpireTime = now + 1.0f;
                        botstate.pendingThreatTarget = null;
                        botstate.PendingThreatPriority = int.MaxValue;
                    }
                    else
                    {
                        float pendingDistanceSquared = Vector3.DistanceSquared(pawn.Position, pendingThreat.Position);
                        float currentDistanceSquared = Vector3.DistanceSquared(pawn.Position, botstate.threatTarget.Position);
                        bool higherPriorityAndCloser = botstate.PendingThreatPriority < botstate.ThreatPriority
                            && pendingDistanceSquared < currentDistanceSquared;
                        float cooldownRate = higherPriorityAndCloser ? 4f : 1f;
                        botstate.TargetSwapCooldownRemaining = MathF.Max(
                            0f,
                            botstate.TargetSwapCooldownRemaining - targetSwapDeltaTime * cooldownRate);
                        if (botstate.TargetSwapCooldownRemaining <= 0f)
                            SetThreatTarget(botstate, pendingThreat, botstate.PendingThreatPriority, now);
                    }
                }
                else
                {
                    botstate.TargetSwapCooldownRemaining = MathF.Max(
                        0f,
                        botstate.TargetSwapCooldownRemaining - targetSwapDeltaTime);
                }

                if (botstate.NurseHealingAssignment)
                {
                    var healingTarget = CBaseEntity.FromHandle<CCitadelPlayerPawn>(botstate.NurseHealingTargetHandle);
                    botstate.threatTarget = null;
                    botstate.pendingThreatTarget = null;
                    botstate.ThreatPriority = int.MaxValue;
                    botstate.PendingThreatPriority = int.MaxValue;
                    botstate.ThreatExpireTime = -999f;
                    if (botstate.mainState != BotMainState.Retreating)
                    {
                        botstate.mainState = BotMainState.Following;
                        botstate.orderState = BotOrderState.Bodyguard;
                    }
                    bool usingOtherNurseAbility = botstate.NurseHealingMode
                        && now < botstate.AbilityPressUntil
                        && botstate.PendingAbilityName != null
                        && !string.Equals(botstate.PendingAbilityName, "ability_nurse_healing_needles", StringComparison.OrdinalIgnoreCase);
                    botstate.protectedTarget = healingTarget;
                    botstate.anchorTarget = healingTarget;
                    if (!usingOtherNurseAbility)
                        botstate.aimTarget = healingTarget;
                    botstate.secondaryState &= ~(BotSecState.LightMeleeing | BotSecState.HeavyMeleeing);
                    botstate.enemyStrafeGoal = null;
                    botstate.directorPushGoal = null;
                }

                if (botstate.mainState == BotMainState.Attacking)
                {
                    var attackTarget = currentThreatValid ? botstate.threatTarget : null;

                    if (attackTarget != null)
                    {
                        if (botstate.anchorTarget == null || !botstate.anchorTarget.IsValid
                            || botstate.anchorTarget.EntityHandle != attackTarget.EntityHandle)
                        {
                            botstate.anchorTarget = attackTarget;
                            botstate.OrderIssued = false;
                            botstate.LastOrderTime = -999f;
                        }
                        botstate.aimTarget = attackTarget;
                    }
                    else if (botstate.orderState == BotOrderState.PatrolLane)
                    {
                        var fallback = botstate.protectedTarget != null && botstate.protectedTarget.IsValid
                            && botstate.protectedTarget.Health > 0
                                ? botstate.protectedTarget
                                : FindFollowTarget(pawn);
                        if (botstate.anchorTarget == null || !botstate.anchorTarget.IsValid
                            || botstate.anchorTarget.EntityHandle != fallback?.EntityHandle)
                        {
                            botstate.anchorTarget = fallback;
                            botstate.OrderIssued = false;
                            botstate.LastOrderTime = -999f;
                        }
                        botstate.aimTarget = fallback;
                        botstate.threatTarget = null;
                        botstate.ThreatExpireTime = -999f;
                    }
                }

                if (botstate.mainState == BotMainState.Following
                    && (botstate.anchorTarget == null || !botstate.anchorTarget.IsValid || botstate.anchorTarget.Health <= 0))
                {
                    botstate.protectedTarget = FindFollowTarget(pawn);
                    botstate.anchorTarget = botstate.protectedTarget;
                    botstate.OrderIssued = false;
                    botstate.LastOrderTime = -999f;
                }

                if (botstate.mainState == BotMainState.Defending
                    && botstate.orderState == BotOrderState.Bodyguard
                    && now - botstate.LastGuardianAssignmentTime >= GuardianAssignmentRefreshInterval
                    && (botstate.anchorTarget == null || !botstate.anchorTarget.IsValid || botstate.anchorTarget.Health <= 0))
                {
                    botstate.LastGuardianAssignmentTime = now;
                    TryAssignNearestGuardian(
                        pawn,
                        botstate,
                        botstate.hasManualOrder,
                        botstate.assignedLane >= 0 ? botstate.assignedLane : null);
                }

                if (botstate.anchorTarget == null || !botstate.anchorTarget.IsValid) continue;

                bool hasActiveThreat = botstate.threatTarget != null
                    && botstate.threatTarget.IsValid
                    && botstate.threatTarget.Health > 0
                    && GlobalVars.CurTime < botstate.ThreatExpireTime;

                bool pushingLane = botstate.directorPushTrooper != null;
                bool shouldEngageThreat = hasActiveThreat && !pushingLane;
                if (botstate.mainState == BotMainState.Following && shouldEngageThreat)
                {
                    botstate.mainState = BotMainState.Attacking;
                    botstate.anchorTarget = botstate.threatTarget;
                    botstate.aimTarget = botstate.threatTarget;
                    botstate.OrderIssued = false;
                    botstate.LastOrderTime = -999f;
                }
                else if (botstate.mainState == BotMainState.Attacking && (!hasActiveThreat || pushingLane)
                    && botstate.orderState != BotOrderState.PatrolLane)
                {
                    botstate.mainState = BotMainState.Following;
                    botstate.anchorTarget = botstate.protectedTarget != null && botstate.protectedTarget.IsValid
                        ? botstate.protectedTarget
                        : FindFollowTarget(pawn);
                    botstate.aimTarget = botstate.anchorTarget;
                    botstate.threatTarget = null;
                    botstate.OrderIssued = false;
                    botstate.LastOrderTime = -999f;
                }

                // A bodyguard should be allowed to farm while its player is safe,
                // but drop farming immediately when a recorded threat is active.
                if (botstate.mainState == BotMainState.Farming && hasActiveThreat)
                {
                    botstate.mainState = BotMainState.Following;
                    botstate.anchorTarget = botstate.protectedTarget != null && botstate.protectedTarget.IsValid
                        ? botstate.protectedTarget
                        : FindFollowTarget(pawn);
                    botstate.aimTarget = botstate.threatTarget;
                    botstate.secondaryState = BotSecState.Shooting;
                    botstate.OrderIssued = false;
                    continue;
                }

                if (botstate.mainState == BotMainState.Following)
                {
                    if (botstate.anchorTarget == null || !botstate.anchorTarget.IsValid)
                    {
                        botstate.protectedTarget = FindFollowTarget(pawn);
                        botstate.anchorTarget = botstate.protectedTarget;
                        botstate.OrderIssued = false;
                    }

                    bool canFarm = !botstate.NurseHealingAssignment && !hasActiveThreat
                        && botstate.directorPushTrooper == null
                        && (botstate.orderState == BotOrderState.Free || botstate.orderState == BotOrderState.Bodyguard);
                    if (hasNearbyCrates && canFarm)
                    {
                        botstate.mainState = BotMainState.Farming;
                        botstate.anchorTarget = FindClosestCrate(pawn, botstate.cratesNearby);
                        botstate.aimTarget = botstate.anchorTarget;
                        botstate.OrderIssued = false;
                        botstate.secondaryState = BotSecState.Moving;
                        botstate.FarmingStartTime = GlobalVars.CurTime;
                        continue;
                    }

                    switch (botstate.orderState)
                    {
                        case BotOrderState.Bodyguard:
                            // Reset secondary states (keep moving if dist requires it)
                            botstate.secondaryState = BotSecState.None;

                            float distToAnchor = Vector3.Distance(pawn.Position, botstate.anchorTarget!.Position);
                            if (distToAnchor > FollowStopDistance)
                                botstate.secondaryState |= BotSecState.Moving;
                            else
                                botstate.secondaryState |= BotSecState.Idle;

                            if (hasActiveThreat) {
                                float distToEnemy = Vector3.Distance(pawn.Position, botstate.threatTarget!.Position);
                                bool shouldMelee = !IsEnemyTowerObjective(pawn, botstate.threatTarget)
                                    && GlobalVars.CurTime >= botstate.MeleeCD;

                                if (MeleeAttacksEnabled && shouldMelee) {
                                    if (distToEnemy <= 200f && TryChooseCombatMelee(botstate, distToEnemy, now, out var meleeState)) {
                                        botstate.secondaryState |= meleeState;
                                        botstate.secondaryState &= ~BotSecState.Moving;
                                        botstate.MeleeCD = GlobalVars.CurTime + 3f;
                                    }
                                    else botstate.secondaryState |= BotSecState.Shooting;

                                } else
                                    botstate.secondaryState |= BotSecState.Shooting;

                                botstate.aimTarget = botstate.threatTarget;
                            } else {
                                botstate.threatTarget = null;
                                botstate.aimTarget = botstate.anchorTarget;
                            }
                            break;
                        case BotOrderState.Free:
                        default:
                            Vector3 followGoal = botstate.directorPushGoal ?? botstate.anchorTarget!.Position;
                            float dist = Vector3.Distance(pawn.Position, followGoal);
                            botstate.secondaryState = dist <= FollowStopDistance ? BotSecState.Idle : BotSecState.Moving;
                            if (hasActiveThreat)
                            {
                                float distToEnemy = Vector3.Distance(pawn.Position, botstate.threatTarget!.Position);
                                if (botstate.directorPushTrooper == null && MeleeAttacksEnabled
                                    && !IsEnemyTowerObjective(pawn, botstate.threatTarget)
                                    && distToEnemy <= 200f && GlobalVars.CurTime >= botstate.MeleeCD
                                    && TryChooseCombatMelee(botstate, distToEnemy, now, out var meleeState))
                                {
                                    botstate.secondaryState = meleeState;
                                    botstate.MeleeCD = GlobalVars.CurTime + 3f;
                                }
                                else
                                {
                                    botstate.secondaryState |= BotSecState.Shooting;
                                }
                                botstate.aimTarget = botstate.threatTarget;
                            }
                            else
                            {
                                botstate.threatTarget = null;
                                botstate.aimTarget = botstate.anchorTarget;
                            }
                            break;
                    }

                    if (IsMeleeing(botstate.secondaryState))
                    {
                        // botstate.aimTarget = botstate.anchorTarget;
                        bool heavy = botstate.secondaryState.HasFlag( BotSecState.HeavyMeleeing );
                        float interval = heavy ? HeavyMeleeInterval : LightMeleeInterval;
                        float pressTime = heavy ? HeavyMeleePressTime : LightMeleePressTime;

                        if (now - botstate.LastMeleeTime >= interval)
                        {
                            botstate.MeleePressUntil = now + pressTime;
                            botstate.LastMeleeTime = now;
                        }
                    }
                }
                else if (botstate.mainState == BotMainState.Attacking)
                {
                    if (hasActiveThreat)
                    {
                        botstate.aimTarget = botstate.threatTarget;
                        bool attackingObjective = IsEnemyTowerObjective(pawn, botstate.threatTarget);
                        botstate.secondaryState = BotSecState.Shooting;
                        if (!attackingObjective || botstate.directorPushTrooper != null)
                            botstate.secondaryState |= BotSecState.Moving;

                        float distToEnemy = Vector3.Distance(pawn.Position, botstate.threatTarget!.Position);
                        if (botstate.directorPushTrooper == null
                            && !attackingObjective && MeleeAttacksEnabled
                            && distToEnemy <= 200f && now >= botstate.MeleeCD
                            && TryChooseCombatMelee(botstate, distToEnemy, now, out var meleeState))
                        {
                            botstate.secondaryState = meleeState;
                            botstate.MeleeCD = now + 3f;
                        }

                        if (IsMeleeing(botstate.secondaryState))
                        {
                            bool heavy = botstate.secondaryState.HasFlag(BotSecState.HeavyMeleeing);
                            float interval = heavy ? HeavyMeleeInterval : LightMeleeInterval;
                            float pressTime = heavy ? HeavyMeleePressTime : LightMeleePressTime;
                            if (now - botstate.LastMeleeTime >= interval)
                            {
                                botstate.MeleePressUntil = now + pressTime;
                                botstate.LastMeleeTime = now;
                            }
                        }
                    }
                    else
                    {
                        botstate.aimTarget = botstate.anchorTarget;
                        float distToFallback = Vector3.Distance(pawn.Position, botstate.anchorTarget!.Position);
                        botstate.secondaryState = distToFallback <= FollowStopDistance
                            ? BotSecState.Idle
                            : BotSecState.Moving;
                    }
                }
                else if (botstate.mainState == BotMainState.Farming)
                {
                    bool currentTargetGone = botstate.anchorTarget == null || !botstate.anchorTarget.IsValid || botstate.anchorTarget.Health <= 0;
                    bool timedOut = GlobalVars.CurTime - botstate.FarmingStartTime > 5.0f;

                    if (!hasNearbyCrates || currentTargetGone || timedOut || !MeleeAttacksEnabled)
                    {
                        botstate.mainState = BotMainState.Following;
                        botstate.secondaryState = BotSecState.Moving;
                        botstate.protectedTarget = FindFollowTarget(pawn);
                        botstate.anchorTarget = botstate.protectedTarget;
                        botstate.OrderIssued = false;
                        continue;
                    }

                    if (botstate.anchorTarget == null || !botstate.cratesNearby!.Contains(botstate.anchorTarget))
                    {
                        botstate.anchorTarget = FindClosestCrate(pawn, botstate.cratesNearby);
                        botstate.FarmingStartTime = GlobalVars.CurTime;
                    }

                    botstate.aimTarget = botstate.anchorTarget;

                    if (botstate.secondaryState == BotSecState.Idle)
                    {
                        float distIdle = Vector3.Distance(pawn.Position, botstate.anchorTarget.Position);
                        botstate.secondaryState = distIdle <= 100f ? MeleeStateFor(botstate.anchorTarget) : BotSecState.Moving;
                    }

                    if (botstate.secondaryState == BotSecState.Moving)
                    {
                        float distToCrate = Vector3.Distance(pawn.Position, botstate.anchorTarget.Position);
                        if (distToCrate <= 100f)
                        {
                            botstate.secondaryState = MeleeStateFor(botstate.anchorTarget);
                            botstate.aimTarget = botstate.anchorTarget;
                        }
                    }
                    else if (IsMeleeing(botstate.secondaryState))
                    {
                        float dist = Vector3.Distance(pawn.Position, botstate.anchorTarget.Position);
                        if (dist > 120f)
                        {
                            botstate.secondaryState = BotSecState.Moving;
                            continue;
                        }

                        botstate.aimTarget = botstate.anchorTarget;
                        botstate.secondaryState = MeleeStateFor(botstate.anchorTarget);
                        bool heavy = botstate.secondaryState == BotSecState.HeavyMeleeing;
                        float interval = heavy ? HeavyMeleeInterval : LightMeleeInterval;
                        float pressTime = heavy ? HeavyMeleePressTime : LightMeleePressTime;

                        if (now - botstate.LastMeleeTime >= interval)
                        {
                            botstate.MeleePressUntil = now + pressTime;
                            botstate.LastMeleeTime = now;
                        }
                    }
                }
                else if (botstate.mainState == BotMainState.Defending
                    && (botstate.orderState == BotOrderState.PatrolLane
                        || botstate.orderState == BotOrderState.Bodyguard))
                {
                    // Keep a destination until the bot has actually reached it.
                    // FalseRun alone is not enough: it can also mean the path stalled.
                    if (botstate.patrolGoal.HasValue
                        && Vector3.DistanceSquared(pawn.Position, botstate.patrolGoal.Value) <= 100f * 100f)
                    {
                        botstate.patrolGoal = null;
                        botstate.PatrolGoalStartedAt = -1f;
                        botstate.OrderIssued = false;
                        botstate.FalseRun = 0;
                    }

                    float goalTimeout = NavGoalTimeout;
                    if (botstate.patrolGoal.HasValue
                        && goalTimeout > 0f
                        && !botstate.enemyStrafeGoal.HasValue
                        && !IsMeleeing(botstate.secondaryState)
                        && botstate.PatrolGoalStartedAt >= 0f
                        && GlobalVars.CurTime - botstate.PatrolGoalStartedAt >= goalTimeout)
                    {
                        botstate.patrolGoal = null;
                        botstate.PatrolGoalStartedAt = -1f;
                        botstate.OrderIssued = false;
                        botstate.FalseRun = 0;
                    }

                    if (!botstate.patrolGoal.HasValue)
                        botstate.patrolGoal = GetRandomPatrolPosition(botstate.anchorTarget.Position, DefendAnchorRadius);

                    botstate.secondaryState = BotSecState.Moving;
                    if (hasActiveThreat)
                    {
                        float distToEnemy = Vector3.Distance(pawn.Position, botstate.threatTarget!.Position);
                        if (MeleeAttacksEnabled
                            && !IsEnemyTowerObjective(pawn, botstate.threatTarget)
                            && distToEnemy <= 200f && GlobalVars.CurTime >= botstate.MeleeCD
                            && TryChooseCombatMelee(botstate, distToEnemy, now, out var meleeState))
                        {
                            botstate.secondaryState = meleeState;
                            botstate.MeleeCD = GlobalVars.CurTime + 3f;
                        }
                        else
                        {
                            botstate.secondaryState |= BotSecState.Shooting;
                        }
                        botstate.aimTarget = botstate.threatTarget;
                    }
                    else
                    {
                        botstate.threatTarget = null;
                        botstate.aimTarget = botstate.anchorTarget;
                    }

                    if (IsMeleeing(botstate.secondaryState))
                    {
                        bool heavy = botstate.secondaryState.HasFlag(BotSecState.HeavyMeleeing);
                        float interval = heavy ? HeavyMeleeInterval : LightMeleeInterval;
                        float pressTime = heavy ? HeavyMeleePressTime : LightMeleePressTime;

                        if (now - botstate.LastMeleeTime >= interval)
                        {
                            botstate.MeleePressUntil = now + pressTime;
                            botstate.LastMeleeTime = now;
                        }
                    }
                }
                if (now < botstate.ParryPressUntil)
                    botstate.secondaryState |= BotSecState.Parrying;
                else
                    botstate.secondaryState &= ~BotSecState.Parrying;
                ApplyTowerDamageRetreat(pawn, botstate, now);
                UpdateEnemyStrafeGoal(pawn, botstate);
                UpdateDirectorPushStrafeGoal(pawn, botstate, now);
                UpdateNurseHealingStrafeGoal(pawn, botstate, now);

                // Update floating world text
                if (_showBotStateText && botstate.stateText != null && botstate.stateText.IsValid)
                {
                    string anchorInfo = GetEntityDisplayName(botstate.anchorTarget);
                    string targetInfo = GetEntityDisplayName(botstate.aimTarget);

                    botstate.stateText.SetMessage(
                        $"Main: {botstate.mainState}\n" +
                        $"Sec: {botstate.secondaryState}\n" +
                        $"Order: {botstate.orderState}\n" +
                        $"Anchor: {anchorInfo}\nTarget: {targetInfo}\n" +
                        $"Aiming: {botstate.isAimingAtTarget} LoS: {botstate.hasLineOfSight}"
                    );
                }
            }
        }

        public override void OnProcessUsercmds(ProcessUsercmdsEvent e)
        {
            var controller = e.Controller;
            if (controller == null) return;

            if (!controller.IsBot)
            {
                bool cosmetic1Pressed = UpdateCosmetic1State(controller.Slot, e.Usercmds);
                if (cosmetic1Pressed) ToggleRadialMenu(controller);
                return;
            }

            if (controller.Pawn == null) return;

            var bot = controller.GetHeroPawn();
            if (bot == null || !bot.IsValid) return;

            if (!_botStates.TryGetValue(controller.Pawn.EntityHandle, out var state) || state == null) return;

            var brain = bot.BotBrain;
            if (brain == null || state.anchorTarget == null || !state.anchorTarget.IsValid) return;

            Vector3? lookAt = GetLookAtPosition(state);
            var aimTarget = state.aimTarget;
            bool canTraceLineOfSight = (state.secondaryState.HasFlag(BotSecState.Shooting)
                || state.NurseHealingMode)
                && aimTarget != null && aimTarget.IsValid && lookAt.HasValue;
            if (!canTraceLineOfSight)
            {
                state.hasLineOfSight = false;
                state.LineOfSightTargetHandle = 0;
                state.LastLineOfSightTraceTime = -999f;
            }
            else if (state.LineOfSightTargetHandle != aimTarget!.EntityHandle
                || GlobalVars.CurTime - state.LastLineOfSightTraceTime >= LineOfSightCacheDuration)
            {
                state.hasLineOfSight = HasLineOfSight(bot, aimTarget!, lookAt!.Value);
                state.LineOfSightTargetHandle = aimTarget.EntityHandle;
                state.LastLineOfSightTraceTime = GlobalVars.CurTime;
            }
            if (!lookAt.HasValue) state.isAimingAtTarget = false;

            var targetPos = state.TowerRetreatUntil > GlobalVars.CurTime
                && state.TowerRetreatTarget != null && state.TowerRetreatTarget.IsValid
                    ? state.TowerRetreatTarget.Position
                : state.NurseHealingAssignment && state.NurseHealingStrafeGoal.HasValue
                    ? state.NurseHealingStrafeGoal.Value
                : state.enemyStrafeGoal.HasValue
                    ? state.enemyStrafeGoal.Value
                    : state.directorPushGoal.HasValue
                        ? state.directorPushGoal.Value
                    : state.mainState == BotMainState.Defending
                    && (state.orderState == BotOrderState.PatrolLane || state.orderState == BotOrderState.Bodyguard)
                    && state.patrolGoal.HasValue
                        ? state.patrolGoal.Value
                        : state.anchorTarget.Position;
            targetPos = ApplyEnemyTowerForwardLimit(bot, state, targetPos);
            var dist = Vector3.Distance(bot.Position, targetPos);

            if (state.secondaryState.HasFlag( BotSecState.Moving ) )
            {
                MoveToIfNeeded(bot, brain, state.anchorTarget, state, targetPos, dist);

                if (state.OrderIssued)
                {
                    foreach (var cmd in e.Usercmds)
                    {
                        var moved = brain.ApplyMovement(cmd, lookAt);
                        if (moved)
                        {
                            state.FalseRun = 0;
                            state.NoMoveReissues = 0;
                        }
                        else
                            state.FalseRun++;

                        if (lookAt.HasValue)
                            ForceAimAngles(cmd, bot, state, lookAt.Value);

                        ApplyInputs(cmd, state);
                    }
                }
            }
            else
            {
                if (lookAt.HasValue)
                    foreach (var cmd in e.Usercmds)
                        ForceAimAngles(cmd, bot, state, lookAt.Value);

                foreach (var cmd in e.Usercmds)
                    ApplyInputs(cmd, state);
            }
        }

        private bool UpdateCosmetic1State(int slot, List<CCitadelUserCmdPB> usercmds)
        {
            bool wasHeld = _cosmetic1HeldSlots.Contains(slot);
            bool pressed = false;
            ulong cosmetic1Mask = (ulong)InputButton.Cosmetic1;

            foreach (var cmd in usercmds)
            {
                ulong buttons = cmd.Base?.ButtonsPb?.Buttonstate1 ?? 0UL;
                bool isHeld = (buttons & cosmetic1Mask) != 0;
                if (isHeld && !wasHeld) pressed = true;
                wasHeld = isHeld;
            }

            if (wasHeld) _cosmetic1HeldSlots.Add(slot);
            else _cosmetic1HeldSlots.Remove(slot);

            return pressed;
        }

        private void ToggleRadialMenu(CCitadelPlayerController controller)
        {
            int slot = controller.Slot;
            if (_radialMenuOpenSlots.Contains(slot))
            {
                if (TryStartRadialMenuCooldown(slot)) CloseRadialMenu(controller);
                return;
            }

            if (!UI.HasClientBootstrap(slot) || !TryStartRadialMenuCooldown(slot)) return;

            var panel = UI.Panel(BotRadialPanelId);
            panel.BuildLayout(controller.Recipients, CreateBotRadialLayout());
            panel.RequestCursor(controller.Recipients);
            _radialMenuOpenSlots.Add(slot);
        }

        private bool TryStartRadialMenuCooldown(int slot)
        {
            float now = GlobalVars.CurTime;
            if (_radialMenuToggleTimes.TryGetValue(slot, out float lastToggle)
                && now - lastToggle < RadialMenuToggleCooldown)
                return false;

            _radialMenuToggleTimes[slot] = now;
            return true;
        }

        private void CloseRadialMenuFromUi(CCitadelPlayerController controller)
        {
            if (!_radialMenuOpenSlots.Contains(controller.Slot)) return;
            if (TryStartRadialMenuCooldown(controller.Slot)) CloseRadialMenu(controller);
        }

        private void CloseRadialMenu(CCitadelPlayerController controller)
        {
            if (!_radialMenuOpenSlots.Remove(controller.Slot)) return;
            UI.Panel(BotRadialPanelId).DestroyLayout(controller.Recipients);
        }

        private string OrderBotsToFollow(CCitadelPlayerController controller)
        {
            if (IgnorePlayers)
                return "Follow is unavailable while dw_deadbots_ignore_players is enabled.";

            var target = controller.GetHeroPawn();
            if (target == null || !target.IsValid || target.Health <= 0)
                return "Cannot issue Follow: your hero is not available.";

            int assigned = 0;
            foreach (var state in _botStates.Values)
            {
                AssignBotAnchor(state, target, BotOrderState.Free);
                state.hasManualOrder = true;
                assigned++;
            }

            return $"Follow order assigned to {assigned} bot(s).";
        }

        private string OrderBotsToAttackPriorityTarget(CCitadelPlayerController controller)
        {
            if (IgnorePlayers)
                return "Attack is unavailable while dw_deadbots_ignore_players is enabled.";

            var fallback = controller.GetHeroPawn();
            if (fallback == null || !fallback.IsValid || fallback.Health <= 0)
                return "Cannot issue Attack: your hero is not available for the fallback anchor.";

            int assigned = 0;
            foreach (var state in _botStates.Values)
            {
                var bot = CBaseEntity.FromHandle<CCitadelPlayerPawn>(state.botHandle);
                if (bot == null || !bot.IsValid || bot.Health <= 0) continue;

                var target = FindBestHostileTarget(bot);
                var anchor = target ?? fallback;
                AssignBotAnchor(state, anchor, BotOrderState.PatrolLane);
                state.mainState = BotMainState.Attacking;
                state.protectedTarget = fallback;
                state.hasManualOrder = true;
                state.aimTarget = anchor;

                if (target != null)
                {
                    int priority = _director.GetHostilePriority(target.EntityHandle)
                        ?? (target is CCitadelPlayerPawn ? 0 : int.MaxValue - 1);
                    SetThreatTarget(state, target, priority, GlobalVars.CurTime);
                }

                assigned++;
            }

            return $"Attack order assigned to {assigned} bot(s).";
        }

        private string OrderBotsToDefendNearestGuardians()
        {
            int assigned = 0;

            foreach (var state in _botStates.Values)
            {
                var bot = CBaseEntity.FromHandle<CCitadelPlayerPawn>(state.botHandle);
                if (bot == null || !bot.IsValid || bot.Health <= 0) continue;
                if (TryAssignNearestGuardian(bot, state, manualOrder: true)) assigned++;
            }

            return assigned > 0
                ? $"Defend order assigned to {assigned} bot(s)."
                : "No living friendly guardian was found; bot orders unchanged.";
        }

        private bool TryAssignNearestGuardian(
            CCitadelPlayerPawn bot,
            BotState state,
            bool manualOrder,
            int? lane = null)
        {
            BotDirector.GuardianLaneInfo? nearest = null;
            float nearestDistanceSquared = float.MaxValue;

            foreach (var guardian in _director.GetLivingGuardianLanesForTeam(bot.TeamNum))
            {
                if (lane.HasValue && guardian.Lane != lane.Value) continue;
                float distanceSquared = Vector3.DistanceSquared(bot.Position, guardian.Position);
                if (distanceSquared >= nearestDistanceSquared) continue;

                nearest = guardian;
                nearestDistanceSquared = distanceSquared;
            }

            if (nearest == null) return false;

            AssignBotAnchor(state, nearest.Entity, BotOrderState.Bodyguard);
            state.mainState = BotMainState.Defending;
            state.hasManualOrder = manualOrder;
            return true;
        }

        private void AssignDirectorOrders()
        {
            var ziplineNodes = GetZiplineNodes();
            var lanePushCandidates = new Dictionary<(int Team, int Lane, float Threshold), CNPC_Trooper[]>();
            foreach (var state in _botStates.Values)
            {
                if (state.hasManualOrder) continue;

                var bot = CBaseEntity.FromHandle<CCitadelPlayerPawn>(state.botHandle);
                if (bot == null || !bot.IsValid || bot.Health <= 0) continue;

                if (state.assignedLane < 0)
                {
                    Vector3 laneReferencePosition = bot.Position;
                    if (!IgnorePlayers)
                    {
                        CCitadelPlayerPawn? player = null;
                        float nearestPlayerDistanceSquared = float.MaxValue;
                        foreach (var controller in Players.GetAll())
                        {
                            if (controller.IsBot) continue;
                            var candidate = controller.GetHeroPawn();
                            if (candidate == null || !candidate.IsValid || candidate.Health <= 0) continue;
                            float distanceSquared = Vector3.DistanceSquared(bot.Position, candidate.Position);
                            if (distanceSquared >= nearestPlayerDistanceSquared) continue;
                            player = candidate;
                            nearestPlayerDistanceSquared = distanceSquared;
                        }
                        if (player != null) laneReferencePosition = player.Position;
                    }

                    // Assign a lane once from the nearest friendly guardian (or nearest
                    // human when players are enabled), then keep this lane for the match.
                    var laneReference = _director.FindNearestGuardian(bot.TeamNum, laneReferencePosition);
                    if (laneReference == null) continue;
                    state.assignedLane = laneReference.Lane;
                }

                var guardian = _director.FindPriorityGuardian(bot.TeamNum, state.assignedLane);
                if (guardian == null) continue;

                if (bot.HeroID == Heroes.Nurse && state.TowerRetreatUntil <= GlobalVars.CurTime)
                {
                    UpdateAbilityWorldContext(bot, state, GlobalVars.CurTime);
                    var patient = GetNurseHealingTarget(bot, state);
                    if (patient == null && state.NurseHealingMode && state.NurseHealingTargetHandle != 0)
                        patient = CBaseEntity.FromHandle<CCitadelPlayerPawn>(state.NurseHealingTargetHandle);
                    if (patient != null && patient.IsValid && patient.Health > 0)
                    {
                        bool changed = state.mainState != BotMainState.Following
                            || state.orderState != BotOrderState.Bodyguard
                            || state.anchorTarget?.EntityHandle != patient.EntityHandle;
                        state.NurseHealingAssignment = true;
                        state.NurseHealingTargetHandle = patient.EntityHandle;
                        state.hasDirectorAssignment = true;
                        state.directorAssignmentIgnoredPlayers = IgnorePlayers;
                        state.mainState = BotMainState.Following;
                        state.orderState = BotOrderState.Bodyguard;
                        state.protectedTarget = patient;
                        state.anchorTarget = patient;
                        state.aimTarget = patient;
                        state.threatTarget = null;
                        state.pendingThreatTarget = null;
                        state.ThreatPriority = int.MaxValue;
                        state.PendingThreatPriority = int.MaxValue;
                        state.ThreatExpireTime = -999f;
                        if (changed)
                        {
                            state.OrderIssued = false;
                            state.LastOrderTime = -999f;
                        }
                        ClearDirectorPushTarget(state);
                        continue;
                    }
                }

                int pushThreshold = GetLaneProgressAtNearestNode(
                    bot.TeamNum, state.assignedLane, guardian.Position, ziplineNodes);
                if (pushThreshold < 0)
                {
                    AssignBotToLaneDefense(state, guardian.Entity);
                    state.hasDirectorAssignment = true;
                    continue;
                }

                int laneProgress = _director.GetLaneProgress(bot.TeamNum, state.assignedLane);
                state.hasDirectorAssignment = true;
                state.directorAssignmentIgnoredPlayers = IgnorePlayers;
                float margin = Math.Clamp(LanePushMarginPercent, 0f, 100f);
                float retreatThreshold = pushThreshold - margin;
                bool shouldPush = state.directorIsPushingLane
                    ? retreatThreshold <= 0f
                        ? laneProgress > 0
                        : laneProgress >= retreatThreshold
                    : laneProgress > pushThreshold + margin;
                if (shouldPush)
                {
                    float candidateThreshold = state.directorIsPushingLane
                        ? retreatThreshold
                        : pushThreshold + margin;
                    var key = (bot.TeamNum, state.assignedLane, candidateThreshold);
                    if (!lanePushCandidates.TryGetValue(key, out var candidates))
                    {
                        candidates = GetLanePushCandidates(
                            bot.TeamNum, state.assignedLane, candidateThreshold, ziplineNodes);
                        lanePushCandidates[key] = candidates;
                    }
                    AssignBotToLanePush(bot, state, guardian.Entity, candidates);
                    continue;
                }

                AssignBotToLaneDefense(state, guardian.Entity);
            }
        }

        private void AssignBotToLaneDefense(BotState state, CBaseEntity guardian)
        {
            var bot = CBaseEntity.FromHandle<CCitadelPlayerPawn>(state.botHandle);
            var botPosition = bot != null && bot.IsValid ? bot.Position : guardian.Position;
            bool noFriendlyWaveNearby = !Entities.ByClass<CNPC_Trooper>().Any(trooper =>
                trooper.IsValid && !trooper.IsDormant && trooper.Health > 0
                && trooper.TeamNum == (guardian.TeamNum)
                && trooper.Lane == state.assignedLane
                && Vector3.DistanceSquared(trooper.Position, botPosition) <= 1200f * 1200f);
            bool retreatingToLaneTower = noFriendlyWaveNearby
                && Vector3.DistanceSquared(botPosition, guardian.Position) > DefendAnchorRadius * DefendAnchorRadius;
            var desiredMainState = retreatingToLaneTower ? BotMainState.Retreating : BotMainState.Defending;
            bool changed = state.mainState != desiredMainState
                || state.orderState != BotOrderState.Bodyguard
                || state.anchorTarget == null || !state.anchorTarget.IsValid
                || state.anchorTarget.EntityHandle != guardian.EntityHandle;
            if (changed)
            {
                int lane = state.assignedLane;
                AssignBotAnchor(state, guardian, BotOrderState.Bodyguard);
                state.assignedLane = lane;
                state.mainState = desiredMainState;
            }

            if (state.mainState == desiredMainState)
                state.secondaryState = desiredMainState == BotMainState.Retreating
                    || Vector3.DistanceSquared(botPosition, guardian.Position) > FollowStopDistance * FollowStopDistance
                    ? BotSecState.Moving
                    : BotSecState.Idle;

            state.protectedTarget = guardian;
            ClearDirectorPushTarget(state);
        }

        private void AssignBotToLanePush(
            CCitadelPlayerPawn bot,
            BotState state,
            CBaseEntity guardian,
            CNPC_Trooper[] candidates)
        {
            if (state.TowerRetreatUntil > GlobalVars.CurTime)
            {
                if (candidates.Length == 0)
                {
                    state.protectedTarget = guardian;
                    return;
                }

                state.TowerRetreatUntil = -999f;
                state.TowerRetreatTarget = null;
                state.PreserveCombatDuringRetreat = false;
                state.HasMainStateBeforeRetreat = false;
            }
            state.directorIsPushingLane = true;

            var currentPushTrooper = state.directorPushTrooper;
            bool validCurrentTarget = currentPushTrooper is CNPC_Trooper currentTrooper
                && currentTrooper.IsValid && !currentTrooper.IsDormant && currentTrooper.Health > 0
                && currentTrooper.TeamNum == bot.TeamNum && currentTrooper.Lane == state.assignedLane;
            bool targetExpired = !validCurrentTarget
                || GlobalVars.CurTime >= state.DirectorPushTargetUntil;

            if (targetExpired)
            {
                if (candidates.Length == 0)
                {
                    AssignBotToLaneDefense(state, guardian);
                    return;
                }

                state.directorPushTrooper = candidates[Random.Shared.Next(candidates.Length)];
                float minimumDuration = MathF.Max(0f, FriendlyStrafeMinDuration);
                float maximumDuration = MathF.Max(minimumDuration, FriendlyStrafeMaxDuration);
                float duration = minimumDuration
                    + Random.Shared.NextSingle() * (maximumDuration - minimumDuration);
                state.DirectorPushTargetUntil = GlobalVars.CurTime + duration;
                state.directorPushGoal = null;
                state.DirectorPushGoalStartedAt = -1f;
                state.directorPushStrafeDirection = Random.Shared.Next(0, 2) == 0 ? -1 : 1;
                state.OrderIssued = false;
                state.LastOrderTime = -999f;
            }

            bool changed = state.mainState != BotMainState.Following
                || state.orderState != BotOrderState.Free
                || state.anchorTarget == null || !state.anchorTarget.IsValid
                || state.anchorTarget.EntityHandle != state.directorPushTrooper!.EntityHandle;
            if (changed)
            {
                state.mainState = BotMainState.Following;
                state.orderState = BotOrderState.Free;
                state.anchorTarget = state.directorPushTrooper;
                state.OrderIssued = false;
                state.LastOrderTime = -999f;
            }

            state.protectedTarget = guardian;
            state.aimTarget = state.threatTarget != null && state.threatTarget.IsValid
                ? state.threatTarget
                : state.directorPushTrooper;
        }

        private static void ClearDirectorPushTarget(BotState state)
        {
            state.directorPushTrooper = null;
            state.directorIsPushingLane = false;
            state.DirectorPushTargetUntil = -1f;
            state.directorPushGoal = null;
            state.DirectorPushGoalStartedAt = -1f;
        }

        private void BeginRetreat(
            CCitadelPlayerPawn bot,
            BotState state,
            string reason,
            string? chatMessage = null,
            bool preserveCombat = false)
        {
            bool keepLaneDefenseDestination = preserveCombat && state.hasDirectorAssignment
                && state.assignedLane >= 0
                && state.orderState == BotOrderState.Bodyguard
                && state.directorPushTrooper == null
                && state.anchorTarget != null && state.anchorTarget.IsValid
                && state.anchorTarget.TeamNum == bot.TeamNum;
            var friendlyTower = keepLaneDefenseDestination
                ? _director.FindPriorityGuardian(bot.TeamNum, state.assignedLane)
                : _director.FindNearestGuardian(bot.TeamNum, bot.Position);
            if (friendlyTower == null) return;

            bool alreadyRetreating = state.TowerRetreatUntil > GlobalVars.CurTime;
            float duration = TowerDamageRetreatMinDuration
                + Random.Shared.NextSingle() * (TowerDamageRetreatMaxDuration - TowerDamageRetreatMinDuration);
            state.TowerRetreatUntil = GlobalVars.CurTime + duration;
            state.TowerRetreatTarget = friendlyTower.Entity;
            state.PreserveCombatDuringRetreat = preserveCombat;
            state.MainStateBeforeRetreat = state.mainState;
            state.HasMainStateBeforeRetreat = true;
            state.mainState = BotMainState.Retreating;

            if (preserveCombat)
            {
                state.secondaryState |= BotSecState.Moving;
            }
            else
            {
            state.mainState = BotMainState.Retreating;
            state.orderState = BotOrderState.Bodyguard;
            state.anchorTarget = friendlyTower.Entity;
            state.protectedTarget = friendlyTower.Entity;
            state.aimTarget = friendlyTower.Entity;
            state.threatTarget = null;
            state.pendingThreatTarget = null;
            state.ThreatPriority = int.MaxValue;
            state.PendingThreatPriority = int.MaxValue;
            state.ThreatExpireTime = -999f;
            state.TargetSwapCooldownRemaining = 0f;
            state.patrolGoal = null;
            state.PatrolGoalStartedAt = -1f;
            state.enemyStrafeGoal = null;
            state.strafeTargetHandle = 0;
            state.MeleePressUntil = -999f;
            ClearDirectorPushTarget(state);
            state.OrderIssued = false;
            state.LastOrderTime = -999f;
            state.FalseRun = 0;
            }

            if (!alreadyRetreating)
            {
                SendChatMessageAsPlayer(bot, chatMessage ?? $"I'm retreating: {reason}.");
                string botName = bot.Controller?.PlayerName ?? $"bot {bot.EntityHandle}";
                Log($"{botName} began retreating toward {GetEntityDisplayName(friendlyTower.Entity)}: {reason}");
            }
        }

        private static void SendChatMessageAsPlayer(CCitadelPlayerPawn bot, string text)
        {
            var controller = bot.Controller;
            if (controller == null) return;

            var message = new CCitadelUserMsg_ChatMsg
            {
                PlayerSlot = controller.Slot,
                Text = text,
                AllChat = true
            };
            NetMessages.Send(message, RecipientFilter.All);
        }

        private void RecordBotDamage(CCitadelPlayerPawn bot, BotState state, float damage)
        {
            float thresholdPercent = RetreatDamagePercent;
            float interval = RetreatDamageInterval;
            int maxHealth = bot.GetMaxHealth();
            if (thresholdPercent <= 0f || interval <= 0f)
            {
                state.RecentDamage.Clear();
                return;
            }
            if (maxHealth <= 0 || damage <= 0f)
                return;

            float now = GlobalVars.CurTime;
            float oldestAllowedTime = now - interval;
            while (state.RecentDamage.Count > 0 && state.RecentDamage.Peek().Time < oldestAllowedTime)
                state.RecentDamage.Dequeue();

            state.RecentDamage.Enqueue((now, damage));
            float recentDamage = state.RecentDamage.Sum(hit => hit.Damage);
            float recentDamagePercent = recentDamage / maxHealth * 100f;
            if (recentDamagePercent < thresholdPercent) return;

            state.RecentDamage.Clear();
            BeginRetreat(bot, state,
                $"{recentDamagePercent:F1}% damage in {interval:F1}s (threshold {thresholdPercent:F1}%)",
                preserveCombat: true);
        }

        private void ApplyTowerDamageRetreat(CCitadelPlayerPawn bot, BotState state, float now)
        {
            if (state.TowerRetreatUntil <= now)
            {
                state.TowerRetreatUntil = -999f;
                state.TowerRetreatTarget = null;
                state.PreserveCombatDuringRetreat = false;
                if (state.HasMainStateBeforeRetreat)
                {
                    state.mainState = state.MainStateBeforeRetreat;
                    state.HasMainStateBeforeRetreat = false;
                }
                return;
            }

            if (state.TowerRetreatTarget == null || !state.TowerRetreatTarget.IsValid
                || state.TowerRetreatTarget.Health <= 0)
            {
                state.TowerRetreatTarget = _director.FindNearestGuardian(bot.TeamNum, bot.Position)?.Entity;
                if (state.TowerRetreatTarget == null) return;
                state.anchorTarget = state.TowerRetreatTarget;
                state.protectedTarget = state.TowerRetreatTarget;
                state.OrderIssued = false;
                state.LastOrderTime = -999f;
            }

            if (state.PreserveCombatDuringRetreat)
            {
                state.secondaryState |= BotSecState.Moving;
                return;
            }

            state.mainState = BotMainState.Retreating;
            state.orderState = BotOrderState.Bodyguard;
            state.anchorTarget = state.TowerRetreatTarget;
            state.protectedTarget = state.TowerRetreatTarget;
            state.aimTarget = state.TowerRetreatTarget;
            state.threatTarget = null;
            state.pendingThreatTarget = null;
            state.ThreatPriority = int.MaxValue;
            state.PendingThreatPriority = int.MaxValue;
            state.ThreatExpireTime = -999f;
            state.patrolGoal = null;
            state.PatrolGoalStartedAt = -1f;
            state.enemyStrafeGoal = null;
            state.strafeTargetHandle = 0;
            state.MeleePressUntil = -999f;
            state.secondaryState = Vector3.DistanceSquared(bot.Position, state.TowerRetreatTarget.Position)
                > FollowStopDistance * FollowStopDistance
                    ? BotSecState.Moving
                    : BotSecState.Idle;
        }

        private static void AssignBotAnchor(BotState state, CBaseEntity target, BotOrderState order)
        {
            state.mainState = BotMainState.Following;
            state.orderState = order;
            state.protectedTarget = target;
            state.anchorTarget = target;
            state.assignedLane = -1;
            state.patrolGoal = null;
            state.PatrolGoalStartedAt = -1f;
            state.enemyStrafeGoal = null;
            state.enemyStrafeAnchorOffset = Vector3.Zero;
            state.enemyStrafeOrbitOffset = Vector3.Zero;
            state.EnemyStrafeSpotExpiresAt = -1f;
            state.strafeTargetHandle = 0;
            state.EnemyStrafeGoalStartedAt = -1f;
            ClearDirectorPushTarget(state);
            state.HasSmoothedAimAngles = false;
            state.LastAimUpdateTime = -999f;
            state.AimTargetHandle = 0;
            state.AimPartTargetHandle = 0;
            state.NextAimPartRollTime = -1f;
            state.AimAtHead = false;
            state.isAimingAtTarget = false;
            state.hasLineOfSight = false;
            state.aimTarget = target;
            state.threatTarget = null;
            state.pendingThreatTarget = null;
            state.ThreatPriority = int.MaxValue;
            state.PendingThreatPriority = int.MaxValue;
            state.TargetSwapCooldownRemaining = 0f;
            state.LastTargetSwapUpdateTime = -1f;
            state.ThreatExpireTime = -999f;
            state.LastHostileSelectionTime = -999f;
            state.secondaryState = BotSecState.Moving;
            state.OrderIssued = false;
            state.LastOrderTime = -999f;
            state.FalseRun = 0;
            state.MeleePressUntil = -999f;
            state.LastMeleeTime = -999f;
            state.MeleeCD = -999f;
        }

        private static UINode CreateBotRadialLayout()
        {
            const string buttonBg = "#25332F";
            const string buttonHover = "#3A5A4D";
            const string buttonText = "#F4F1E8";

            return UI.Vertical()
                .WithStyle("horizontal-align", "center")
                .WithStyle("vertical-align", "center")
                .WithStyle("padding", "18px")
                .WithStyle("background-color", "#101915EE")
                .Add(
                    UI.Label("title", "BOT TEST MENU")
                        .WithStyle("horizontal-align", "center")
                        .WithStyle("font-size", "22px")
                        .WithStyle("color", "#B9E7CF"),
                    UI.Horizontal()
                        .WithStyle("horizontal-align", "center")
                        .Add(UI.Button("follow", "FOLLOW").OnClick("select", "Follow")
                            .WithStyle("width", "120px").WithStyle("height", "48px")
                            .WithStyle("background-color", buttonBg).WithHoverStyle("background-color", buttonHover)
                            .WithTextStyle("color", buttonText)),
                    UI.Horizontal()
                        .WithStyle("horizontal-align", "center")
                        .Add(
                            UI.Button("defend", "DEFEND").OnClick("select", "Defend")
                                .WithStyle("width", "120px").WithStyle("height", "48px")
                                .WithStyle("background-color", buttonBg).WithHoverStyle("background-color", buttonHover)
                                .WithTextStyle("color", buttonText),
                            UI.Label("center", "BOT\nORDERS")
                                .WithStyle("width", "110px").WithStyle("horizontal-align", "center")
                                .WithStyle("vertical-align", "center").WithStyle("color", "#F4F1E8"),
                            UI.Button("attack", "ATTACK").OnClick("select", "Attack")
                                .WithStyle("width", "120px").WithStyle("height", "48px")
                                .WithStyle("background-color", buttonBg).WithHoverStyle("background-color", buttonHover)
                                .WithTextStyle("color", buttonText)),
                    UI.Horizontal()
                        .WithStyle("horizontal-align", "center")
                        .Add(UI.Button("regroup", "REGROUP").OnClick("select", "Regroup")
                            .WithStyle("width", "120px").WithStyle("height", "48px")
                            .WithStyle("background-color", buttonBg).WithHoverStyle("background-color", buttonHover)
                            .WithTextStyle("color", buttonText)),
                    UI.Label("selection", "Prototype: selecting an option does not issue an order.")
                        .WithStyle("horizontal-align", "center").WithStyle("color", "#D1D8D3"),
                    UI.Horizontal()
                        .WithStyle("horizontal-align", "center")
                        .Add(UI.Button("close", "CLOSE").OnClick("close")
                            .WithStyle("width", "120px").WithStyle("height", "40px")
                            .WithStyle("background-color", "#543638").WithHoverStyle("background-color", "#79464A")
                            .WithTextStyle("color", buttonText)));
        }

        private void ApplyInputs(CCitadelUserCmdPB cmd, BotState state)
        {
            // Complete a scheduled tap/hold even if the bot state changes on the
            // next game frame (the bodyguard cooldown can switch it back to shooting).
            if (!MeleeAttacksEnabled) state.MeleePressUntil = -999f;

            if (!state.NurseHealingMode && MeleeAttacksEnabled && GlobalVars.CurTime < state.MeleePressUntil)
            {
                var baseCmd = cmd.Base ??= new CBaseUserCmdPB();
                var buttons = baseCmd.ButtonsPb ??= new CInButtonStatePB();
                buttons.Buttonstate1 |= (ulong)InputButton.Weapon1;
            }
            else if (state.NurseHealingMode && state.mainState != BotMainState.Retreating
                && !(GlobalVars.CurTime < state.AbilityPressUntil
                    && state.PendingAbilityName != null
                    && !string.Equals(state.PendingAbilityName, "ability_nurse_healing_needles", StringComparison.OrdinalIgnoreCase))
                && state.hasLineOfSight)
            {
                var baseCmd = cmd.Base ??= new CBaseUserCmdPB();
                var buttons = baseCmd.ButtonsPb ??= new CInButtonStatePB();
                buttons.Buttonstate1 |= (ulong)InputButton.Attack;
            }
            else if (!state.NurseHealingMode && state.secondaryState.HasFlag(BotSecState.Shooting)
                && state.hasLineOfSight)
            {
                var baseCmd = cmd.Base ??= new CBaseUserCmdPB();
                var buttons = baseCmd.ButtonsPb ??= new CInButtonStatePB();
                buttons.Buttonstate1 |= (ulong)InputButton.Attack;
            }

            if (GlobalVars.CurTime < state.ParryPressUntil)
            {
                var baseCmd = cmd.Base ??= new CBaseUserCmdPB();
                var buttons = baseCmd.ButtonsPb ??= new CInButtonStatePB();
                buttons.Buttonstate1 |= (ulong)InputButton.AbilityHeld;
                state.secondaryState |= BotSecState.Parrying;
            }
            else
            {
                state.secondaryState &= ~BotSecState.Parrying;
            }

            if (GlobalVars.CurTime < state.AbilityPressUntil
                && state.PendingAbilityButton != InputButton.None)
            {
                var baseCmd = cmd.Base ??= new CBaseUserCmdPB();
                var buttons = baseCmd.ButtonsPb ??= new CInButtonStatePB();
                buttons.Buttonstate1 |= (ulong)state.PendingAbilityButton;
            }

        }

        public override void OnClientDisconnect(ClientDisconnectedEvent args)
        {
            _cosmetic1HeldSlots.Remove(args.Slot);
            _radialMenuOpenSlots.Remove(args.Slot);
            _radialMenuToggleTimes.Remove(args.Slot);
            _meleeButtonHeldSince.Remove(args.Slot);
        }

        public override void OnAbilityAttempt(AbilityAttemptEvent args)
        {
            var attacker = args.Controller?.GetHeroPawn();
            if (attacker == null || !attacker.IsValid)
            {
                _meleeButtonHeldSince.Remove(args.PlayerSlot);
                return;
            }

            if (!args.IsHeld(InputButton.Weapon1))
            {
                _meleeButtonHeldSince.Remove(args.PlayerSlot);
                return;
            }

            float now = GlobalVars.CurTime;
            if (!_meleeButtonHeldSince.TryGetValue(args.PlayerSlot, out float heldSince))
            {
                _meleeButtonHeldSince[args.PlayerSlot] = now;
                return;
            }

            // A short press resolves as light melee. Sustained Weapon1 input is
            // the observable charge signal before player_used_ability fires.
            if (now - heldSince < HeavyMeleeHoldDetectionTime)
                return;

            foreach (var state in _botStates.Values)
            {
                var bot = CBaseEntity.FromHandle<CCitadelPlayerPawn>(state.botHandle);
                if (bot == null || !bot.IsValid || bot.TeamNum == attacker.TeamNum
                    || now < state.NextParryAttemptTime
                    || !IsEnemyVisibleForParry(bot, attacker))
                    continue;

                state.NextParryAttemptTime = now + 1f;
                if (Random.Shared.NextSingle() * 100f >= Math.Clamp(ParryChancePercent, 0f, 100f))
                    continue;

                SendChatMessageAsPlayer(bot, $"I'm attempting to parry {attacker.Name}!");
                state.ParryPressUntil = now + 0.1f;
                state.secondaryState |= BotSecState.Parrying;
            }
        }

        // --------------------------------| HOOKS & EVENTS |-------------------------------- //
        public override HookResult OnTakeDamage(TakeDamageEvent ev)
        {
            var victim = ev.Entity;
            var attacker = ev.Info.Attacker;

            if (victim == null || !victim.IsValid)
                return HookResult.Continue;

            if (DebugBossBuddha
                && (victim.DesignerName is "npc_trooper_boss"
                    or "npc_barrack_boss"
                    or "npc_boss_tier2"))
                return HookResult.Stop;

            if (DebugBuddha)
            {
                bool isTrackedBot = _botStates.ContainsKey(victim.EntityHandle);
                var botPawn = victim.As<CCitadelPlayerPawn>();
                bool isBotPawn = botPawn != null
                    && botPawn.Controller is { } controller
                    && (controller.IsBot || controller.PlayerSteamId == 0);

                if (isTrackedBot || isBotPawn)
                    return HookResult.Stop;
            }

            var damagedBot = victim.As<CCitadelPlayerPawn>();
            if ( damagedBot != null
                && _botStates.TryGetValue(victim.EntityHandle, out var damagedBotState))
            {
                /*
                float damageDebugNow = GlobalVars.CurTime;
                if (damageDebugNow - damagedBotState.LastDamageDebugChatTime >= 1f)
                {
                    SendChatMessageAsPlayer(damagedBot, $"Damage debug: attacker={DescribeDamageSource(attacker)}");
                    SendChatMessageAsPlayer(
                        damagedBot,
                        $"Damage debug: attacker={DescribeDamageSource(attacker)}; " +
                        $"inflictor={DescribeDamageSource(ev.Info.Inflictor)}; " +
                        $"ability={DescribeDamageSource(ev.Info.Ability)}; " +
                        $"originator={DescribeDamageSource(ev.Info.Originator)}; " +
                        $"damage={ev.Info.Damage:F1}.");
                    damagedBotState.LastDamageDebugChatTime = damageDebugNow;
                }*/

                var objectiveSource = new[]
                    {
                        attacker,
                        ev.Info.Inflictor,
                        ev.Info.Ability,
                        ev.Info.Originator
                    }
                    .FirstOrDefault(source => IsEnemyTowerObjective(damagedBot, source));
                if (objectiveSource != null)
                {
                    string objectiveName = GetEntityDisplayName(objectiveSource);
                    BeginRetreat(
                        damagedBot,
                        damagedBotState,
                        $"enemy objective damage ({objectiveName})",
                        $"Enemy objective {objectiveName} hit me. Retreating!");
                }

                RecordBotDamage(damagedBot, damagedBotState, ev.Info.Damage);
            }

            if (attacker == null || !attacker.IsValid)
                return HookResult.Continue;
            if (IsIgnoredHeroTarget(attacker)) return HookResult.Continue;

            var defendedBot = victim.As<CCitadelPlayerPawn>();
            var attackerHero = attacker.As<CCitadelPlayerPawn>();
            foreach (var state in _botStates.Values)
            {
                if (defendedBot != null
                    && state.botHandle == victim.EntityHandle
                    && state.TowerRetreatUntil <= GlobalVars.CurTime
                    && attacker.TeamNum != victim.TeamNum
                    && (attacker.TeamNum == 2 || attacker.TeamNum == 3))
                {
                    if (attackerHero is { } hero
                        && IsDefendingTower(state)
                        && !ShouldDefenderEngageHero(defendedBot, state, hero))
                    {
                        var currentHero = state.threatTarget?.As<CCitadelPlayerPawn>();
                        if (currentHero != null
                            && !ShouldDefenderEngageHero(defendedBot, state, currentHero))
                        {
                            state.threatTarget = null;
                            state.ThreatPriority = int.MaxValue;
                            state.ThreatExpireTime = -999f;
                            var pendingHero = state.pendingThreatTarget?.As<CCitadelPlayerPawn>();
                            if (pendingHero != null
                                && !ShouldDefenderEngageHero(defendedBot, state, pendingHero))
                            {
                                state.pendingThreatTarget = null;
                                state.PendingThreatPriority = int.MaxValue;
                            }
                        }
                    }
                    else
                    {
                        int priority = _director.GetHostilePriority(attacker.EntityHandle)
                            ?? (attackerHero != null ? 0 : int.MaxValue - 1);
                        SetThreatTarget(state, attacker, priority, GlobalVars.CurTime, 5.0f);
                    }
                }

                bool isGuarding = (state.mainState == BotMainState.Following || state.mainState == BotMainState.Farming
                    || state.mainState == BotMainState.Defending)
                    && state.orderState == BotOrderState.Bodyguard;
                bool isPatrollingGuardian = state.mainState == BotMainState.Defending
                    && state.orderState == BotOrderState.PatrolLane;
                if (isGuarding || isPatrollingGuardian)
                {
                    if (attacker.TeamNum != victim.TeamNum
                        && (attacker.TeamNum == 2 || attacker.TeamNum == 3)
                        && state.protectedTarget != null && state.protectedTarget.IsValid
                        && state.protectedTarget.EntityHandle == victim.EntityHandle)
                    {
                        if (attacker.EntityHandle == state.botHandle || attacker.EntityHandle == victim.EntityHandle)
                            continue;

                        if (attackerHero is { } hero && IsDefendingTower(state))
                        {
                            var defendingBot = CBaseEntity.FromHandle<CCitadelPlayerPawn>(state.botHandle);
                            if (defendingBot != null && defendingBot.IsValid
                                && !ShouldDefenderEngageHero(defendingBot, state, hero))
                                continue;
                        }

                        int priority = _director.GetHostilePriority(attacker.EntityHandle)
                            ?? (attackerHero != null ? 0 : int.MaxValue - 1);
                        SetThreatTarget(state, attacker, priority, GlobalVars.CurTime, 5.0f);
                    }
                }
            }

            return HookResult.Continue;
        }

        [GameEventHandler("player_used_ability")]
        public HookResult OnPlayerUsedAbility(PlayerUsedAbilityEvent args)
        {
            /*
            var pawn = args.Player?.As<CCitadelPlayerPawn>();
            if (pawn != null)
            {
                string annotation = string.IsNullOrWhiteSpace(args.Annotation)
                    ? "no annotation"
                    : $"annotation: {args.Annotation}";

                Console.WriteLine($"{pawn.Controller?.PlayerName} used {args.Abilityname}");

                Chat.PrintToChatAll(
                    $"{pawn.Controller?.PlayerName} used {args.Abilityname} ({annotation}).");

                Console.WriteLine($"{pawn.Controller?.PlayerName} used {args.Abilityname}");
            }

            
            if (!string.Equals(args.Annotation, "heavy_melee", StringComparison.OrdinalIgnoreCase)
                && !string.Equals(args.Annotation, "hold_melee", StringComparison.OrdinalIgnoreCase))
                return HookResult.Continue;

            if (args.Player is not CCitadelPlayerPawn attacker || !attacker.IsValid)
                return HookResult.Continue;

            float now = GlobalVars.CurTime;
            foreach (var state in _botStates.Values)
            {
                var bot = CBaseEntity.FromHandle<CCitadelPlayerPawn>(state.botHandle);
                if (bot == null || !bot.IsValid || bot.TeamNum == attacker.TeamNum
                    || now < state.NextParryAttemptTime
                    || !IsEnemyVisibleForParry(bot, attacker))
                    continue;

                state.NextParryAttemptTime = now + 1f;
                if (Random.Shared.NextSingle() * 100f >= Math.Clamp(ParryChancePercent, 0f, 100f))
                    continue;

                // Parry is Innate 3. Invoke its ability slot directly rather than
                // sending a generic secondary-attack input.
                SendChatMessageAsPlayer(bot, $"I'm attempting to parry {attacker.Name}!");
                int result = bot.ExecuteAbilityBySlot(EAbilitySlot.Innate3);
                if (result != 0)
                    Log($"Parry ability failed for {bot.Name} against {attacker.Name}: result {result}");
            }
            */

            return HookResult.Continue;
        }

        [GameEventHandler("player_hero_changed")]
        public HookResult OnPlayerHeroChanged(PlayerHeroChangedEvent args)
        {
            var pawn = args.Userid?.As<CCitadelPlayerPawn>();
            if (pawn?.Controller?.PlayerSteamId == 0)
            {
                if (_botStates.TryGetValue(pawn.EntityHandle, out var oldState))
                    CleanupBotState(oldState, "hero event fired again");

                var state = new BotState { botHandle = pawn.EntityHandle };
                _botStates[pawn.EntityHandle] = state;

                if (_showBotStateText) CreateBotStateText(pawn, state);

                StartDirectorScanning();
                AssignDirectorOrders();
            }

            return HookResult.Continue;
        }

        [GameEventHandler("player_death")]
        public HookResult OnPlayerDeath(PlayerDeathEvent args)
        {
            if (!DebugInstantSpawn) return HookResult.Continue;

            var controller = args.UseridController;
            var deadPawn = args.UseridPawn?.As<CCitadelPlayerPawn>();
            if (controller?.IsBot == true)
            {
                // Let the game finish processing player_death before forcing the respawn.
                Timer.Once(0.1.Seconds(), () =>
                {
                    if (!DebugInstantSpawn || controller.IsValid != true || !controller.IsBot) return;

                    var pawn = controller.Pawn;
                    if (pawn == null || !pawn.IsValid) pawn = deadPawn;
                    if (pawn != null && pawn.IsValid)
                        pawn.ForceRespawn();
                });
            }

            return HookResult.Continue;
        }

        [GameEventHandler("player_respawned")]
        public HookResult OnPlayerRespawned(PlayerRespawnedEvent args)
        {
            var pawn = args.Userid?.As<CCitadelPlayerPawn>();
            if (pawn?.Controller?.IsBot != true) return HookResult.Continue;

            if (!_botStates.ContainsKey(pawn.EntityHandle))
            {
                var state = new BotState { botHandle = pawn.EntityHandle };
                _botStates[pawn.EntityHandle] = state;
                if (_showBotStateText) CreateBotStateText(pawn, state);
            }

            StartDirectorScanning();
            _director.ScanGuardians();
            AssignDirectorOrders();

            return HookResult.Continue;
        }

        // --------------------------------| CUSTOM FUNCTIONS |-------------------------------- //

        private CBaseEntity? FindBestHostileTarget(
            CCitadelPlayerPawn bot,
            int? lane = null,
            bool prioritizeTroopersOverHeroes = false)
        {
            float scanRadiusSquared = HostileScanRadius * HostileScanRadius;
            float veryCloseSquared = VeryCloseTargetDistance * VeryCloseTargetDistance;
            int maxHealth = bot.GetMaxHealth();
            bool lowHealth = maxHealth > 0
                && bot.Health * 100f / maxHealth <= DefenderLowHealthPercent;
            int bestPriority = int.MaxValue;
            CBaseEntity? nearestVeryClose = null;
            float nearestVeryCloseSquared = veryCloseSquared;
            CBaseEntity? lowestHealth = null;
            int lowestHealthValue = int.MaxValue;
            float lowestHealthDistanceSquared = float.MaxValue;

            foreach (var hostile in _director.Hostiles)
            {
                var entity = hostile.Entity;
                if (!entity.IsValid || entity.Health <= 0 || entity.TeamNum == bot.TeamNum) continue;
                if (IsIgnoredHeroTarget(entity)) continue;
                if (lane.HasValue && hostile.Lane >= 0 && hostile.Lane != lane.Value) continue;

                float distanceSquared = Vector3.DistanceSquared(bot.Position, entity.Position);
                if (distanceSquared > scanRadiusSquared) continue;

                int priority = hostile.Priority;
                if (prioritizeTroopersOverHeroes && entity is CCitadelPlayerPawn
                    && !lowHealth && distanceSquared > veryCloseSquared)
                    continue;
                if (priority > bestPriority) continue;

                if (priority < bestPriority)
                {
                    bestPriority = priority;
                    nearestVeryClose = null;
                    nearestVeryCloseSquared = veryCloseSquared;
                    lowestHealth = null;
                    lowestHealthValue = int.MaxValue;
                    lowestHealthDistanceSquared = float.MaxValue;
                }

                if (distanceSquared <= veryCloseSquared && distanceSquared < nearestVeryCloseSquared)
                {
                    nearestVeryClose = entity;
                    nearestVeryCloseSquared = distanceSquared;
                }

                if (entity.Health < lowestHealthValue
                    || (entity.Health == lowestHealthValue && distanceSquared < lowestHealthDistanceSquared))
                {
                    lowestHealth = entity;
                    lowestHealthValue = entity.Health;
                    lowestHealthDistanceSquared = distanceSquared;
                }
            }

            return nearestVeryClose ?? lowestHealth;
        }

        private static bool IsDefendingTower(BotState state)
            => state.mainState == BotMainState.Defending
                && state.orderState == BotOrderState.Bodyguard
                && state.directorPushTrooper == null
                && state.TowerRetreatUntil <= GlobalVars.CurTime;

        private bool ShouldDefenderEngageHero(
            CCitadelPlayerPawn bot,
            BotState state,
            CCitadelPlayerPawn hero)
        {
            if (!IsDefendingTower(state)) return true;
            if (Vector3.DistanceSquared(bot.Position, hero.Position)
                <= VeryCloseTargetDistance * VeryCloseTargetDistance)
                return true;

            int maxHealth = bot.GetMaxHealth();
            return maxHealth > 0 && bot.Health * 100f / maxHealth <= DefenderLowHealthPercent;
        }

        private bool IsIgnoredHeroTarget(CBaseEntity? entity)
        {
            if (entity is not CCitadelPlayerPawn pawn) return false;
            bool isBot = pawn.Controller?.IsBot == true;
            return (IgnorePlayers && !isBot)
                || (EnemyIgnore && isBot);
        }

        private void SetThreatTarget(BotState state, CBaseEntity target, int priority, float now, float duration = 1.0f)
        {
            bool changed = state.threatTarget == null
                || !state.threatTarget.IsValid
                || state.threatTarget.EntityHandle != target.EntityHandle;
            state.threatTarget = target;
            state.ThreatPriority = priority;
            state.ThreatExpireTime = now + duration;
            state.pendingThreatTarget = null;
            state.PendingThreatPriority = int.MaxValue;
            if (changed)
                state.TargetSwapCooldownRemaining = MathF.Max(0f, TargetSwapCooldownSeconds);
        }

        private void UpdateEnemyStrafeGoal(CCitadelPlayerPawn bot, BotState state)
        {
            var target = state.aimTarget;
            bool isEnemyObjective = IsEnemyTowerObjective(bot, target);
            bool mayStrafeEnemies = state.TowerRetreatUntil <= GlobalVars.CurTime
                && state.directorPushTrooper == null
                && (state.mainState == BotMainState.Defending
                    || state.orderState == BotOrderState.Bodyguard
                    || state.orderState == BotOrderState.Free);
            bool isEnemyStrafeTarget = target != null && target.IsValid && target.TeamNum != bot.TeamNum
                && mayStrafeEnemies
                && (state.mainState == BotMainState.Attacking || state.mainState == BotMainState.Defending)
                && (isEnemyObjective || target is CCitadelPlayerPawn or CAI_BaseNPC);

            if (!isEnemyStrafeTarget)
            {
                if (state.strafeTargetHandle != 0)
                {
                    state.strafeTargetHandle = 0;
                    state.enemyStrafeGoal = null;
                    state.enemyStrafeAnchorOffset = Vector3.Zero;
                    state.enemyStrafeOrbitOffset = Vector3.Zero;
                    state.EnemyStrafeSpotExpiresAt = -1f;
                    state.EnemyStrafeGoalStartedAt = -1f;
                    state.PatrolGoalStartedAt = -1f;
                    state.OrderIssued = false;
                    state.FalseRun = 0;
                }
                return;
            }

            var hostileTarget = target!;
            if (state.strafeTargetHandle != hostileTarget.EntityHandle)
            {
                state.strafeTargetHandle = hostileTarget.EntityHandle;
                state.enemyStrafeGoal = null;
                SetNewEnemyStrafeSpot(state, hostileTarget, isEnemyObjective);
                state.EnemyStrafeGoalStartedAt = -1f;
                state.PatrolGoalStartedAt = -1f;
                state.OrderIssued = false;
                state.LastOrderTime = -999f;
                state.FalseRun = 0;
            }

            if (IsMeleeing(state.secondaryState) && !isEnemyObjective)
            {
                state.EnemyStrafeGoalStartedAt = -1f;
                return;
            }
            if (isEnemyObjective && IsMeleeing(state.secondaryState))
            {
                state.secondaryState &= ~(BotSecState.LightMeleeing | BotSecState.HeavyMeleeing);
                state.MeleePressUntil = -999f;
            }

            float now = GlobalVars.CurTime;
            if (state.EnemyStrafeSpotExpiresAt < 0f || now >= state.EnemyStrafeSpotExpiresAt)
            {
                SetNewEnemyStrafeSpot(state, hostileTarget, isEnemyObjective);
                state.enemyStrafeGoal = null;
            }

            var nextGoal = hostileTarget.Position + state.enemyStrafeAnchorOffset + state.enemyStrafeOrbitOffset;
            nextGoal = ApplyEnemyTowerForwardLimit(bot, state, nextGoal);
            bool reachedGoal = state.enemyStrafeGoal.HasValue
                && Vector3.DistanceSquared(bot.Position, state.enemyStrafeGoal.Value)
                    <= EnemyStrafeWaypointReachedDistance * EnemyStrafeWaypointReachedDistance;
            bool timedOut = NavGoalTimeout > 0f
                && state.EnemyStrafeGoalStartedAt >= 0f
                && now - state.EnemyStrafeGoalStartedAt >= NavGoalTimeout;

            if (!state.enemyStrafeGoal.HasValue || reachedGoal || timedOut)
            {
                if (state.enemyStrafeGoal.HasValue)
                {
                    float angleStep = (70f + Random.Shared.NextSingle() * 50f) * (MathF.PI / 180f);
                    if (isEnemyObjective)
                    {
                        float radius = state.enemyStrafeAnchorOffset.Length();
                        float angle = MathF.Atan2(
                            state.enemyStrafeAnchorOffset.Y,
                            state.enemyStrafeAnchorOffset.X)
                            + angleStep * state.enemyStrafeOrbitDirection;
                        state.enemyStrafeAnchorOffset = new Vector3(
                            MathF.Cos(angle) * radius,
                            MathF.Sin(angle) * radius,
                            0f);
                        state.enemyStrafeOrbitOffset = Vector3.Zero;
                    }
                    else
                    {
                        state.enemyStrafeOrbitAngle += angleStep * state.enemyStrafeOrbitDirection;
                        float orbitRadius = EnemyStrafeOrbitMinRadius
                            + Random.Shared.NextSingle() * (EnemyStrafeOrbitMaxRadius - EnemyStrafeOrbitMinRadius);
                        state.enemyStrafeOrbitOffset = new Vector3(
                            MathF.Cos(state.enemyStrafeOrbitAngle) * orbitRadius,
                            MathF.Sin(state.enemyStrafeOrbitAngle) * orbitRadius,
                            0f);
                    }
                }

                nextGoal = hostileTarget.Position + state.enemyStrafeAnchorOffset + state.enemyStrafeOrbitOffset;
                nextGoal = ApplyEnemyTowerForwardLimit(bot, state, nextGoal);
                state.EnemyStrafeGoalStartedAt = -1f;
                state.OrderIssued = false;
                state.LastOrderTime = -999f;
                state.FalseRun = 0;
            }

            state.enemyStrafeGoal = nextGoal;
            state.secondaryState |= BotSecState.Moving;
        }

        private void UpdateDirectorPushStrafeGoal(CCitadelPlayerPawn bot, BotState state, float now)
        {
            var trooper = state.directorPushTrooper;
            bool attackingObjective = state.mainState == BotMainState.Attacking
                && IsEnemyTowerObjective(bot, state.aimTarget);
            if (state.TowerRetreatUntil > now || trooper == null || !trooper.IsValid || trooper.Health <= 0
                || (state.mainState != BotMainState.Following && !attackingObjective))
            {
                state.directorPushGoal = null;
                state.DirectorPushGoalStartedAt = -1f;
                return;
            }

            if (state.directorPushGoal.HasValue)
                state.directorPushGoal = ApplyEnemyTowerForwardLimit(bot, state, state.directorPushGoal.Value);

            bool reached = state.directorPushGoal.HasValue
                && Vector3.DistanceSquared(bot.Position, state.directorPushGoal.Value)
                    <= EnemyStrafeWaypointReachedDistance * EnemyStrafeWaypointReachedDistance;
            bool timedOut = NavGoalTimeout > 0f && state.DirectorPushGoalStartedAt >= 0f
                && now - state.DirectorPushGoalStartedAt >= NavGoalTimeout;
            if (!state.directorPushGoal.HasValue || reached || timedOut)
            {
                float angle = MathF.Atan2(bot.Position.Y - trooper.Position.Y, bot.Position.X - trooper.Position.X);
                angle += (70f + Random.Shared.NextSingle() * 50f) * (MathF.PI / 180f)
                    * state.directorPushStrafeDirection;
                float radius = EnemyStrafeOrbitMinRadius
                    + Random.Shared.NextSingle() * (EnemyStrafeOrbitMaxRadius - EnemyStrafeOrbitMinRadius);
                state.directorPushGoal = trooper.Position + new Vector3(
                    MathF.Cos(angle) * radius,
                    MathF.Sin(angle) * radius,
                    0f);
                state.directorPushGoal = ApplyEnemyTowerForwardLimit(bot, state, state.directorPushGoal.Value);
                state.DirectorPushGoalStartedAt = now;
                state.OrderIssued = false;
                state.LastOrderTime = -999f;
                state.FalseRun = 0;
            }

            state.secondaryState |= BotSecState.Moving;
        }

        private void UpdateNurseHealingStrafeGoal(CCitadelPlayerPawn bot, BotState state, float now)
        {
            var target = state.NurseHealingAssignment && state.NurseHealingTargetHandle != 0
                ? CBaseEntity.FromHandle<CCitadelPlayerPawn>(state.NurseHealingTargetHandle)
                : null;
            if (state.TowerRetreatUntil > now || target == null || !target.IsValid
                || target.Health <= 0 || target.TeamNum != bot.TeamNum)
            {
                state.NurseHealingStrafeGoal = null;
                state.NurseHealingStrafeGoalStartedAt = -1f;
                state.NurseHealingStrafeTargetHandle = 0;
                return;
            }

            if (state.NurseHealingStrafeTargetHandle != target.EntityHandle)
            {
                state.NurseHealingStrafeTargetHandle = target.EntityHandle;
                state.NurseHealingStrafeGoal = null;
            }

            bool reached = state.NurseHealingStrafeGoal.HasValue
                && Vector3.DistanceSquared(bot.Position, state.NurseHealingStrafeGoal.Value) <= 45f * 45f;
            bool timedOut = NavGoalTimeout > 0f && state.NurseHealingStrafeGoalStartedAt >= 0f
                && now - state.NurseHealingStrafeGoalStartedAt >= NavGoalTimeout;
            if (!state.NurseHealingStrafeGoal.HasValue || reached || timedOut)
            {
                float angle = MathF.Atan2(bot.Position.Y - target.Position.Y, bot.Position.X - target.Position.X);
                angle += (65f + Random.Shared.NextSingle() * 65f) * (MathF.PI / 180f)
                    * (Random.Shared.Next(0, 2) == 0 ? -1f : 1f);
                float radius = EnemyStrafeOrbitMinRadius
                    + Random.Shared.NextSingle() * (EnemyStrafeOrbitMaxRadius - EnemyStrafeOrbitMinRadius);
                state.NurseHealingStrafeGoal = target.Position + new Vector3(
                    MathF.Cos(angle) * radius,
                    MathF.Sin(angle) * radius,
                    0f);
                state.NurseHealingStrafeGoalStartedAt = now;
                state.OrderIssued = false;
                state.LastOrderTime = -999f;
                state.FalseRun = 0;
            }

            state.secondaryState |= BotSecState.Moving;
        }

        private static Vector3 GetRandomHorizontalDirection()
        {
            float angle = Random.Shared.NextSingle() * (MathF.PI * 2f);
            return new Vector3(MathF.Cos(angle), MathF.Sin(angle), 0f);
        }

        private static float GetRandomEnemyStrafeRadiusFactor()
        {
            float minimumSquared = EnemyStrafeMinimumRadiusFraction * EnemyStrafeMinimumRadiusFraction;
            return MathF.Sqrt(minimumSquared + Random.Shared.NextSingle() * (1f - minimumSquared));
        }

        private void SetNewEnemyStrafeSpot(BotState state, CBaseEntity target, bool keepObjectiveRange)
        {
            float radius = GetObjectiveStrafeRadius(target);
            state.enemyStrafeAnchorOffset = GetRandomHorizontalDirection()
                * (radius * GetRandomEnemyStrafeRadiusFactor());
            state.enemyStrafeOrbitAngle = Random.Shared.NextSingle() * MathF.PI * 2f;
            state.enemyStrafeOrbitDirection = Random.Shared.Next(0, 2) == 0 ? -1 : 1;
            if (keepObjectiveRange)
            {
                state.enemyStrafeOrbitOffset = Vector3.Zero;
            }
            else
            {
                float orbitRadius = EnemyStrafeOrbitMinRadius
                    + Random.Shared.NextSingle() * (EnemyStrafeOrbitMaxRadius - EnemyStrafeOrbitMinRadius);
                state.enemyStrafeOrbitOffset = new Vector3(
                    MathF.Cos(state.enemyStrafeOrbitAngle) * orbitRadius,
                    MathF.Sin(state.enemyStrafeOrbitAngle) * orbitRadius,
                    0f);
            }
            float spotDuration = EnemyStrafeSpotMinDuration
                + Random.Shared.NextSingle() * (EnemyStrafeSpotMaxDuration - EnemyStrafeSpotMinDuration);
            state.EnemyStrafeSpotExpiresAt = GlobalVars.CurTime + spotDuration;
        }

        private static bool IsEnemyTowerObjective(CCitadelPlayerPawn bot, CBaseEntity? target)
            => target != null && target.IsValid && target.TeamNum != bot.TeamNum
                && (target.DesignerName is "npc_boss_tier1"
                    or "npc_boss_tier2"
                    or "npc_barrack_boss"
                    or "npc_trooper_boss");

        private float GetObjectiveStrafeRadius(CBaseEntity objective)
        {
            float radius = objective.DesignerName switch
            {
                "npc_trooper_boss" => Tier1StrafeRadius,
                "npc_boss_tier2" => Tier2StrafeRadius,
                "npc_barrack_boss" => Tier3StrafeRadius,
                _ => EnemyStrafeRadius
            };
            return MathF.Max(0f, radius);
        }

        private Vector3 ApplyEnemyTowerForwardLimit(
            CCitadelPlayerPawn bot,
            BotState state,
            Vector3 targetPos)
        {
            int lane = state.assignedLane;
            if (lane < 0)
                lane = _director.FindNearestGuardian(bot.TeamNum, bot.Position)?.Lane ?? -1;

            int enemyTeam = bot.TeamNum == 2 ? 3 : 2;
            CBaseEntity? objective = IsEnemyTowerObjective(bot, state.aimTarget)
                ? state.aimTarget
                : lane >= 0
                    ? _director.FindGuardianInLane(enemyTeam, lane, targetPos)?.Entity
                    : _director.FindNearestGuardian(enemyTeam, targetPos)?.Entity;
            if (objective == null || !objective.IsValid || lane < 0) return targetPos;

            int attackingTroopers = _director.CountLaneTroopersAttackingGuardian(
                objective, lane, bot.TeamNum);

            float radius = GetObjectiveStrafeRadius(objective);
            if (attackingTroopers >= 2)
                radius *= 0.5f;
            if (radius <= 0f) return targetPos;

            float dx = targetPos.X - objective.Position.X;
            float dy = targetPos.Y - objective.Position.Y;
            float distance = MathF.Sqrt(dx * dx + dy * dy);
            if (distance >= radius) return targetPos;

            if (distance <= 0.001f)
            {
                dx = bot.Position.X - objective.Position.X;
                dy = bot.Position.Y - objective.Position.Y;
                distance = MathF.Sqrt(dx * dx + dy * dy);
                if (distance <= 0.001f)
                {
                    var direction = GetRandomHorizontalDirection();
                    dx = direction.X;
                    dy = direction.Y;
                    distance = 1f;
                }
            }

            return new Vector3(
                objective.Position.X + dx / distance * radius,
                objective.Position.Y + dy / distance * radius,
                targetPos.Z);
        }

        private void StartDirectorScanning()
        {
            if (_directorScanTimer != null) return;

            _directorScanTimer = Timer.Every(500.Milliseconds(), () =>
            {
                if (_botStates.Count == 0)
                {
                    StopDirectorScanning();
                    return;
                }

                _director.UpdateNearbyCrates(_botStates);
                _director.RefreshHostiles(IgnorePlayers, EnemyIgnore);
                _director.ScanGuardians();
                AssignDirectorOrders();
            });
        }

        private void StartLaneProgressReporting()
        {
            if (_laneProgressTimer != null) return;

            _laneProgressTimer = Timer.Every(1.Seconds(), ReportHumanLaneProgress);
        }

        private void StopLaneProgressReporting()
        {
            _laneProgressTimer?.Cancel();
            _laneProgressTimer = null;
        }

        private void ReportHumanLaneProgress()
        {
            if (!_laneProgressDebugEnabled) return;

            var human = Players.GetAll().FirstOrDefault(controller => !controller.IsBot);
            var pawn = human?.GetHeroPawn();
            if (human == null || pawn == null || !pawn.IsValid || pawn.Health <= 0) return;

            string progress = string.Join(" | ", Enumerable.Range(0, 3)
                .Select(lane => $"lane {lane}: {_director.GetLaneProgress(pawn.TeamNum, lane)}%"));
            Chat.PrintToChatAll($"{human.PlayerName} trooper progress: {progress}");
        }

        private void StartLaneProgressScanning()
        {
            if (_laneProgressScanTimer != null) return;

            _laneProgressScanTimer = Timer.Every(1.Seconds(), UpdateDirectorLaneProgress);
        }

        private void StopLaneProgressScanning()
        {
            _laneProgressScanTimer?.Cancel();
            _laneProgressScanTimer = null;
        }

        private void UpdateDirectorLaneProgress()
        {
            foreach (int teamNum in new[] { 2, 3 })
                _director.SetLaneProgress(teamNum, GetTrooperLaneProgress(teamNum));
        }

        private List<(CBaseEntity Entity, short Lane, float CumulativeDistance)> GetZiplineNodes()
        {
            if (_cachedZiplineNodes != null) return _cachedZiplineNodes;

            var nodes = new List<(CBaseEntity Entity, short Lane, float CumulativeDistance)>();
            foreach (var node in Entities.ByDesignerName("zip_line_node"))
            {
                if (node == null || !node.IsValid) continue;

                short lane = ZiplineNodeLane.Get(node.Handle);
                float cumulativeDistance = ZiplineNodeCumulativeDistance.Get(node.Handle);
                nodes.Add((node, lane, cumulativeDistance));
            }

            _cachedZiplineNodes = nodes;
            foreach (var laneGroup in nodes.GroupBy(node => node.Lane))
            {
                var laneNodes = laneGroup.OrderBy(node => node.CumulativeDistance).ToList();
                if (laneNodes.Count < 2) continue;

                var first = laneNodes[0];
                var last = laneNodes[^1];
                float totalDistance = last.CumulativeDistance - first.CumulativeDistance;
                var friendlyAtFirst = FindNearestGuardianPosition(2, first.Entity.Position);
                var enemyAtFirst = FindNearestGuardianPosition(3, first.Entity.Position);
                var friendlyAtLast = FindNearestGuardianPosition(2, last.Entity.Position);
                var enemyAtLast = FindNearestGuardianPosition(3, last.Entity.Position);
                bool reverseForTeam2 = friendlyAtFirst.HasValue && enemyAtFirst.HasValue
                    && friendlyAtLast.HasValue && enemyAtLast.HasValue
                    && HorizontalDistanceSquared(first.Entity.Position, enemyAtFirst.Value)
                        + HorizontalDistanceSquared(last.Entity.Position, friendlyAtLast.Value)
                    < HorizontalDistanceSquared(first.Entity.Position, friendlyAtFirst.Value)
                        + HorizontalDistanceSquared(last.Entity.Position, enemyAtLast.Value);

                var laneData = new ZiplineLaneData
                {
                    FirstDistance = first.CumulativeDistance,
                    TotalDistance = totalDistance,
                    ReverseForTeam2 = reverseForTeam2
                };
                laneData.Nodes.AddRange(laneNodes);
                _ziplineLanes[laneGroup.Key] = laneData;
            }

            return nodes;
        }

        private int GetLaneProgressAtNearestNode(
            int teamNum,
            int lane,
            Vector3 position,
            List<(CBaseEntity Entity, short Lane, float CumulativeDistance)> nodes)
        {
            if (!_ziplineLanes.TryGetValue((short)lane, out var laneData)) return -1;
            var nearestNode = laneData.Nodes[0];
            float nearestDistanceSquared = HorizontalDistanceSquared(position, nearestNode.Entity.Position);
            foreach (var node in laneData.Nodes.Skip(1))
            {
                float distanceSquared = HorizontalDistanceSquared(position, node.Entity.Position);
                if (distanceSquared >= nearestDistanceSquared) continue;
                nearestNode = node;
                nearestDistanceSquared = distanceSquared;
            }

            return GetZiplineNodeProgressPercent(nearestNode, teamNum, nodes);
        }

        private CNPC_Trooper[] GetLanePushCandidates(
            int teamNum,
            int lane,
            float pushThreshold,
            List<(CBaseEntity Entity, short Lane, float CumulativeDistance)> nodes)
        {
            var laneTroopers = Entities.ByClass<CNPC_Trooper>()
                .Where(trooper => trooper.IsValid && !trooper.IsDormant && trooper.Health > 0
                    && trooper.TeamNum == teamNum && trooper.Lane == lane);
            var eligibleWaves = new List<(List<CNPC_Trooper> Troopers, List<(CNPC_Trooper Trooper, int Progress)> Eligible)>();
            foreach (var wave in GetConnectedTrooperGroups(laneTroopers))
            {
                if (wave.Count < 2) continue;
                var eligible = wave
                    .Select(trooper => (Trooper: trooper,
                        Progress: GetZiplineNodeProgressPercent(trooper.Position, teamNum, nodes)))
                    .Where(item => item.Progress > pushThreshold)
                    .ToList();
                if (eligible.Count > 0)
                    eligibleWaves.Add((wave, eligible));
            }

            if (eligibleWaves.Count == 0) return Array.Empty<CNPC_Trooper>();

            // Follow the leading connected wave, but choose from its rear half so
            // bots trail the front line instead of running ahead of it.
            var frontWave = eligibleWaves
                .OrderByDescending(item => item.Eligible.Max(candidate => candidate.Progress))
                .First();
            var ordered = frontWave.Eligible.OrderBy(candidate => candidate.Progress).ToList();
            int rearCount = Math.Max(1, (ordered.Count + 1) / 2);
            return ordered.Take(rearCount).Select(candidate => candidate.Trooper).ToArray();
        }

        private static IEnumerable<List<CNPC_Trooper>> GetConnectedTrooperGroups(
            IEnumerable<CNPC_Trooper> troopers)
        {
            float groupRadiusSquared = TrooperWaveGroupRadius * TrooperWaveGroupRadius;
            var unvisited = new HashSet<CNPC_Trooper>(troopers);
            while (unvisited.Count > 0)
            {
                var seed = unvisited.First();
                unvisited.Remove(seed);
                var wave = new List<CNPC_Trooper> { seed };
                var frontier = new Queue<CNPC_Trooper>();
                frontier.Enqueue(seed);

                while (frontier.Count > 0)
                {
                    var current = frontier.Dequeue();
                    foreach (var candidate in unvisited.ToArray())
                    {
                        if (HorizontalDistanceSquared(current.Position, candidate.Position) > groupRadiusSquared)
                            continue;
                        unvisited.Remove(candidate);
                        wave.Add(candidate);
                        frontier.Enqueue(candidate);
                    }
                }

                yield return wave;
            }
        }

        private Dictionary<int, int> GetTrooperLaneProgress(int teamNum)
        {
            var progressByLane = Enumerable.Range(0, 3).ToDictionary(lane => lane, _ => 0);
            var nodes = GetZiplineNodes();
            if (nodes.Count == 0) return progressByLane;

            var troopersByLane = Entities.ByClass<CNPC_Trooper>()
                .Where(trooper => trooper.IsValid && !trooper.IsDormant && trooper.Health > 0
                    && trooper.TeamNum == teamNum && trooper.Lane >= 0)
                .GroupBy(trooper => trooper.Lane);

            foreach (var laneGroup in troopersByLane)
            {
                foreach (var wave in GetConnectedTrooperGroups(laneGroup))
                {
                    if (wave.Count < 2) continue;

                    int waveProgress = wave
                        .Select(trooper => GetZiplineNodeProgressPercent(trooper.Position, teamNum, nodes))
                        .Max();
                    if (!progressByLane.ContainsKey(laneGroup.Key)
                        || waveProgress <= progressByLane[laneGroup.Key]) continue;
                    progressByLane[laneGroup.Key] = waveProgress;
                }
            }

            return progressByLane;
        }

        private int GetZiplineNodeProgressPercent(
            Vector3 position,
            int teamNum,
            List<(CBaseEntity Entity, short Lane, float CumulativeDistance)> nodes)
        {
            var nearestNode = (Entity: (CBaseEntity)null!, Lane: (short)-1, CumulativeDistance: 0f);
            float nearestDistanceSquared = ZiplineNodeNearbyDistance * ZiplineNodeNearbyDistance;
            foreach (var laneData in _ziplineLanes.Values)
            foreach (var node in laneData.Nodes)
            {
                float distanceSquared = HorizontalDistanceSquared(position, node.Entity.Position);
                if (distanceSquared > nearestDistanceSquared) continue;
                nearestNode = node;
                nearestDistanceSquared = distanceSquared;
            }
            if (nearestNode.Entity == null || nearestNode.Lane < 0) return 0;

            return GetZiplineNodeProgressPercent(nearestNode, teamNum, nodes);
        }

        private int GetZiplineNodeProgressPercent(
            (CBaseEntity Entity, short Lane, float CumulativeDistance) currentNode,
            int teamNum,
            List<(CBaseEntity Entity, short Lane, float CumulativeDistance)> nodes)
        {
            if (!_ziplineLanes.TryGetValue(currentNode.Lane, out var laneData)
                || laneData.TotalDistance <= 0f)
                return 0;

            float laneProgress = (currentNode.CumulativeDistance - laneData.FirstDistance) / laneData.TotalDistance;
            bool reverse = teamNum == 2 ? laneData.ReverseForTeam2 : !laneData.ReverseForTeam2;
            if (reverse) laneProgress = 1f - laneProgress;

            return (int)MathF.Round(Math.Clamp(laneProgress, 0f, 1f) * 100f);
        }

        private Vector3? FindNearestGuardianPosition(int teamNum, Vector3 position)
        {
            BotDirector.GuardianLaneInfo? nearest = null;
            float nearestDistanceSquared = float.MaxValue;

            foreach (var guardian in _director.GetLivingGuardianLanesForTeam(teamNum))
            {
                float distanceSquared = HorizontalDistanceSquared(position, guardian.Position);
                if (distanceSquared >= nearestDistanceSquared) continue;
                nearest = guardian;
                nearestDistanceSquared = distanceSquared;
            }

            return nearest?.Position;
        }

        private static float HorizontalDistanceSquared(Vector3 first, Vector3 second)
        {
            float dx = first.X - second.X;
            float dy = first.Y - second.Y;
            return dx * dx + dy * dy;
        }

        private void StopDirectorScanning()
        {
            _directorScanTimer?.Cancel();
            _directorScanTimer = null;
        }

        private void UpdateLookLines()
        {
            if (!_drawLookLines) return;

            var now = GlobalVars.CurTime;
            if (now - _lastLookLineTime < LookLineInterval) return;
            _lastLookLineTime = now;

            foreach (var state in _botStates.Values)
            {
                var pawn = CBaseEntity.FromHandle<CCitadelPlayerPawn>(state.botHandle);
                if (pawn == null || !pawn.IsValid || pawn.Health <= 0)
                {
                    RemoveLookLine(state);
                    continue;
                }

                var angles = pawn.ViewAngles;
                float pitch = angles.X * (MathF.PI / 180f);
                float yaw = angles.Y * (MathF.PI / 180f);
                var forward = new Vector3(MathF.Cos(pitch) * MathF.Cos(yaw), MathF.Cos(pitch) * MathF.Sin(yaw), -MathF.Sin(pitch));

                var eye = pawn.EyePosition;
                var newLines = new List<CBeam>();

                var actual = CBeam.Create(eye, eye + forward * LookLineLength, width: LookLineWidth, color: Color.Cyan);
                if (actual != null) newLines.Add(actual);

                if (LookLineShowTarget)
                {
                    var aim = GetLookAtPosition(state);
                    if (aim.HasValue)
                    {
                        var wanted = CBeam.Create(eye, aim.Value, width: LookLineWidth, color: Color.Lime);
                        if (wanted != null) newLines.Add(wanted);
                    }
                }

                RemoveLookLine(state);
                state.lookLine.AddRange(newLines);
            }
        }

        private static void RemoveLookLine(BotState state)
        {
            CBeam.RemoveAll(state.lookLine);
            state.lookLine.Clear();
        }

        private void CleanupBotState(BotState state, string reason)
        {
            foreach (var crateOutline in state.crateOutlines) CBeam.RemoveAll(crateOutline);
            state.crateOutlines.Clear();
            state.cratesNearby.Clear();
            RemoveLookLine(state);

            if (state.stateText != null && state.stateText.IsValid)
            {
                state.stateText.Remove();
                state.stateText = null;
            }
        }

        private static bool RequiresHeavyMelee(CBaseEntity? crate)
        {
            var name = crate?.SubclassVData?.Name ?? "";
            return name.Contains("tough_crate", StringComparison.OrdinalIgnoreCase) || name.Contains("candy_cauldron", StringComparison.OrdinalIgnoreCase);
        }

        private static BotSecState MeleeStateFor(CBaseEntity? crate)
            => RequiresHeavyMelee(crate) ? BotSecState.HeavyMeleeing : BotSecState.LightMeleeing;

        private bool TryChooseCombatMelee(BotState state, float distance, float now, out BotSecState meleeState)
        {
            meleeState = BotSecState.None;
            if (now < state.NextMeleeDecisionTime)
                return false;

            state.NextMeleeDecisionTime = now + 0.5f;
            if (Random.Shared.NextSingle() * 100f >= Math.Clamp(MeleeChancePercent, 0f, 100f))
                return false;

            bool heavy = Random.Shared.NextSingle() * 100f < Math.Clamp(HeavyMeleeChancePercent, 0f, 100f);
            if (heavy)
                meleeState = BotSecState.HeavyMeleeing;
            else if (distance <= 80f)
                meleeState = BotSecState.LightMeleeing;
            else
                return false;

            state.NextMeleeDecisionTime = now + 3f;
            return true;
        }

        private void UpdateAbilityWorldContext(CCitadelPlayerPawn bot, BotState state, float now)
        {
            if (now - state.LastAbilityContextUpdateTime >= 0.25f)
            {
                const float nearbyRadiusSquared = 1200f * 1200f;
                state.NearbyTeammates = Entities.ByClass<CCitadelPlayerPawn>()
                    .Where(entity => entity.IsValid && entity.Health > 0
                        && entity.EntityHandle != bot.EntityHandle && entity.TeamNum == bot.TeamNum
                        && Vector3.DistanceSquared(bot.Position, entity.Position) <= nearbyRadiusSquared)
                    .ToList();
                state.NearbyEnemies = Entities.ByClass<CCitadelPlayerPawn>()
                    .Where(entity => entity.IsValid && entity.Health > 0
                        && entity.TeamNum != bot.TeamNum && (entity.TeamNum == 2 || entity.TeamNum == 3)
                        && Vector3.DistanceSquared(bot.Position, entity.Position) <= nearbyRadiusSquared)
                    .ToList();
                var nearbyTroopers = Entities.ByClass<CNPC_Trooper>()
                    .Where(entity => entity.IsValid && !entity.IsDormant && entity.Health > 0
                        && Vector3.DistanceSquared(bot.Position, entity.Position) <= nearbyRadiusSquared)
                    .ToList();
                state.NearbyFriendlyTroopers = nearbyTroopers
                    .Where(entity => entity.TeamNum == bot.TeamNum).ToList();
                state.NearbyEnemyTroopers = nearbyTroopers
                    .Where(entity => entity.TeamNum != bot.TeamNum).ToList();
                state.LastAbilityContextUpdateTime = now;
            }

            var target = state.threatTarget?.As<CCitadelPlayerPawn>();
            state.AbilityTargetHasLineOfSight = target != null && target.IsValid
                && target.Health > 0 && state.hasLineOfSight;
            state.AbilityTargetHealth = target?.Health ?? 0;
            state.AbilityTargetStamina = target?.GetStamina() ?? 0f;
        }

        private void UpdateNurseHealingMode(CCitadelPlayerPawn bot, BotState state, float now)
        {
            if (bot.HeroID != Heroes.Nurse)
            {
                state.NurseHealingMode = false;
                state.NurseHealingAssignment = false;
                state.NurseHealingTargetHandle = 0;
                return;
            }

            bool equipped = IsNurseHealingNeedlesActive(bot);
            bool activationPending = string.Equals(
                state.PendingAbilityName,
                "ability_nurse_healing_needles",
                StringComparison.OrdinalIgnoreCase)
                && now < state.PendingAbilityVerifyAt;
            state.NurseHealingMode = equipped || activationPending;

            var needyTeammate = GetNurseHealingTarget(bot, state);
            if (needyTeammate != null)
                state.NurseHealingTargetHandle = needyTeammate.EntityHandle;
            state.NurseHealingAssignment = state.NurseHealingMode || needyTeammate != null;

            if (equipped && state.NurseHealingTargetHandle != 0)
            {
                var target = CBaseEntity.FromHandle<CCitadelPlayerPawn>(state.NurseHealingTargetHandle);
                if (target == null || !target.IsValid || target.Health <= 0
                    || target.TeamNum != bot.TeamNum || target.EntityHandle == bot.EntityHandle)
                    state.NurseHealingTargetHandle = 0;
            }

            if (state.NurseHealingAssignment && state.mainState != BotMainState.Retreating)
            {
                var target = CBaseEntity.FromHandle<CCitadelPlayerPawn>(state.NurseHealingTargetHandle);
                bool changed = state.mainState != BotMainState.Following
                    || state.orderState != BotOrderState.Bodyguard
                    || state.anchorTarget?.EntityHandle != target?.EntityHandle;
                state.mainState = BotMainState.Following;
                state.orderState = BotOrderState.Bodyguard;
                state.protectedTarget = target;
                state.anchorTarget = target;
                state.aimTarget = target;
                state.threatTarget = null;
                state.pendingThreatTarget = null;
                state.ThreatPriority = int.MaxValue;
                state.PendingThreatPriority = int.MaxValue;
                state.ThreatExpireTime = -999f;
                ClearDirectorPushTarget(state);
                if (changed)
                {
                    state.OrderIssued = false;
                    state.LastOrderTime = -999f;
                }
            }
        }

        private CCitadelPlayerPawn? GetNurseHealingTarget(CCitadelPlayerPawn bot, BotState state)
        {
            float threshold = Math.Clamp(NurseHealThresholdPercent, 1f, 100f) / 100f;
            return state.NearbyTeammates
                .Where(teammate => teammate.IsValid && teammate.Health > 0
                    && teammate.MaxHealth > 0
                    && teammate.Health / (float)teammate.GetMaxHealth() <= threshold)
                .OrderBy(teammate => teammate.Health / (float)Math.Max(1, teammate.GetMaxHealth()) < 0.30f ? 0 : 1)
                .ThenBy(teammate => teammate.Health / (float)Math.Max(1, teammate.GetMaxHealth()))
                .ThenBy(teammate => Vector3.DistanceSquared(bot.Position, teammate.Position))
                .FirstOrDefault();
        }

        private static bool IsNurseHealingNeedlesActive(CCitadelPlayerPawn bot)
        {
            var ability = bot.AbilityComponent.FindAbilityByName("ability_nurse_healing_needles");
            return ability?.ToggleState == true
                || bot.ModifierProp?.HasModifier("modifier_nurse_healing_needles_equipped") == true;
        }

        private static bool HasNurseHealingNeedlesChargeProgress(CCitadelBaseAbility ability)
        {
            if (ability.RemainingCharges > 0)
                return true;
            if (ability.MaxCharges <= 0)
                return false;

            try
            {
                float rechargeStart = ability.GetField<float>(
                    "CCitadelBaseAbility"u8,
                    "m_flChargeRechargeStart"u8);
                float rechargeEnd = ability.GetField<float>(
                    "CCitadelBaseAbility"u8,
                    "m_flChargeRechargeEnd"u8);
                return rechargeStart > 0f && rechargeEnd > rechargeStart;
            }
            catch
            {
                return false;
            }
        }

        private static void EnsureBotAbilitiesUpgraded(
            CCitadelPlayerPawn bot,
            BotState state,
            float now)
        {
            if (state.AbilitiesFullyUpgraded || now < state.NextAbilityUpgradeCheck)
                return;

            state.NextAbilityUpgradeCheck = now + 0.5f;
            int found = 0;
            foreach (var ability in bot.AbilityComponent.Abilities)
            {
                if (ability.AbilitySlot is not (EAbilitySlot.Signature1
                    or EAbilitySlot.Signature2
                    or EAbilitySlot.Signature3))
                    continue;

                found++;
                if (ability.UpgradeBits != 0b11111)
                    ability.UpgradeBits = 0b11111;
            }

            // Ability entities can appear after player_hero_changed; retry until
            // all three non-ultimate signature slots are present.
            state.AbilitiesFullyUpgraded = found >= 3;
        }

        private void UpdateAbilityUsage(CCitadelPlayerPawn bot, BotState state, float now)
        {
            bool isNurse = bot.HeroID == Heroes.Nurse;
            bool healingNeedlesEquipped = isNurse
                && IsNurseHealingNeedlesActive(bot);
            var nurseTarget = isNurse ? GetNurseHealingTarget(bot, state) : null;
            var currentHealingTarget = isNurse && state.NurseHealingTargetHandle != 0
                ? CBaseEntity.FromHandle<CCitadelPlayerPawn>(state.NurseHealingTargetHandle)
                : null;
            bool cancelHealingNeedles = healingNeedlesEquipped
                && (currentHealingTarget == null || !currentHealingTarget.IsValid || currentHealingTarget.Health <= 0
                    || nurseTarget == null
                    || Vector3.DistanceSquared(bot.Position, currentHealingTarget.Position) > 1200f * 1200f);
            if (cancelHealingNeedles)
            {
                state.PendingAbilityButton = InputButton.Ability3;
                state.PendingAbilityName = null;
                state.AbilityPressUntil = now + 0.1f;
                state.NurseHealingMode = true;
                state.NextAbilityDecisionTime = now + 0.5f;
                return;
            }

            if (healingNeedlesEquipped && currentHealingTarget != null && currentHealingTarget.IsValid)
            {
                state.NurseHealingMode = true;
                if (nurseTarget != null && currentHealingTarget.Health / (float)Math.Max(1, currentHealingTarget.GetMaxHealth())
                    > Math.Clamp(NurseHealThresholdPercent, 1f, 100f) / 100f)
                    state.NurseHealingTargetHandle = nurseTarget.EntityHandle;
                else
                    state.NurseHealingTargetHandle = currentHealingTarget.EntityHandle;
                bool usingOtherNurseAbility = now < state.AbilityPressUntil
                    && state.PendingAbilityName != null
                    && !string.Equals(state.PendingAbilityName, "ability_nurse_healing_needles", StringComparison.OrdinalIgnoreCase);
                if (!usingOtherNurseAbility)
                    state.aimTarget = CBaseEntity.FromHandle<CCitadelPlayerPawn>(state.NurseHealingTargetHandle);
            }

            if (state.mainState == BotMainState.Retreating)
                return;

            if (state.PendingAbilityName != null && now >= state.PendingAbilityVerifyAt)
            {
                var ability = bot.AbilityComponent.FindAbilityByName(state.PendingAbilityName);
                bool spent = ability != null && (ability.IsOnCooldown
                    || (state.PendingAbilityChargesBefore > 0
                        && ability.RemainingCharges < state.PendingAbilityChargesBefore));
                if (!spent)
                    Log($"Bot {bot.Name} ability {state.PendingAbilityName} did not enter cooldown or spend a charge");

                state.PendingAbilityName = null;
                state.PendingAbilityButton = InputButton.None;
                state.PendingAbilityVerifyAt = -999f;
                state.NextAbilityDecisionTime = now + 0.5f;
            }
            if (now < state.NextAbilityDecisionTime || now < state.AbilityPressUntil)
                return;

            var available = bot.AbilityComponent.Abilities
                .Where(ability => ability.IsValid && !ability.IsItem && !ability.IsWeapon
                    && ability.IsUnlocked
                    && !(healingNeedlesEquipped && string.Equals(
                        ability.AbilityName,
                        "ability_nurse_healing_needles",
                        StringComparison.OrdinalIgnoreCase))
                    && (isNurse && string.Equals(ability.AbilityName, "ability_nurse_healing_needles", StringComparison.OrdinalIgnoreCase)
                        ? HasNurseHealingNeedlesChargeProgress(ability)
                        : ability.RemainingCharges > 0 || !ability.IsOnCooldown)
                    && GetAbilityInputButton(ability.AbilitySlot) != InputButton.None)
                .ToList();
            if (available.Count == 0)
            {
                state.NextAbilityDecisionTime = now + 0.5f;
                return;
            }

            if (Random.Shared.NextSingle() * 100f >= Math.Clamp(AbilityChancePercent, 0f, 100f))
            {
                state.NextAbilityDecisionTime = now + 0.5f;
                return;
            }

            var selected = isNurse && nurseTarget != null
                ? available.FirstOrDefault(ability => string.Equals(
                    ability.AbilityName,
                    "ability_nurse_healing_needles",
                    StringComparison.OrdinalIgnoreCase))
                    ?? available[Random.Shared.Next(available.Count)]
                : available[Random.Shared.Next(available.Count)];
            AbilityUsagePolicy? policy = null;
            if (_abilityUsageByHero.TryGetValue(bot.HeroID, out var heroPolicies))
                heroPolicies.TryGetValue(selected.AbilityName, out policy);
            policy ??= new AbilityUsagePolicy();

            CBaseEntity? target = SelectAbilityTarget(bot, state, policy);
            if (target == null || !target.IsValid || target.Health <= 0)
            {
                state.NextAbilityDecisionTime = now + 0.5f;
                return;
            }

            if (policy.Toggle && (bot.HeroID != Heroes.Nurse || nurseTarget == null))
            {
                state.NextAbilityDecisionTime = now + 0.5f;
                return;
            }
            if (policy.Toggle)
                target = nurseTarget!;

            Vector3 aimPoint = GetAbilityAimPoint(target, policy.AimPoint);
            if (policy.Predictive && AbilityPredictionDistance > 0f)
            {
                Vector3 velocity = target.AbsVelocity;
                velocity.Z = 0f;
                if (velocity.LengthSquared() > 1f)
                    aimPoint += Vector3.Normalize(velocity) * AbilityPredictionDistance;
            }
            if (policy.RequiresLineOfSight && !HasLineOfSight(bot, target, aimPoint))
            {
                state.NextAbilityDecisionTime = now + 0.5f;
                return;
            }

            if (state.NearbyTeammates.Count < policy.MinimumTeammates
                || state.NearbyFriendlyTroopers.Count < policy.MinimumFriendlyTroopers
                || state.NearbyEnemies.Count < policy.MinimumEnemies
                || state.NearbyEnemyTroopers.Count < policy.MinimumEnemyTroopers
                || (policy.TargetHealthAtMost.HasValue && target.Health > policy.TargetHealthAtMost.Value))
            {
                state.NextAbilityDecisionTime = now + 0.5f;
                return;
            }

            state.aimTarget = target;
            state.AimAtHead = policy.AimAtHead;
            state.AbilityAimOverride = aimPoint;
            state.NextAimPartRollTime = now + 0.2f;
            state.PendingAbilityButton = GetAbilityInputButton(selected.AbilitySlot);
            state.PendingAbilityName = selected.AbilityName;
            state.PendingAbilityChargesBefore = selected.RemainingCharges;
            state.AbilityPressUntil = now + 0.1f;
            state.PendingAbilityVerifyAt = now + 0.35f;
            if (policy.Toggle && target is CCitadelPlayerPawn healingTeammate)
            {
                state.NurseHealingTargetHandle = healingTeammate.EntityHandle;
                state.NurseHealingMode = true;
                state.NurseHealingAssignment = true;
                state.mainState = BotMainState.Following;
                state.orderState = BotOrderState.Bodyguard;
                state.protectedTarget = healingTeammate;
                state.anchorTarget = healingTeammate;
                state.aimTarget = healingTeammate;
                state.threatTarget = null;
                state.pendingThreatTarget = null;
                state.ThreatPriority = int.MaxValue;
                state.PendingThreatPriority = int.MaxValue;
                state.ThreatExpireTime = -999f;
                state.OrderIssued = false;
            }
            state.NextAbilityDecisionTime = now + 1f;
        }

        private static CBaseEntity? SelectAbilityTarget(
            CCitadelPlayerPawn bot,
            BotState state,
            AbilityUsagePolicy policy)
        {
            static T? Nearest<T>(CCitadelPlayerPawn source, IEnumerable<T> candidates)
                where T : CBaseEntity
                => candidates.Where(entity => entity.IsValid && entity.Health > 0)
                    .OrderBy(entity => Vector3.DistanceSquared(source.Position, entity.Position))
                    .FirstOrDefault();

            return policy.TargetKind switch
            {
                AbilityTargetKind.EnemyHero => Nearest(bot, state.NearbyEnemies),
                AbilityTargetKind.FriendlyHero => Nearest(bot, state.NearbyTeammates),
                AbilityTargetKind.FriendlyTrooper => Nearest(bot, state.NearbyFriendlyTroopers),
                AbilityTargetKind.FriendlyTrooperThenHero =>
                    (CBaseEntity?)Nearest(bot, state.NearbyFriendlyTroopers)
                    ?? Nearest(bot, state.NearbyTeammates),
                _ => null
            };
        }

        private static Vector3 GetAbilityAimPoint(CBaseEntity target, AbilityAimPoint aimPoint)
        {
            if (target.Collision != null)
            {
                var mins = target.Collision.WorldMins;
                var maxs = target.Collision.WorldMaxs;
                var center = (mins + maxs) * 0.5f;
                return aimPoint == AbilityAimPoint.Feet
                    ? new Vector3(center.X, center.Y, mins.Z + 2f)
                    : center;
            }

            return target.Position + (aimPoint == AbilityAimPoint.Feet
                ? new Vector3(0f, 0f, 2f)
                : new Vector3(0f, 0f, 40f));
        }

        private static InputButton GetAbilityInputButton(EAbilitySlot slot) => slot switch
        {
            EAbilitySlot.Signature1 => InputButton.Ability1,
            EAbilitySlot.Signature2 => InputButton.Ability2,
            EAbilitySlot.Signature3 => InputButton.Ability3,
            //EAbilitySlot.Signature4 => InputButton.Ability4,
            //EAbilitySlot.Innate1 => InputButton.Innate1,
            //EAbilitySlot.Innate2 => InputButton.Innate2,
            //EAbilitySlot.Innate3 => InputButton.Innate3,
            _ => InputButton.None
        };

        private static bool IsEnemyVisibleForParry(CCitadelPlayerPawn bot, CCitadelPlayerPawn enemy)
        {
            if (!enemy.IsValid)
                return false;

            Vector3 toEnemy = enemy.Position - bot.Position;
            toEnemy.Z = 0f;
            float distanceSquared = toEnemy.LengthSquared();
            if (distanceSquared < 1f || distanceSquared > 200f * 200f)
                return false;

            toEnemy /= MathF.Sqrt(distanceSquared);
            float yaw = bot.ViewAngles.Y * (MathF.PI / 180f);
            Vector3 viewForward = new(MathF.Cos(yaw), MathF.Sin(yaw), 0f);
            const float parryFovHalfAngleDegrees = 55f;
            float minimumFacingDot = MathF.Cos(parryFovHalfAngleDegrees * (MathF.PI / 180f));
            if (Vector3.Dot(viewForward, toEnemy) < minimumFacingDot)
                return false;

            return HasLineOfSight(bot, enemy, enemy.EyePosition);
        }

        private static bool IsMeleeing(BotSecState state)
            => state.HasFlag(BotSecState.LightMeleeing) || state.HasFlag(BotSecState.HeavyMeleeing);

        private static void CreateBotStateText(CCitadelPlayerPawn pawn, BotState state)
        {
            if (state.stateText != null && state.stateText.IsValid) return;

            var worldText = CPointWorldText.Create(
                $"{pawn.Name}\n[Initializing]",
                pawn.Position + new Vector3(0, 0, 135),
                reorientMode: 1);
            if (worldText == null) return;

            worldText.JustifyHorizontal = HorizontalJustify.Center;
            worldText.JustifyVertical = VerticalJustify.Center;
            worldText.WorldUnitsPerPx = .07f;
            worldText.SetParent(pawn);
            worldText.Teleport(angles: new Vector3(0, 180, 90));
            state.stateText = worldText;
        }

        private bool ToggleBotStateText()
        {
            _showBotStateText = !_showBotStateText;
            foreach (var state in _botStates.Values)
            {
                var pawn = CBaseEntity.FromHandle<CCitadelPlayerPawn>(state.botHandle);
                if (_showBotStateText && pawn != null && pawn.IsValid)
                {
                    CreateBotStateText(pawn, state);
                }
                else if (state.stateText != null)
                {
                    if (state.stateText.IsValid) state.stateText.Remove();
                    state.stateText = null;
                }
            }

            return _showBotStateText;
        }

        private CCitadelPlayerPawn? FindFollowTarget(CCitadelPlayerPawn bot)
        {
            if (IgnorePlayers) return null;

            CCitadelPlayerPawn? best = null;
            var bestDist = float.MaxValue;

            foreach (var controller in Players.GetAll())
            {
                if (controller.IsBot) continue;

                var pawn = controller.GetHeroPawn();
                if (pawn == null || !pawn.IsValid || pawn.Health <= 0) continue;

                var d = Vector3.Distance(bot.Position, pawn.Position);
                if (d < bestDist)
                {
                    bestDist = d;
                    best = pawn;
                }
            }

            return best;
        }

        private static CBaseEntity? FindClosestCrate(CCitadelPlayerPawn bot, List<CBaseEntity> crates)
        {
            CBaseEntity? best = null;
            var bestDist = float.MaxValue;

            foreach (var crate in crates)
            {
                if (crate == null || !crate.IsValid || crate.Health <= 0) continue;

                float d = Vector3.Distance(bot.Position, crate.Position);
                if (d < bestDist)
                {
                    bestDist = d;
                    best = crate;
                }
            }

            return best ?? crates.FirstOrDefault();
        }

        private Vector3? GetLookAtPosition(BotState state)
        {
            if (GlobalVars.CurTime < state.AbilityPressUntil && state.AbilityAimOverride.HasValue)
                return state.AbilityAimOverride;

            // Use aimTarget directly (which switches between threatTarget, anchorTarget, or crates)
            var target = state.aimTarget;

            if (target == null || !target.IsValid)
                target = state.anchorTarget;

            if (target == null || !target.IsValid)
                return null;

            float now = GlobalVars.CurTime;
            if (state.AimPartTargetHandle != target.EntityHandle || now >= state.NextAimPartRollTime)
            {
                state.AimPartTargetHandle = target.EntityHandle;
                state.AimAtHead = Random.Shared.NextSingle() * 100f < Math.Clamp(HeadAimPercent, 0f, 100f);
                state.NextAimPartRollTime = now + 1f;
            }

            if (target.Collision != null)
            {
                var mins = target.Collision.WorldMins;
                var maxs = target.Collision.WorldMaxs;
                if (!state.AimAtHead)
                    return (mins + maxs) * 0.5f;

                if (target is CCitadelPlayerPawn pawn)
                    return pawn.EyePosition;

                float height = maxs.Z - mins.Z;
                return new Vector3((mins.X + maxs.X) * 0.5f, (mins.Y + maxs.Y) * 0.5f,
                    maxs.Z - MathF.Max(1f, height * 0.1f));
            }

            return target.Position + new Vector3(0, 0, state.AimAtHead ? 70f : 40f);
        }

        private static string GetEntityDisplayName(CBaseEntity? ent)
        {
            if (ent == null || !ent.IsValid) return "None";
            string subName = ent.SubclassVData?.Name ?? ent.GetType().Name;
            if (subName.Contains('_'))
                subName = subName.Substring(subName.LastIndexOf('_') + 1);
            return subName;
        }

        private static string DescribeDamageSource(CBaseEntity? ent)
        {
            if (ent == null || !ent.IsValid) return "None";
            return $"{ent.DesignerName}/{ent.Classname} team={ent.TeamNum} handle={ent.EntityHandle}";
        }

        private void ForceAimAngles(CCitadelUserCmdPB cmd, CCitadelPlayerPawn bot, BotState state, Vector3 lookAt)
        {
            var aimTarget = state.aimTarget;
            if (aimTarget == null || !aimTarget.IsValid)
            {
                state.AimTargetHandle = 0;
                state.isAimingAtTarget = false;
            }
            else if (state.AimTargetHandle != aimTarget.EntityHandle)
            {
                state.AimTargetHandle = aimTarget.EntityHandle;
                state.isAimingAtTarget = false;
            }

            var toTarget = lookAt - bot.EyePosition;
            float dist2d = MathF.Sqrt(toTarget.X * toTarget.X + toTarget.Y * toTarget.Y);
            float pitch = -MathF.Atan2(toTarget.Z, dist2d) * (180f / MathF.PI);
            float yaw = MathF.Atan2(toTarget.Y, toTarget.X) * (180f / MathF.PI);

            var desiredAngles = new Vector3(pitch, yaw, 0f);
            float now = GlobalVars.CurTime;
            if (!state.HasSmoothedAimAngles)
            {
                state.SmoothedAimAngles = bot.ViewAngles;
                state.HasSmoothedAimAngles = true;
                float firstStep = MathF.Max(GlobalVars.FrameTime, GlobalVars.IntervalPerTick);
                state.LastAimUpdateTime = now - firstStep;
            }

            float smoothTime = MathF.Max(0f, AimSmoothTime);
            if (smoothTime <= 0f)
            {
                state.SmoothedAimAngles = desiredAngles;
            }
            else
            {
                float deltaTime = MathF.Max(0f, now - state.LastAimUpdateTime);
                if (deltaTime > 0f)
                {
                    float blend = 1f - MathF.Exp(-deltaTime / smoothTime);
                    float pitchDelta = MathF.IEEERemainder(desiredAngles.X - state.SmoothedAimAngles.X, 360f);
                    float yawDelta = MathF.IEEERemainder(desiredAngles.Y - state.SmoothedAimAngles.Y, 360f);
                    state.SmoothedAimAngles += new Vector3(pitchDelta * blend, yawDelta * blend, 0f);
                }
            }
            state.LastAimUpdateTime = now;

            float aimPitchError = MathF.Abs(MathF.IEEERemainder(desiredAngles.X - state.SmoothedAimAngles.X, 360f));
            float aimYawError = MathF.Abs(MathF.IEEERemainder(desiredAngles.Y - state.SmoothedAimAngles.Y, 360f));
            state.isAimingAtTarget = aimTarget != null && aimTarget.IsValid
                && aimPitchError <= MathF.Max(0f, AimTolerance)
                && aimYawError <= MathF.Max(0f, AimTolerance);

            var baseCmd = cmd.Base ??= new CBaseUserCmdPB();
            baseCmd.Viewangles = new CMsgQAngle
            {
                X = state.SmoothedAimAngles.X,
                Y = state.SmoothedAimAngles.Y,
                Z = 0f
            };
        }

        private static bool HasLineOfSight(CCitadelPlayerPawn bot, CBaseEntity target, Vector3 lookAt)
        {
            var trace = CGameTrace.Create();
            Trace.SimpleTrace(
                bot.EyePosition,
                lookAt,
                RayType_t.Line,
                RnQueryObjectSet.All,
                InteractionLayer.Solid,
                InteractionLayer.None,
                InteractionLayer.None,
                CollisionGroup.CitadelBullet,
                ref trace,
                filterEntity: bot,
                filterSecondEntity: target);

            return !trace.DidHit;
        }

        private void MoveToIfNeeded(CCitadelPlayerPawn bot, CCitadelPlayerBotNPCBrain brain, CBaseEntity target, BotState state, Vector3 targetPos, float dist)
        {
            string? reason = null;
            var brainStopped = false;

            if (!state.OrderIssued)
                reason = "no order yet";
            else if (state.FalseRun >= ArrivedFalseRun)
            {
                reason = $"brain has nowhere to go ({state.FalseRun} false in a row) but target is {dist:F0} away";
                brainStopped = true;
            }
            else if (Vector3.Distance(targetPos, state.LastGoal) > RepathGoalDrift)
                reason = "target moved";

            if (reason == null) return;

            var now = GlobalVars.CurTime;
            if (now - state.LastOrderTime < RepathMinInterval) return;
            state.LastOrderTime = now;

            var goal = Nav.GetNearestPoint(targetPos, bot);
            if (goal == null) return;

            brain.MoveTo(goal.Value);
            if (state.strafeTargetHandle != 0 && state.enemyStrafeGoal.HasValue
                && state.EnemyStrafeGoalStartedAt < 0f)
                state.EnemyStrafeGoalStartedAt = now;
            else if (state.mainState == BotMainState.Defending
                && (state.orderState == BotOrderState.PatrolLane || state.orderState == BotOrderState.Bodyguard)
                && state.PatrolGoalStartedAt < 0f)
                state.PatrolGoalStartedAt = now;
            state.OrderIssued = true;
            state.LastGoal = targetPos;
            state.FalseRun = 0;
            state.FailedOrderCount = 0;
            state.OrderCount++;
        }

        private static Vector3 GetRandomPatrolPosition(Vector3 guardianPosition, float radius)
        {
            return guardianPosition + GetRandomHorizontalDirection() * MathF.Max(0f, radius);
        }

        private void Log(string message, bool console = true)
        {
            var line = $"[{GlobalVars.CurTime:F2}] {message}";
            if (console) Console.WriteLine($"[Deadlocked] {line}");
        }

        [Command("ziplinetest", Description = "Toggle zipline lane-progress debug messages", ChatOnly = true)]
        public void CMD_ZiplineTest(Caller caller)
        {
            _laneProgressDebugEnabled = !_laneProgressDebugEnabled;
            if (_laneProgressDebugEnabled)
                StartLaneProgressReporting();
            else
                StopLaneProgressReporting();

            caller.Reply($"Zipline progress debug is now {(_laneProgressDebugEnabled ? "ON" : "OFF")}.");
        }

        [Command("hi", Description = "Debug message")]
        public void CMD_Hi(Caller caller)
        {
            var pawn = caller.Player?.GetHeroPawn();
            if (pawn == null || !pawn.IsValid || caller.Player == null) return;

            var msg = new CCitadelUserMsg_HudGameAnnouncement
            {
                TitleLocstring = "HI",
                DescriptionLocstring = "Yes, the plugin is working."
            };
            NetMessages.Send(msg, RecipientFilter.Single(caller.Player.Slot));
        }

        [Command("lookline", Description = "Toggle debug lines showing where each bot is looking")]
        public void CMD_LookLine(Caller caller)
        {
            _drawLookLines = !_drawLookLines;
            if (!_drawLookLines)
            {
                foreach (var state in _botStates.Values) RemoveLookLine(state);
            }
            caller.Reply($"Bot look lines are now {(_drawLookLines ? "ON" : "OFF")}.");
        }

        [Command("botdebug", Description = "Toggle bot debug visuals, e.g. botdebug outlines or status")]
        public void CMD_BotDebug(Caller caller, string feature)
        {
            if (string.Equals(feature, "outlines", StringComparison.OrdinalIgnoreCase))
            {
                bool enabled = _director.ToggleOutlines(_botStates);
                caller.Reply($"Bot crate and guardian outlines are now {(enabled ? "ON" : "OFF")}.");
                return;
            }

            if (string.Equals(feature, "status", StringComparison.OrdinalIgnoreCase))
            {
                bool enabled = ToggleBotStateText();
                caller.Reply($"Bot overhead status text is now {(enabled ? "ON" : "OFF")}.");
                return;
            }

            caller.Reply($"Unknown bot debug option '{feature}'. Available options: outlines, status.");
        }

        [Command("scan", Description = "Populates the breakables pool bots check for.")]
        public void CMD_Scan(Caller caller) {
            if (caller.Player == null) return;
            _director.RefreshBreakables();

            var msg = new CCitadelUserMsg_HudGameAnnouncement
            {
                TitleLocstring = "BREAKABLES SCANNED",
                DescriptionLocstring = $"Found {_director.BreakableCount} breakable(s)."
            };
            NetMessages.Send(msg, RecipientFilter.Single(caller.Player.Slot));
        }
    }
}
