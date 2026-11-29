using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using MadokaMagica.Data;
using MadokaMagica.Core;

namespace MadokaMagica.Growth;

/// <summary>
/// 角色成长系统：等级/经验、技能升级、突破(0-6)、形态切换、羁绊/好感度、记忆装备
/// </summary>
[GlobalClass]
public partial class GrowthSystem : Node
{
    public static GrowthSystem Instance { get; private set; }

    // 运行时角色数据
    private readonly Dictionary<string, UnitRuntimeData> _unitData = new();

    // 羁绊数据：characterId -> bondLevel
    private readonly Dictionary<string, int> _bondLevels = new();
    // 羁绊经验：characterId -> exp
    private readonly Dictionary<string, int> _bondExp = new();

    // 已解锁形态
    private readonly HashSet<string> _unlockedForms = new(); // "characterId_formId"
    // 已装备记忆：characterId -> List<memoryId>
    private readonly Dictionary<string, List<string>> _equippedMemories = new();

    public event Action<string, int> OnLevelUp;           // charId, newLevel
    public event Action<string, int> OnBreakthrough;      // charId, newBreakthrough
    public event Action<string, string> OnFormUnlocked;   // charId, formId
    public event Action<string, int> OnBondLevelUp;       // charId, newBondLevel
    public event Action<string, string> OnSkillUpgraded;  // charId, skillId

    public override void _Notification(int what)
    {
        if (what == NotificationSceneInstantiated)
        {
            Instance = this;
            ProcessMode = ProcessModeEnum.Always;
        }
    }

    /// <summary>
    /// 获取角色运行时数据（含计算后属性）
    /// </summary>
    public UnitRuntimeData GetUnitRuntimeData(string characterId)
    {
        if (!_unitData.TryGetValue(characterId, out var data))
        {
            data = CreateUnitRuntimeData(characterId);
            _unitData[characterId] = data;
        }
        return data;
    }

    /// <summary>
    /// 初始化/重建角色数据
    /// </summary>
    public UnitRuntimeData CreateUnitRuntimeData(string characterId)
    {
        var gameData = GameData.Instance;
        var charData = gameData.GetCharacter(characterId);
        if (charData == null) return null;

        // 默认形态：使用 character_forms.csv 中 is_default=true 的形态
        var defaultForm = gameData.AllCharacterForms.Values
            .FirstOrDefault(f => f.CharacterId == characterId && f.IsDefault)?.FormId ?? "base";
        var formData = gameData.GetCharacterForm(characterId, defaultForm)
            ?? gameData.GetCharacterForm(characterId, "base");

        var save = SaveManager.Instance.CurrentSave;
        var charSave = save?.Characters.GetValueOrDefault(characterId);
        int level = charSave?.Level ?? 1;
        int breakthrough = save?.Breakthroughs.GetValueOrDefault(characterId, 0) ?? 0;
        int bondLevel = _bondLevels.GetValueOrDefault(characterId, 1);

        var runtime = new UnitRuntimeData
        {
            CharacterId = characterId,
            Level = level,
            BreakthroughLevel = breakthrough,
            CurrentFormId = formData?.FormId ?? "base",
            CurrentExp = (int)(save?.CharacterExp.GetValueOrDefault(characterId, 0L) ?? 0L),
            BondLevel = bondLevel,
            BondExp = _bondExp.GetValueOrDefault(characterId, 0),
            EquippedSkills = save?.EquippedSkills.GetValueOrDefault(characterId, new List<string>()) ?? new List<string>(),
            EquippedMemories = _equippedMemories.GetValueOrDefault(characterId, new List<string>())
        };

        // 计算最终属性
        RecalculateStats(runtime, charData, formData);

        return runtime;
    }

    /// <summary>
    /// 重新计算属性（等级+突破+形态+羁绊+记忆）
    /// </summary>
    public void RecalculateStats(UnitRuntimeData runtime, CharacterData charData = null, CharacterFormData formData = null)
    {
        var gameData = GameData.Instance;
        charData ??= gameData.GetCharacter(runtime.CharacterId);
        formData ??= gameData.GetCharacterForm(runtime.CharacterId, runtime.CurrentFormId);

        if (charData == null || formData == null) return;

        var curve = gameData.GetGrowthCurve(charData.GrowthType);
        var baseStats = charData.BaseStats;
        var formMod = formData.StatModifiers;

        // 基础成长（等级）
        float levelMult = GetLevelStatMultiplier(runtime.Level, curve);
        // 突破成长
        float btMult = 1f + runtime.BreakthroughLevel * 0.15f;
        // 形态修正
        // 羁绊加成
        float bondMult = 1f + (runtime.BondLevel - 1) * 0.02f; // 每级 2%
        // 记忆加成
        var memoryBonus = CalculateMemoryBonuses(runtime.EquippedMemories);

        runtime.MaxHP = Mathf.RoundToInt(baseStats.HP * levelMult * btMult * formMod.HPMult * bondMult * memoryBonus.HPMult);
        runtime.MaxSP = Mathf.RoundToInt(baseStats.SP * levelMult * formMod.SPMult);
        runtime.ATK = Mathf.RoundToInt(baseStats.ATK * levelMult * btMult * formMod.ATKMult * bondMult * memoryBonus.ATKMult);
        runtime.DEF = Mathf.RoundToInt(baseStats.DEF * levelMult * btMult * formMod.DEFMult * bondMult * memoryBonus.DEFMult);
        runtime.MAG = Mathf.RoundToInt(baseStats.MAG * levelMult * btMult * formMod.MAGMult * bondMult * memoryBonus.MAGMult);
        runtime.MDF = Mathf.RoundToInt(baseStats.MDF * levelMult * btMult * formMod.MDFMult * bondMult * memoryBonus.MDFMult);
        runtime.SPD = Mathf.RoundToInt(baseStats.SPD * levelMult * formMod.SPDMult * bondMult * memoryBonus.SPDMult);
        runtime.CRT = baseStats.CRT * formMod.CRTMult * bondMult * memoryBonus.CRTMult;
        runtime.CDMG = baseStats.CDMG * formMod.CDMGMult * bondMult * memoryBonus.CDMGMult;

        // 确保最小值
        runtime.MaxHP = Math.Max(1, runtime.MaxHP);
        runtime.MaxSP = Math.Max(0, runtime.MaxSP);
    }

    private float GetLevelStatMultiplier(int level, GrowthCurve curve)
    {
        // 简化：每级 8% 成长，前 50 级线性，后减缓
        if (level <= 50)
            return 1f + (level - 1) * 0.08f;
        else
            return 1f + 49 * 0.08f + (level - 50) * 0.04f;
    }

    private MemoryBonus CalculateMemoryBonuses(List<string> memoryIds)
    {
        var bonus = new MemoryBonus();
        var gameData = GameData.Instance;

        foreach (var memId in memoryIds)
        {
            var mem = gameData.GetMemory(memId);
            if (mem == null) continue;

            // 解析 attribute_text 如 "ATK+10, DEF+5" 或 "HP+100, MAG+15"
            var parts = mem.AttributeText.Split(',');
            foreach (var part in parts)
            {
                var kv = part.Trim().Split('+');
                if (kv.Length != 2) continue;

                string stat = kv[0].Trim();
                if (!float.TryParse(kv[1].Trim().Replace("%", ""), out float val)) continue;

                bool isPercent = kv[1].Contains("%");
                float mult = isPercent ? (1f + val / 100f) : val; // 简化处理

                switch (stat.ToUpper())
                {
                    case "HP": bonus.HPMult *= mult; break;
                    case "ATK": bonus.ATKMult *= mult; break;
                    case "DEF": bonus.DEFMult *= mult; break;
                    case "MAG": bonus.MAGMult *= mult; break;
                    case "MDF": bonus.MDFMult *= mult; break;
                    case "SPD": bonus.SPDMult *= mult; break;
                    case "CRT": bonus.CRTMult *= mult; break;
                    case "CDMG": bonus.CDMGMult *= mult; break;
                }
            }
        }
        return bonus;
    }

    // ===== 经验/等级 =====

    /// <summary>
    /// 获得经验
    /// </summary>
    public bool GainExp(string characterId, int exp)
    {
        var runtime = GetUnitRuntimeData(characterId);
        if (runtime == null) return false;

        int oldLevel = runtime.Level;
        runtime.CurrentExp += exp;

        // 计算升级
        while (runtime.CurrentExp >= GetRequiredExp(runtime.Level, runtime))
        {
            runtime.CurrentExp -= GetRequiredExp(runtime.Level, runtime);
            runtime.Level++;
            OnLevelUp?.Invoke(characterId, runtime.Level);
            GD.Print($"[Growth] {characterId} 升级: Lv.{oldLevel} -> Lv.{runtime.Level}");

            // 升级奖励：技能点等
            GainSkillPoint(characterId, 1);
        }

        if (runtime.Level != oldLevel)
        {
            RecalculateStats(runtime);
            SaveRuntimeData(characterId);
        }

        return runtime.Level > oldLevel;
    }

    /// <summary>
    /// 升级所需经验
    /// </summary>
    public int GetRequiredExp(int currentLevel, UnitRuntimeData runtime)
    {
        var gameData = GameData.Instance;
        var charData = gameData.GetCharacter(runtime.CharacterId);
        var curve = gameData.GetGrowthCurve(charData.GrowthType);

        // 基础经验曲线
        int baseExp = 100;
        if (currentLevel <= 10) baseExp = 50 + currentLevel * 30;
        else if (currentLevel <= 30) baseExp = 350 + (currentLevel - 10) * 80;
        else if (currentLevel <= 60) baseExp = 1950 + (currentLevel - 30) * 150;
        else if (currentLevel <= 80) baseExp = 6450 + (currentLevel - 60) * 300;
        else baseExp = 12450 + (currentLevel - 80) * 500;

        // 突破等级修正
        float btMult = 1f + runtime.BreakthroughLevel * 0.2f;

        return Mathf.RoundToInt(baseExp * btMult);
    }

    // ===== 突破 (0-6阶) =====

    /// <summary>
    /// 尝试突破
    /// </summary>
    public bool TryBreakthrough(string characterId)
    {
        var runtime = GetUnitRuntimeData(characterId);
        var charData = GameData.Instance.GetCharacter(characterId);
        if (runtime == null || charData == null) return false;

        if (runtime.BreakthroughLevel >= 6) return false; // 已满突
        if (runtime.Level < GetBreakthroughRequiredLevel(runtime.BreakthroughLevel)) return false;

        // 检查材料
        var requiredMaterials = GetBreakthroughMaterials(charData.Element, runtime.BreakthroughLevel + 1);
        var saveManager = SaveManager.Instance;
        var save = saveManager.CurrentSave;
        if (save == null) return false;

        foreach (var mat in requiredMaterials)
        {
            if (saveManager.GetItemCount(mat.Key) < mat.Value) return false;
        }

        // 扣除材料
        foreach (var mat in requiredMaterials)
        {
            saveManager.UseItem(mat.Key, mat.Value);
        }

        // 突破成功
        runtime.BreakthroughLevel++;
        OnBreakthrough?.Invoke(characterId, runtime.BreakthroughLevel);
        GD.Print($"[Growth] {characterId} 突破: {runtime.BreakthroughLevel}阶");

        // 突破奖励：解锁新技能槽/属性加成
        UnlockBreakthroughRewards(characterId, runtime.BreakthroughLevel);

        RecalculateStats(runtime);
        SaveRuntimeData(characterId);
        return true;
    }

    private int GetBreakthroughRequiredLevel(int targetBreakthrough)
    {
        // 0->1: Lv20, 1->2: Lv30, 2->3: Lv40, 3->4: Lv50, 4->5: Lv60, 5->6: Lv70
        return 20 + targetBreakthrough * 10;
    }

    private Dictionary<string, int> GetBreakthroughMaterials(string element, int targetBt)
    {
        var mats = new Dictionary<string, int>();
        string elemMat = $"break_{element.ToLower()}";
        mats[elemMat] = targetBt * 2;
        mats["break_all"] = targetBt;
        mats["grief_seed"] = targetBt;
        return mats;
    }

    private void UnlockBreakthroughRewards(string characterId, int btLevel)
    {
        var runtime = GetUnitRuntimeData(characterId);
        // 每突破 2 阶解锁一个额外技能槽
        if (btLevel % 2 == 0)
        {
            runtime.MaxEquippedSkills++;
            GD.Print($"[Growth] {characterId} 解锁第 {runtime.MaxEquippedSkills} 个技能槽");
        }
    }

    // ===== 技能升级 =====

    private readonly Dictionary<string, Dictionary<string, int>> _skillLevels = new(); // charId -> skillId -> level

    public int GetSkillLevel(string characterId, string skillId)
    {
        return _skillLevels.GetValueOrDefault(characterId, new Dictionary<string, int>()).GetValueOrDefault(skillId, 1);
    }

    public bool UpgradeSkill(string characterId, string skillId)
    {
        var runtime = GetUnitRuntimeData(characterId);
        if (runtime == null) return false;

        var gameData = GameData.Instance;
        var skill = gameData.GetSkill(skillId);
        if (skill == null) return false;

        int currentLevel = GetSkillLevel(characterId, skillId);
        if (currentLevel >= skill.MaxLevel) return false;

        // 检查技能书
        string bookId = $"skill_book_{Math.Min(currentLevel, 5)}";
        var saveManager = SaveManager.Instance;
        var save = saveManager.CurrentSave;
        if (save == null || saveManager.GetItemCount(bookId) < 1) return false;

        saveManager.UseItem(bookId, 1);

        _skillLevels[characterId][skillId] = currentLevel + 1;
        OnSkillUpgraded?.Invoke(characterId, skillId);
        GD.Print($"[Growth] {characterId} 技能 {skillId} 升级: Lv.{currentLevel} -> Lv.{currentLevel + 1}");

        SaveRuntimeData(characterId);
        return true;
    }

    private void GainSkillPoint(string characterId, int points)
    {
        // 技能点系统可后续扩展
    }

    // ===== 形态切换 =====

    public List<string> GetAvailableForms(string characterId)
    {
        var forms = new List<string>();
        var charData = GameData.Instance.GetCharacter(characterId);
        if (charData == null) return forms;

        var runtime = GetUnitRuntimeData(characterId);
        var allForms = GameData.Instance.AllCharacterForms.Values
            .Where(f => f.CharacterId == characterId)
            .ToList();

        foreach (var form in allForms)
        {
            if (CheckUnlockCondition(form.UnlockCondition, runtime))
                forms.Add(form.FormId);
        }
        return forms;
    }

    public bool ChangeForm(string characterId, string formId)
    {
        var runtime = GetUnitRuntimeData(characterId);
        if (runtime == null) return false;

        if (!GetAvailableForms(characterId).Contains(formId)) return false;

        runtime.CurrentFormId = formId;
        var formData = GameData.Instance.GetCharacterForm(characterId, formId);

        // 更新装备技能
        if (formData != null)
        {
            runtime.EquippedSkills = formData.Skills.Take(runtime.MaxEquippedSkills).ToList();
        }

        RecalculateStats(runtime);
        SaveRuntimeData(characterId);
        GD.Print($"[Growth] {characterId} 切换形态: {formId}");
        return true;
    }

    private bool CheckUnlockCondition(string condition, UnitRuntimeData runtime)
    {
        if (string.IsNullOrEmpty(condition)) return true;

        // 格式: "level:30", "breakthrough:2", "bond:5", "story:walpurgis", "item:xxx:10"
        var parts = condition.Split(';');
        foreach (var part in parts)
        {
            var kv = part.Split(':');
            if (kv.Length < 2) continue;

            bool met = kv[0].ToLower() switch
            {
                "level" => runtime.Level >= int.Parse(kv[1]),
                "breakthrough" => runtime.BreakthroughLevel >= int.Parse(kv[1]),
                "bond" => runtime.BondLevel >= int.Parse(kv[1]),
                "story" => SaveManager.Instance.CurrentSave?.StoryFlags.GetValueOrDefault<string, int>(kv[1], 0) != 0,
                "item" => SaveManager.Instance.GetItemCount(kv[1]) >= int.Parse(kv[2]),
                "form" => _unlockedForms.Contains($"{runtime.CharacterId}_{kv[1]}"),
                _ => true
            };

            if (!met) return false;
        }
        return true;
    }

    // ===== 羁绊/好感度 =====

    public int GetBondLevel(string characterId) => _bondLevels.GetValueOrDefault(characterId, 1);
    public int GetBondExp(string characterId) => _bondExp.GetValueOrDefault(characterId, 0);

    public bool GainBondExp(string characterId, int exp, string source = "battle")
    {
        if (!_bondLevels.ContainsKey(characterId)) _bondLevels[characterId] = 1;
        if (!_bondExp.ContainsKey(characterId)) _bondExp[characterId] = 0;

        int oldLevel = _bondLevels[characterId];
        _bondExp[characterId] += exp;

        // 羁绊经验曲线
        while (_bondExp[characterId] >= GetRequiredBondExp(_bondLevels[characterId]))
        {
            _bondExp[characterId] -= GetRequiredBondExp(_bondLevels[characterId]);
            _bondLevels[characterId]++;
            OnBondLevelUp?.Invoke(characterId, _bondLevels[characterId]);
            GD.Print($"[Growth] {characterId} 羁绊升级: Lv.{oldLevel} -> Lv.{_bondLevels[characterId]}");

            // 羁绊奖励
            GrantBondRewards(characterId, _bondLevels[characterId]);
        }

        // 同步到运行时数据
        var runtime = GetUnitRuntimeData(characterId);
        if (runtime != null)
        {
            runtime.BondLevel = _bondLevels[characterId];
            runtime.BondExp = _bondExp[characterId];
            RecalculateStats(runtime);
            SaveRuntimeData(characterId);
        }

        return _bondLevels[characterId] > oldLevel;
    }

    private int GetRequiredBondExp(int level)
    {
        return level switch
        {
            1 => 100,
            2 => 300,
            3 => 600,
            4 => 1000,
            5 => 1500,
            6 => 2100,
            7 => 2800,
            8 => 3600,
            9 => 4500,
            10 => 5500,
            _ => 5500 + (level - 10) * 1000
        };
    }

    private void GrantBondRewards(string characterId, int level)
    {
        var saveManager = SaveManager.Instance;
        var save = saveManager.CurrentSave;
        if (save == null) return;

        // 特定等级奖励
        switch (level)
        {
            case 3: saveManager.AddItem($"mem_{characterId}_1", 1); break; // 角色记忆1
            case 5: saveManager.AddItem($"gift_{characterId}_special", 1); break; // 专属礼物
            case 6: saveManager.AddItem($"mem_{characterId}_2", 1); break; // 角色记忆2
            case 8: saveManager.AddItem($"mem_bond_{characterId}_other", 1); break; // 羁绊记忆
            case 10: saveManager.AddItem($"mem_{characterId}_3", 1); saveManager.AddItem($"cg_bond_{characterId}", 1); break; // 终极记忆+CG
        }
    }

    // ===== 记忆装备 =====

    public bool EquipMemory(string characterId, string memoryId)
    {
        var runtime = GetUnitRuntimeData(characterId);
        if (runtime == null) return false;

        var gameData = GameData.Instance;
        var mem = gameData.GetMemory(memoryId);
        if (mem == null) return false;

        // 检查是否拥有
        var save = SaveManager.Instance.CurrentSave;
        if (save == null || !save.OwnedMemories.Contains(memoryId)) return false;

        // 检查槽位（羁绊等级决定槽位数）
        int maxSlots = 1 + runtime.BondLevel / 3; // Lv1-2:1, Lv3-5:2, Lv6-8:3, Lv9-10:4
        if (runtime.EquippedMemories.Count >= maxSlots) return false;

        if (runtime.EquippedMemories.Contains(memoryId)) return false;

        runtime.EquippedMemories.Add(memoryId);
        RecalculateStats(runtime);
        SaveRuntimeData(characterId);
        GD.Print($"[Growth] {characterId} 装备记忆: {memoryId}");
        return true;
    }

    public bool UnequipMemory(string characterId, string memoryId)
    {
        var runtime = GetUnitRuntimeData(characterId);
        if (runtime == null) return false;

        if (runtime.EquippedMemories.Remove(memoryId))
        {
            RecalculateStats(runtime);
            SaveRuntimeData(characterId);
            return true;
        }
        return false;
    }

    // ===== 礼物赠送 =====

    public bool GiveGift(string characterId, string itemId, int count = 1)
    {
        var charData = GameData.Instance.GetCharacter(characterId);
        var itemData = GameData.Instance.GetItem(itemId);
        if (charData == null || itemData == null || itemData.Type != ItemType.Gift) return false;

        var saveManager = SaveManager.Instance;
        var save = saveManager.CurrentSave;
        if (save == null || saveManager.GetItemCount(itemId) < count) return false;

        saveManager.UseItem(itemId, count);

        // 计算好感度
        int bondGain = itemData.Rarity * 10; // 基础值
        if (charData.GiftLikeQuote.Contains(itemId) || itemId.Contains(characterId))
            bondGain *= 2; // 喜欢的礼物双倍
        else if (charData.GiftDislikeQuote.Contains(itemId))
            bondGain = bondGain / 2; // 讨厌的减半

        GainBondExp(characterId, bondGain * count, "gift");
        GD.Print($"[Growth] 赠送 {itemId} x{count} 给 {characterId}, 羁绊+{bondGain * count}");

        // 播放语音/反应
        AudioManager.Instance.PlayVoice($"res://assets/audio/voice/{characterId}_gift_like.ogg");
        return true;
    }

    // ===== 持久化 =====

    public void SaveRuntimeData(string characterId)
    {
        var runtime = GetUnitRuntimeData(characterId);
        var save = SaveManager.Instance.CurrentSave;
        if (save == null || runtime == null) return;

        if (save.Characters.TryGetValue(characterId, out var charSave))
        {
            charSave.Level = runtime.Level;
            charSave.Exp = runtime.CurrentExp;
            charSave.Breakthrough = runtime.BreakthroughLevel;
            charSave.FormId = runtime.CurrentFormId;
            charSave.SkillLevels = runtime.EquippedSkills.ToDictionary(s => s, s => 1);
        }
        save.CharacterExp[characterId] = runtime.CurrentExp;
        save.Breakthroughs[characterId] = runtime.BreakthroughLevel;
        save.CurrentForms[characterId] = runtime.CurrentFormId;
        save.EquippedSkills[characterId] = runtime.EquippedSkills;
        // 羁绊/记忆在 GlobalSave 中单独存
    }

    public void LoadAllFromSave()
    {
        var save = SaveManager.Instance.CurrentSave;
        if (save == null) return;

        _bondLevels.Clear();
        _bondExp.Clear();
        _skillLevels.Clear();
        _equippedMemories.Clear();
        _unlockedForms.Clear();

        foreach (var kv in save.BondLevels) _bondLevels[kv.Key] = kv.Value;
        foreach (var kv in save.BondExp) _bondExp[kv.Key] = (int)kv.Value;
        foreach (var kv in save.SkillLevels) _skillLevels[kv.Key] = kv.Value;
        foreach (var kv in save.EquippedMemories) _equippedMemories[kv.Key] = kv.Value;
        foreach (var form in save.UnlockedForms) _unlockedForms.Add(form);

        // 重建所有角色运行时数据
        _unitData.Clear();
        foreach (var charId in save.Characters.Keys)
        {
            CreateUnitRuntimeData(charId);
        }
    }

    // ===== 查询接口 =====

    public Dictionary<string, UnitRuntimeData> AllUnits => _unitData;

    public UnitRuntimeData GetOrCreateUnit(string characterId)
    {
        if (!_unitData.ContainsKey(characterId))
            CreateUnitRuntimeData(characterId);
        return _unitData[characterId];
    }
}

// ===== 数据结构 =====

public class UnitRuntimeData
{
    public string CharacterId { get; set; }
    public int Level { get; set; } = 1;
    public int CurrentExp { get; set; } = 0;
    public int BreakthroughLevel { get; set; } = 0;
    public string CurrentFormId { get; set; } = "base";
    public int MaxEquippedSkills { get; set; } = 3;

    // 羁绊
    public int BondLevel { get; set; } = 1;
    public int BondExp { get; set; } = 0;

    // 装备
    public List<string> EquippedSkills { get; set; } = new();
    public List<string> EquippedMemories { get; set; } = new();

    // 计算后属性
    public int MaxHP { get; set; }
    public int MaxSP { get; set; }
    public int ATK { get; set; }
    public int DEF { get; set; }
    public int MAG { get; set; }
    public int MDF { get; set; }
    public int SPD { get; set; }
    public float CRT { get; set; }
    public float CDMG { get; set; }

    // 语音
    public List<string> VoiceLines { get; set; } = new();
}

public class MemoryBonus
{
    public float HPMult { get; set; } = 1f;
    public float SPMult { get; set; } = 1f;
    public float ATKMult { get; set; } = 1f;
    public float DEFMult { get; set; } = 1f;
    public float MAGMult { get; set; } = 1f;
    public float MDFMult { get; set; } = 1f;
    public float SPDMult { get; set; } = 1f;
    public float CRTMult { get; set; } = 1f;
    public float CDMGMult { get; set; } = 1f;
}