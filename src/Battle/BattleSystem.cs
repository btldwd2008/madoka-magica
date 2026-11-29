using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MadokaMagica.Data;
using MadokaMagica.Core;
using MadokaMagica.Growth;

namespace MadokaMagica.Battle;

/// <summary>
/// 回合制卡牌战斗系统（AnimatedSprite2D 兼容模式，无 Spine 依赖）
/// </summary>
[GlobalClass]
public partial class BattleSystem : Node
{
    public static BattleSystem Instance { get; private set; }

    public enum BattlePhase { Preparation, PlayerTurn, EnemyTurn, SkillTargeting, SkillAnimation, Reward, End }
    public enum BattleResult { None, Victory, Defeat, Escape }

    // 运行时战斗数据
    public BattlePhase CurrentPhase { get; private set; } = BattlePhase.Preparation;
    public BattleResult Result { get; private set; } = BattleResult.None;

    public List<BattleUnit> PlayerUnits { get; private set; } = new();
    public List<BattleUnit> EnemyUnits { get; private set; } = new();
    public List<BattleUnit> AllUnits => new List<BattleUnit>(PlayerUnits).Concat(EnemyUnits).ToList();

    public int CurrentTurn { get; private set; } = 0;
    public int CurrentActionIndex { get; private set; } = 0;
    public BattleUnit ActiveUnit => AllUnits.Count > CurrentActionIndex ? AllUnits[CurrentActionIndex] : null;

    public int PlayerSP { get; private set; } = 3;
    public int MaxPlayerSP => 5;
    public float PlayerEnergy { get; private set; } = 0f;
    public float MaxPlayerEnergy => 100f;

    public int EnemySP { get; private set; } = 0;
    public int EnemyEnergy { get; private set; } = 0;

    public List<SkillCardData> HandCards { get; private set; } = new();
    public List<SkillCardData> DiscardPile { get; private set; } = new();
    public List<SkillCardData> DrawPile { get; private set; } = new();

    public event Action<BattlePhase> OnPhaseChanged;
    public event Action<BattleUnit, int, int> OnUnitHPChanged;
    public event Action<BattleUnit, string> OnUnitAnimationTrigger;
    public event Action<BattleUnit, SkillData, List<BattleUnit>> OnSkillExecuted;
    public event Action<BattleResult, Dictionary<string, int>> OnBattleEnded;
    public event Action<string> OnBattleLog;

    private BattleRewards _pendingRewards;
    private Random _rng = new Random();
    private bool _isAutoBattle = false;

    public override void _Notification(int what)
    {
        if (what == NotificationSceneInstantiated)
        {
            Instance = this;
            ProcessMode = ProcessModeEnum.Always;
        }
    }

    /// <summary>
    /// 初始化战斗
    /// </summary>
    public async Task InitializeBattle(string mapId, string nodeId, List<string> partyCharacterIds)
    {
        GD.Print($"[BattleSystem] 初始化战斗: Map={mapId}, Node={nodeId}");
        Log($"开始战斗: {mapId}-{nodeId}");

        // 重置状态
        CurrentPhase = BattlePhase.Preparation;
        Result = BattleResult.None;
        CurrentTurn = 0;
        CurrentActionIndex = 0;
        PlayerSP = 3;
        PlayerEnergy = 0f;
        EnemySP = 0;
        EnemyEnergy = 0;
        HandCards.Clear();
        DiscardPile.Clear();
        DrawPile.Clear();
        PlayerUnits.Clear();
        EnemyUnits.Clear();
        _pendingRewards = null;

        // 加载玩家单位
        var growth = GrowthSystem.Instance;
        var gameData = GameData.Instance;

        foreach (var charId in partyCharacterIds)
        {
            var runtime = growth.GetUnitRuntimeData(charId);
            if (runtime == null) continue;

            var charData = gameData.GetCharacter(charId);
            var formData = gameData.GetCharacterForm(charId, runtime.CurrentFormId);

            var unit = new BattleUnit
            {
                UnitId = charId,
                DisplayName = charData.Name,
                IsPlayer = true,
                MaxHP = runtime.MaxHP,
                CurrentHP = runtime.MaxHP,
                MaxSP = runtime.MaxSP,
                CurrentSP = runtime.MaxSP,
                ATK = runtime.ATK,
                DEF = runtime.DEF,
                MAG = runtime.MAG,
                MDF = runtime.MDF,
                SPD = runtime.SPD,
                CRT = runtime.CRT,
                CDMG = runtime.CDMG,
                Element = charData.Element,
                PortraitPath = formData.PortraitBase,
                Skills = runtime.EquippedSkills.Select(s => gameData.GetSkill(s)).Where(s => s != null).ToList(),
                UltimateSkillId = formData.Ultimate,
                PassiveIds = formData.Passives,
                AnimIdle = "idle",
                AnimAttack = "attack",
                AnimSkill = "skill",
                AnimUlt = "ultimate",
                AnimHit = "hit",
                AnimDead = "dead",
                AnimWin = "win"
            };
            PlayerUnits.Add(unit);
        }

        // 加载敌人编组
        var nodeData = gameData.GetMapNode(nodeId);
        if (nodeData != null && !string.IsNullOrEmpty(nodeData.EncounterTableId))
        {
            var encounters = gameData.GetEncounterTable(nodeData.EncounterTableId);
            if (encounters.Count > 0)
            {
                // 简单选第一个（实际应按权重随机）
                var encounter = encounters[0];
                var group = gameData.GetEnemyGroup(encounter.EnemyGroupId);
                if (group != null)
                {
                    int level = encounter.MinLevel;
                    foreach (var entry in group.Enemies)
                    {
                        var enemyData = gameData.GetEnemy(entry.EnemyId);
                        if (enemyData == null) continue;

                        for (int i = 0; i < entry.Count; i++)
                        {
                            var unit = CreateEnemyUnit(enemyData, entry.Level, i);
                            EnemyUnits.Add(unit);
                        }
                    }

                    // 设置战斗 BGM/背景
                    AudioManager.Instance.PlayBGM(group.BackgroundMusic);
                }
            }
        }

        // 初始化行动顺序（按 SPD 排序）
        SortActionOrder();

        // 初始手牌
        DrawInitialHand(5);

        // 切换到玩家回合
        await ChangePhase(BattlePhase.PlayerTurn);
    }

    private BattleUnit CreateEnemyUnit(EnemyData data, int level, int index)
    {
        // 简易等级成长
        float mult = 1f + (level - 1) * 0.1f;
        var sizeMult = data.Size switch
        {
            EnemySize.Small => 0.8f,
            EnemySize.Medium => 1.0f,
            EnemySize.Large => 1.3f,
            EnemySize.Huge => 1.6f,
            _ => 1f
        };
        mult *= sizeMult;

        return new BattleUnit
        {
            UnitId = $"{data.Id}_{index}",
            DisplayName = data.Name,
            IsPlayer = false,
            MaxHP = Mathf.RoundToInt(data.BaseStats.HP * mult),
            CurrentHP = Mathf.RoundToInt(data.BaseStats.HP * mult),
            MaxSP = data.BaseStats.SP,
            CurrentSP = data.BaseStats.SP,
            ATK = Mathf.RoundToInt(data.BaseStats.ATK * mult),
            DEF = Mathf.RoundToInt(data.BaseStats.DEF * mult),
            MAG = Mathf.RoundToInt(data.BaseStats.MAG * mult),
            MDF = Mathf.RoundToInt(data.BaseStats.MDF * mult),
            SPD = Mathf.RoundToInt(data.BaseStats.SPD * mult),
            CRT = data.BaseStats.CRT,
            CDMG = data.BaseStats.CDMG,
            Element = data.Element,
            PortraitPath = data.PortraitBase,
            Skills = data.Skills.Select(s => GameData.Instance.GetSkill(s)).Where(s => s != null).ToList(),
            UltimateSkillId = data.Ultimate,
            PassiveIds = data.Passives,
            AIPattern = data.AIPattern,
            DropTable = data.DropTable,
            AnimIdle = "idle",
            AnimAttack = "attack",
            AnimSkill = "skill",
            AnimUlt = "ultimate",
            AnimHit = "hit",
            AnimDead = "dead"
        };
    }

    private void SortActionOrder()
    {
        AllUnits.Sort((a, b) => b.SPD.CompareTo(a.SPD));
        CurrentActionIndex = 0;
    }

    private void DrawInitialHand(int count)
    {
        // 从队伍所有技能构建牌库
        var allSkills = new List<SkillData>();
        foreach (var unit in PlayerUnits)
        {
            allSkills.AddRange(unit.Skills);
        }
        DrawPile = allSkills.OrderBy(_ => _rng.Next()).Select(s => new SkillCardData { Skill = s, InstanceId = Guid.NewGuid().ToString() }).ToList();

        for (int i = 0; i < count && DrawPile.Count > 0; i++)
        {
            DrawCard();
        }
    }

    public void DrawCard(int count = 1)
    {
        for (int i = 0; i < count; i++)
        {
            if (DrawPile.Count == 0)
            {
                // 重洗弃牌堆
                if (DiscardPile.Count > 0)
                {
                    DrawPile = DiscardPile.OrderBy(_ => _rng.Next()).ToList();
                    DiscardPile.Clear();
                    Log("牌库耗尽，重洗弃牌堆");
                }
                else break;
            }

            if (DrawPile.Count > 0)
            {
                var card = DrawPile[0];
                DrawPile.RemoveAt(0);
                HandCards.Add(card);
            }
        }
    }

    public void DiscardCard(SkillCardData card)
    {
        HandCards.Remove(card);
        DiscardPile.Add(card);
    }

    public void ExhaustCard(SkillCardData card)
    {
        HandCards.Remove(card);
        // 移出游戏，不入弃牌堆
    }

    /// <summary>
    /// 切换阶段
    /// </summary>
    public async Task ChangePhase(BattlePhase newPhase)
    {
        CurrentPhase = newPhase;
        OnPhaseChanged?.Invoke(newPhase);
        GD.Print($"[BattleSystem] 阶段切换: {newPhase}");

        switch (newPhase)
        {
            case BattlePhase.PlayerTurn:
                StartPlayerTurn();
                break;
            case BattlePhase.EnemyTurn:
                await StartEnemyTurn();
                break;
            case BattlePhase.SkillTargeting:
                // 等待玩家选择目标
                break;
            case BattlePhase.SkillAnimation:
                // 动画播放中
                break;
            case BattlePhase.Reward:
                ShowRewards();
                break;
            case BattlePhase.End:
                EndBattle();
                break;
        }
    }

    private void StartPlayerTurn()
    {
        Log("=== 玩家回合 ===");
        PlayerSP = Math.Min(MaxPlayerSP, PlayerSP + 1); // 每回合恢复 1 SP
        PlayerEnergy = Math.Min(MaxPlayerEnergy, PlayerEnergy + 10f);

        // 抽 1 张牌
        DrawCard(1);

        // 检查是否自动战斗
        if (_isAutoBattle || Config.Instance.DefaultAutoBattle)
        {
            ExecuteAutoBattle();
        }
    }

    private async Task StartEnemyTurn()
    {
        Log("=== 敌人回合 ===");
        EnemySP = Math.Min(5, EnemySP + 1);
        EnemyEnergy = Math.Min(100, EnemyEnergy + 15);

        // 简单 AI：遍历所有敌人单位
        foreach (var enemy in EnemyUnits.Where(u => u.CurrentHP > 0))
        {
            if (PlayerUnits.All(u => u.CurrentHP <= 0)) break;

            await ExecuteEnemyAI(enemy);
            await Task.Delay(500); // 回合间隔
        }

        // 回合结束，下一轮
        CurrentTurn++;
        SortActionOrder();
        await ChangePhase(BattlePhase.PlayerTurn);
    }

    private async Task ExecuteEnemyAI(BattleUnit enemy)
    {
        var availableSkills = enemy.Skills.Where(s => s.CostType == CostType.SP && s.Cost <= EnemySP).ToList();
        if (availableSkills.Count == 0) return;

        var skill = availableSkills[_rng.Next(availableSkills.Count)];
        var targets = SelectTargetsForSkill(skill, enemy, false);

        if (targets.Count > 0)
        {
            EnemySP -= skill.Cost;
            await ExecuteSkill(enemy, skill, targets);
        }
    }

    private List<BattleUnit> SelectTargetsForSkill(SkillData skill, BattleUnit caster, bool isPlayer)
    {
        var candidates = isPlayer ? EnemyUnits : PlayerUnits;
        var alive = candidates.Where(u => u.CurrentHP > 0).ToList();
        if (alive.Count == 0) return new List<BattleUnit>();

        return skill.TargetType switch
        {
            TargetType.SingleEnemy => new List<BattleUnit> { alive[_rng.Next(alive.Count)] },
            TargetType.AllEnemies => alive,
            TargetType.RandomEnemies => alive.OrderBy(_ => _rng.Next()).Take(skill.TargetCount).ToList(),
            TargetType.SingleAlly => new List<BattleUnit> { alive[_rng.Next(alive.Count)] },
            TargetType.AllAllies => alive,
            TargetType.Self => new List<BattleUnit> { caster },
            _ => new List<BattleUnit> { alive[0] }
        };
    }

    /// <summary>
    /// 玩家使用技能
    /// </summary>
    public async Task UseSkill(string cardInstanceId, List<string> targetUnitIds)
    {
        if (CurrentPhase != BattlePhase.PlayerTurn && CurrentPhase != BattlePhase.SkillTargeting) return;

        var card = HandCards.FirstOrDefault(c => c.InstanceId == cardInstanceId);
        if (card == null) return;

        var skill = card.Skill;
        if (skill.CostType == CostType.SP && skill.Cost > PlayerSP) return;

        var targets = targetUnitIds.Select(id => AllUnits.FirstOrDefault(u => u.UnitId == id)).Where(u => u != null).ToList();
        if (targets.Count == 0) return;

        // 扣费
        if (skill.CostType == CostType.SP) PlayerSP -= skill.Cost;
        PlayerEnergy = Math.Min(MaxPlayerEnergy, PlayerEnergy + skill.EnergyGain);

        // 移出手牌
        DiscardCard(card);

        // 切换到动画阶段
        await ChangePhase(BattlePhase.SkillAnimation);
        await ExecuteSkill(ActiveUnit, skill, targets);
        await ChangePhase(BattlePhase.PlayerTurn);

        CheckBattleEnd();
    }

    /// <summary>
    /// 执行技能核心逻辑
    /// </summary>
    private async Task ExecuteSkill(BattleUnit caster, SkillData skill, List<BattleUnit> targets)
    {
        Log($"{caster.DisplayName} 使用 {skill.Name}");

        // 触发动画
        TriggerAnimation(caster, skill.AnimationTrigger);

        // 等待动画前摇
        await Task.Delay(300);

        foreach (var target in targets)
        {
            if (target.CurrentHP <= 0) continue;

            // 计算伤害/治疗
            float damage = CalculateDamage(caster, target, skill);
            bool isCrit = _rng.NextDouble() < (caster.CRT + skill.CritBonus);
            if (isCrit) damage *= (1f + caster.CDMG + skill.CritDmgBonus);

            // 属性克制
            float effectiveness = GetElementEffectiveness(skill.Element, target.Element);
            damage *= effectiveness;

            int finalDamage = Mathf.RoundToInt(damage);
            if (skill.HealMultiplier > 0)
            {
                // 治疗
                int heal = Mathf.RoundToInt(caster.MAG * skill.HealMultiplier);
                target.CurrentHP = Math.Min(target.MaxHP, target.CurrentHP + heal);
                OnUnitHPChanged?.Invoke(target, target.CurrentHP, target.MaxHP);
                Log($"{target.DisplayName} 恢复 {heal} HP");
            }
            else
            {
                // 伤害
                int actualDamage = Math.Max(1, finalDamage - (skill.Element == "physical" ? target.DEF : target.MDF));
                target.CurrentHP = Math.Max(0, target.CurrentHP - actualDamage);
                OnUnitHPChanged?.Invoke(target, target.CurrentHP, target.MaxHP);

                if (isCrit) Log($"暴击! ");
                Log($"{target.DisplayName} 受到 {actualDamage} 伤害 {(effectiveness > 1 ? "(弱点)" : effectiveness < 1 ? "(抗性)" : "")}");

                TriggerAnimation(target, "hit");
                if (target.CurrentHP <= 0)
                {
                    Log($"{target.DisplayName} 倒下!");
                    TriggerAnimation(target, "dead");
                }
            }

            // 应用 Buff/Debuff
            ApplyBuffs(target, skill.Buffs, caster);
            ApplyDebuffs(target, skill.Debuffs, caster);
        }

        // 奥义能量
        if (skill.Type == SkillType.Ultimate)
        {
            // 已在 UseSkill 中处理
        }

        OnSkillExecuted?.Invoke(caster, skill, targets);
    }

    private float CalculateDamage(BattleUnit caster, BattleUnit target, SkillData skill)
    {
        float baseStat = skill.ScalingStat switch
        {
            "ATK" => caster.ATK,
            "MAG" => caster.MAG,
            "SPD" => caster.SPD,
            _ => caster.ATK
        };

        return baseStat * skill.Multiplier;
    }

    private float GetElementEffectiveness(string attackElement, string defenseElement)
    {
        if (string.IsNullOrEmpty(attackElement) || string.IsNullOrEmpty(defenseElement)) return 1f;

        // 简化版克制表
        var effectiveness = new Dictionary<string, Dictionary<string, float>>
        {
            ["fire"] = new() { ["water"] = 0.5f, ["wind"] = 1.5f, ["ice"] = 1.5f },
            ["water"] = new() { ["fire"] = 1.5f, ["electric"] = 0.5f },
            ["wind"] = new() { ["fire"] = 0.5f, ["electric"] = 1.5f },
            ["light"] = new() { ["dark"] = 1.5f },
            ["dark"] = new() { ["light"] = 1.5f },
            ["holy"] = new() { ["curse"] = 1.5f },
            ["curse"] = new() { ["holy"] = 1.5f },
            ["physical"] = new() { }
        };

        if (effectiveness.TryGetValue(attackElement, out var map) && map.TryGetValue(defenseElement, out float mult))
            return mult;
        return 1f;
    }

    private void ApplyBuffs(BattleUnit target, List<SkillBuffData> buffs, BattleUnit caster)
    {
        foreach (var buff in buffs)
        {
            target.Buffs.Add(new BattleBuff
            {
                Id = buff.Id,
                Name = buff.Name,
                Duration = buff.Duration,
                StatModifiers = buff.StatModifiers,
                SourceId = caster.UnitId
            });
            Log($"{target.DisplayName} 获得增益: {buff.Name} ({buff.Duration}回合)");
        }
    }

    private void ApplyDebuffs(BattleUnit target, List<SkillDebuffData> debuffs, BattleUnit caster)
    {
        foreach (var debuff in debuffs)
        {
            if (_rng.NextDouble() > debuff.Chance) continue;

            target.Debuffs.Add(new BattleDebuff
            {
                Id = debuff.Id,
                Name = debuff.Name,
                Duration = debuff.Duration,
                Type = debuff.Type,
                StatModifiers = debuff.StatModifiers,
                SourceId = caster.UnitId
            });
            Log($"{target.DisplayName} 获得减益: {debuff.Name} ({debuff.Duration}回合)");
        }
    }

    private void TriggerAnimation(BattleUnit unit, string trigger)
    {
        if (string.IsNullOrEmpty(trigger)) return;
        OnUnitAnimationTrigger?.Invoke(unit, trigger);
    }

    private void CheckBattleEnd()
    {
        bool playerAlive = PlayerUnits.Any(u => u.CurrentHP > 0);
        bool enemyAlive = EnemyUnits.Any(u => u.CurrentHP > 0);

        if (!enemyAlive)
        {
            Result = BattleResult.Victory;
            _ = ChangePhase(BattlePhase.Reward);
        }
        else if (!playerAlive)
        {
            Result = BattleResult.Defeat;
            _ = ChangePhase(BattlePhase.End);
        }
    }

    private void ShowRewards()
    {
        Log("=== 战斗胜利 ===");
        _pendingRewards = CalculateRewards();
        Log($"获得经验: {_pendingRewards.Exp}, 金币: {_pendingRewards.Gold}, 魔力石: {_pendingRewards.MagicGem}");

        foreach (var drop in _pendingRewards.ItemDrops)
        {
            Log($"掉落: {drop.Key} x{drop.Value}");
            SaveManager.Instance.AddItem(drop.Key, drop.Value);
        }

        // 分配经验
        foreach (var unit in PlayerUnits.Where(u => u.CurrentHP > 0))
        {
            var charId = unit.UnitId;
            GrowthSystem.Instance.GainExp(charId, _pendingRewards.Exp);
        }

        AudioManager.Instance.PlaySE("battle_victory");
        _ = ChangePhase(BattlePhase.End);
    }

    private BattleRewards CalculateRewards()
    {
        var rewards = new BattleRewards();
        int baseExp = 50 + CurrentTurn * 10;
        int baseGold = 20 + CurrentTurn * 5;

        rewards.Exp = baseExp;
        rewards.Gold = baseGold;
        rewards.MagicGem = _rng.Next(0, 3);

        // 敌人掉落
        foreach (var enemy in EnemyUnits)
        {
            foreach (var drop in enemy.DropTable)
            {
                if (_rng.NextDouble() < drop.Rate)
                {
                    int count = _rng.Next(drop.MinCount, drop.MaxCount + 1);
                    if (rewards.ItemDrops.ContainsKey(drop.ItemId))
                        rewards.ItemDrops[drop.ItemId] += count;
                    else
                        rewards.ItemDrops[drop.ItemId] = count;
                }
            }
        }

        return rewards;
    }

    private void EndBattle()
    {
        OnBattleEnded?.Invoke(Result, _pendingRewards?.ItemDrops ?? new Dictionary<string, int>());
        Log($"战斗结束: {Result}");
    }

    /// <summary>
    /// 自动战斗逻辑
    /// </summary>
    public async void ExecuteAutoBattle()
    {
        _isAutoBattle = true;
        await Task.Delay(100);

        while (CurrentPhase == BattlePhase.PlayerTurn && Result == BattleResult.None)
        {
            if (HandCards.Count == 0) break;

            // 简单策略：优先使用能打出的最高伤害技能
            var playable = HandCards.Where(c => c.Skill.CostType != CostType.SP || c.Skill.Cost <= PlayerSP).ToList();
            if (playable.Count == 0) break;

            var card = playable.OrderByDescending(c => c.Skill.Multiplier).First();
            var targets = SelectTargetsForSkill(card.Skill, ActiveUnit, true);

            if (targets.Count > 0)
            {
                await UseSkill(card.InstanceId, targets.Select(t => t.UnitId).ToList());
            }
            else break;

            await Task.Delay(800 * (4 - Config.Instance.AutoBattleSpeed)); // 根据倍速调整
        }
    }

    public void SetAutoBattle(bool enabled)
    {
        _isAutoBattle = enabled;
        if (enabled && CurrentPhase == BattlePhase.PlayerTurn)
            ExecuteAutoBattle();
    }

    public void EndTurn()
    {
        if (CurrentPhase == BattlePhase.PlayerTurn)
        {
            _ = ChangePhase(BattlePhase.EnemyTurn);
        }
    }

    public BattleRewards GetPendingRewards() => _pendingRewards;

    private void Log(string msg)
    {
        GD.Print($"[Battle] {msg}");
        OnBattleLog?.Invoke(msg);
    }
}

// ===== 运行时数据结构 =====

public class BattleUnit
{
    public string UnitId { get; set; }
    public string DisplayName { get; set; }
    public bool IsPlayer { get; set; }

    public int MaxHP { get; set; }
    public int CurrentHP { get; set; }
    public int MaxSP { get; set; }
    public int CurrentSP { get; set; }

    public int ATK { get; set; }
    public int DEF { get; set; }
    public int MAG { get; set; }
    public int MDF { get; set; }
    public int SPD { get; set; }
    public float CRT { get; set; }
    public float CDMG { get; set; }

    public string Element { get; set; }
    public string PortraitPath { get; set; }

    public List<SkillData> Skills { get; set; } = new();
    public string UltimateSkillId { get; set; }
    public List<string> PassiveIds { get; set; } = new();

    public string AIPattern { get; set; }
    public List<DropEntry> DropTable { get; set; } = new();

    public List<BattleBuff> Buffs { get; set; } = new();
    public List<BattleDebuff> Debuffs { get; set; } = new();

    // 动画名（对应 AnimatedSprite2D 的 animation 名称）
    public string AnimIdle { get; set; } = "idle";
    public string AnimAttack { get; set; } = "attack";
    public string AnimSkill { get; set; } = "skill";
    public string AnimUlt { get; set; } = "ultimate";
    public string AnimHit { get; set; } = "hit";
    public string AnimDead { get; set; } = "dead";
    public string AnimWin { get; set; } = "win";
}

public class SkillCardData
{
    public SkillData Skill { get; set; }
    public string InstanceId { get; set; }
}

public class BattleBuff
{
    public string Id { get; set; }
    public string Name { get; set; }
    public int Duration { get; set; }
    public Dictionary<string, float> StatModifiers { get; set; } = new();
    public string SourceId { get; set; }
}

public class BattleDebuff
{
    public string Id { get; set; }
    public string Name { get; set; }
    public int Duration { get; set; }
    public DebuffType Type { get; set; }
    public Dictionary<string, float> StatModifiers { get; set; } = new();
    public string SourceId { get; set; }
}

public class BattleRewards
{
    public int Exp { get; set; }
    public int Gold { get; set; }
    public int MagicGem { get; set; }
    public Dictionary<string, int> ItemDrops { get; set; } = new();
    public Dictionary<string, int> Items => ItemDrops;
    public Dictionary<string, int> CharacterExp { get; set; } = new();
}