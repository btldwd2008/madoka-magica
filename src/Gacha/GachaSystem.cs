using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using MadokaMagica.Data;
using MadokaMagica.Core;
using MadokaMagica.Growth;

namespace MadokaMagica.Gacha;

/// <summary>
/// 抽卡系统：卡池配置、保底机制、十连动画、历史记录、概率公示
/// </summary>
[GlobalClass]
public partial class GachaSystem : Node
{
    public static GachaSystem Instance { get; private set; }
    
    public event Action<GachaResult> OnDrawComplete;
    public event Action<string, int> OnPityChanged; // poolId, currentPity
    
    private readonly Dictionary<string, int> _pityCounters = new();
    private readonly Dictionary<string, int> _softPityCounters = new();
    private readonly RandomNumberGenerator _rng = new();
    
    public override void _Notification(int what)
    {
        if (what == NotificationSceneInstantiated)
        {
            Instance = this;
            ProcessMode = ProcessModeEnum.Always;
        }
    }
    
    public void Initialize()
    {
        LoadPityFromSave();
        GD.Print("[GachaSystem] 初始化完成");
    }
    
    private void LoadPityFromSave()
    {
        var save = SaveManager.Instance.CurrentSave;
        if (save?.GachaHistory != null)
        {
            foreach (var pool in GameData.Instance.AllGachaPools.Values)
            {
                if (!pool.IsPermanent) continue;
                
                var poolDraws = save.GachaHistory.Where(h => h.PoolId == pool.Id).ToList();
                int countSince5Star = 0;
                
                for (int i = poolDraws.Count - 1; i >= 0; i--)
                {
                    if (poolDraws[i].Rarity >= 5) break;
                    countSince5Star++;
                }
                
                _pityCounters[pool.Id] = countSince5Star;
                _softPityCounters[pool.Id] = Math.Max(0, countSince5Star - pool.SoftPityStart);
            }
        }
    }
    
    // ===== 单抽 =====
    
    public GachaResult Draw(string poolId)
    {
        var pool = GameData.Instance.GetGachaPool(poolId);
        if (pool == null) return null;
        
        // 检查货币
        if (!CanAfford(pool, 1)) return null;
        SpendCurrency(pool, 1);
        
        var result = PerformDraw(pool);
        RecordDraw(poolId, result);
        
        OnDrawComplete?.Invoke(result);
        return result;
    }
    
    // ===== 十连 =====
    
    public List<GachaResult> DrawTen(string poolId)
    {
        var pool = GameData.Instance.GetGachaPool(poolId);
        if (pool == null) return new List<GachaResult>();
        
        if (!CanAfford(pool, 10)) return new List<GachaResult>();
        SpendCurrency(pool, 10);
        
        var results = new List<GachaResult>();
        
        // 十连保底：至少 1 个 4 星以上
        bool has4Star = false;
        
        for (int i = 0; i < 10; i++)
        {
            var result = PerformDraw(pool, isTenPull: true, force4StarAt9: (i == 8 && !has4Star));
            results.Add(result);
            RecordDraw(poolId, result);
            
            if (result.Rarity >= 4) has4Star = true;
        }
        
        // 如果前 9 抽没有 4 星，第 10 抽强制 4 星（已在 force4StarAt9 处理）
        
        OnDrawComplete?.Invoke(results[0]); // 只触发一次，UI 自己处理列表
        EventBus.Instance.Emit("gacha_ten_complete", poolId, results);
        
        return results;
    }
    
    private GachaResult PerformDraw(GachaPoolData pool, bool isTenPull = false, bool force4StarAt9 = false)
    {
        // 计算当前保底
        int pity = _pityCounters.GetValueOrDefault(pool.Id, 0);
        int softPity = _softPityCounters.GetValueOrDefault(pool.Id, 0);
        
        // 概率计算
        float rate3 = 0f, rate4 = 0f, rate5 = 0f;
        
        if (pity >= pool.PityCount)
        {
            // 硬保底：必出 5 星
            rate5 = 1f;
        }
        else if (pity >= pool.SoftPityStart)
        {
            // 软保底：5 星概率递增
            float baseRate5 = GetBaseRate5(pool);
            float increasePerPull = (1f - baseRate5) / (pool.PityCount - pool.SoftPityStart);
            rate5 = baseRate5 + softPity * increasePerPull;
            rate4 = GetBaseRate4(pool);
            rate3 = 1f - rate4 - rate5;
        }
        else
        {
            // 正常概率
            rate5 = GetBaseRate5(pool);
            rate4 = GetBaseRate4(pool);
            rate3 = 1f - rate4 - rate5;
        }
        
        // UP 角色概率在基础 5 星中分配
        float upRate = pool.RateUpCharacters.Sum(r => r.Rate);
        float normal5Rate = rate5 * (1f - upRate);
        
        // 掷骰子
        float roll = _rng.Randf();
        float accum = 0f;
        
        int finalRarity;
        string finalItemId = "";
        string finalCharId = "";
        string finalFormId = "base";
        bool isNew = false;
        bool isRateUp = false;
        
        // 3 星
        accum += rate3;
        if (roll <= accum)
        {
            finalRarity = 3;
            finalItemId = PickItem(pool, 3);
        }
        else
        {
            // 4 星
            accum += rate4;
            if (roll <= accum || force4StarAt9)
            {
                finalRarity = 4;
                finalItemId = PickItem(pool, 4);
            }
            else
            {
                // 5 星
                finalRarity = 5;
                
                // 判断是否 UP
                float upRoll = _rng.Randf() * rate5;
                accum = 0f;
                
                foreach (var up in pool.RateUpCharacters)
                {
                    accum += up.Rate * rate5;
                    if (upRoll <= accum)
                    {
                        finalCharId = up.CharacterId;
                        finalFormId = up.FormId;
                        isRateUp = true;
                        break;
                    }
                }
                
                if (!isRateUp)
                {
                    // 非 UP 5 星
                    finalItemId = PickItem(pool, 5);
                }
            }
        }
        
        // 如果是角色，检查是否新获得
        if (!string.IsNullOrEmpty(finalCharId))
        {
            var save = SaveManager.Instance.CurrentSave;
            isNew = save?.Characters.ContainsKey(finalCharId) != true;
            
            if (isNew)
            {
                // 新角色：解锁
                UnlockCharacter(finalCharId, finalFormId);
            }
            else
            {
                // 重复角色：转化为碎片/羁绊经验
                ConvertDuplicate(finalCharId);
            }
        }
        else if (!string.IsNullOrEmpty(finalItemId))
        {
            // 物品直接给予
            SaveManager.Instance.AddItem(finalItemId, 1);
        }
        
        // 更新保底计数
        if (finalRarity >= 5)
        {
            _pityCounters[pool.Id] = 0;
            _softPityCounters[pool.Id] = 0;
        }
        else
        {
            _pityCounters[pool.Id] = _pityCounters.GetValueOrDefault(pool.Id, 0) + 1;
            if (_pityCounters[pool.Id] >= pool.SoftPityStart)
                _softPityCounters[pool.Id] = _pityCounters[pool.Id] - pool.SoftPityStart;
        }
        
        OnPityChanged?.Invoke(pool.Id, _pityCounters[pool.Id]);
        
        return new GachaResult
        {
            PoolId = pool.Id,
            ItemId = finalItemId,
            CharacterId = finalCharId,
            FormId = finalFormId,
            Rarity = finalRarity,
            IsNew = isNew,
            IsRateUp = isRateUp,
            PityCount = _pityCounters[pool.Id]
        };
    }
    
    private float GetBaseRate5(GachaPoolData pool)
    {
        // 从卡池物品中找 5 星基础概率
        var item5 = pool.Items.FirstOrDefault(i => i.Rarity == 5);
        return item5?.BaseRate ?? 0.006f; // 默认 0.6%
    }
    
    private float GetBaseRate4(GachaPoolData pool)
    {
        var item4 = pool.Items.FirstOrDefault(i => i.Rarity == 4);
        return item4?.BaseRate ?? 0.051f; // 默认 5.1%
    }
    
    private string PickItem(GachaPoolData pool, int rarity)
    {
        var candidates = pool.Items.Where(i => i.Rarity == rarity).ToList();
        if (candidates.Count == 0) return "";
        
        float totalRate = candidates.Sum(c => c.BaseRate);
        float roll = _rng.Randf() * totalRate;
        float accum = 0f;
        
        foreach (var item in candidates)
        {
            accum += item.BaseRate;
            if (roll <= accum) return item.ItemId;
        }
        
        return candidates[0].ItemId;
    }
    
    private bool CanAfford(GachaPoolData pool, int count)
    {
        int cost = count == 10 ? pool.TenCost : pool.SingleCost;
        return SaveManager.Instance.GetItemCount(pool.CostType) >= cost;
    }
    
    private void SpendCurrency(GachaPoolData pool, int count)
    {
        int cost = count == 10 ? pool.TenCost : pool.SingleCost;
        SaveManager.Instance.UseItem(pool.CostType, cost);
    }
    
    private void RecordDraw(string poolId, GachaResult result)
    {
        var save = SaveManager.Instance.CurrentSave;
        if (save == null) return;
        
        var record = new MadokaMagica.Data.GachaRecord
        {
            PoolId = poolId,
            CharacterId = result.CharacterId,
            FormId = result.FormId,
            Rarity = result.Rarity,
            IsNew = result.IsNew,
            Timestamp = DateTime.UtcNow.ToString("o")
        };
        
        save.GachaHistory.Add(record);
        
        // 限制历史记录数量
        if (save.GachaHistory.Count > 1000)
        {
            save.GachaHistory.RemoveRange(0, save.GachaHistory.Count - 1000);
        }
    }
    
    private void UnlockCharacter(string characterId, string formId)
    {
        var save = SaveManager.Instance.CurrentSave;
        if (save?.Characters.ContainsKey(characterId) == true) return;
        
        var charData = GameData.Instance.GetCharacter(characterId);
        if (charData == null) return;
        
        save.Characters[characterId] = new CharacterSaveData
        {
            CharacterId = characterId,
            FormId = formId,
            Level = 1,
            Exp = 0,
            Breakthrough = 0,
            SkillLevels = new Dictionary<string, int>(),
            BondLevel = 0,
            BondExp = 0,
            EquippedMemories = new List<string>(),
            IsUnlocked = true,
            UnlockedForms = new List<string> { formId, "base" }
        };
        
        // 加入队伍（如果有空位）
        var emptySlot = save.Party.Keys.FirstOrDefault(k => k.StartsWith("slot_") && save.Party[k] == null);
        if (emptySlot != null)
        {
            int slotNum = int.Parse(emptySlot.Replace("slot_", ""));
            save.Party[emptySlot] = new PartyMemberData { CharacterId = characterId, FormId = formId, Slot = slotNum };
        }
        
        // 标记全局解锁
        if (!SaveManager.Instance.GlobalData.UnlockedCharacters.Contains(characterId))
        {
            SaveManager.Instance.GlobalData.UnlockedCharacters.Add(characterId);
        }
        
        GD.Print($"[GachaSystem] 解锁新角色: {charData.Name}");
    }
    
    private void ConvertDuplicate(string characterId)
    {
        // 重复角色转化为：角色碎片(用于突破) + 羁绊经验
        SaveManager.Instance.AddItem($"shard_{characterId}", 5);
        GrowthSystem.Instance.GainBondExp(characterId, 50, "gacha_duplicate");
        
        GD.Print($"[GachaSystem] 重复角色转化: {characterId} -> 碎片x5 + 羁绊经验50");
    }
    
    // ===== 查询接口 =====
    
    public int GetPity(string poolId) => _pityCounters.GetValueOrDefault(poolId, 0);
    public int GetSoftPity(string poolId) => _softPityCounters.GetValueOrDefault(poolId, 0);
    
    public GachaPoolData GetPool(string poolId) => GameData.Instance.GetGachaPool(poolId);
    public List<GachaPoolData> GetAvailablePools() => GameData.Instance.AllGachaPools.Values
        .Where(p => p.IsPermanent || (DateTime.TryParse(p.StartTime, out var st) && DateTime.TryParse(p.EndTime, out var et) && DateTime.UtcNow >= st && DateTime.UtcNow <= et))
        .ToList();
    
    public List<MadokaMagica.Data.GachaRecord> GetHistory(string poolId = null, int limit = 50)
    {
        var save = SaveManager.Instance.CurrentSave;
        if (save?.GachaHistory == null) return new List<MadokaMagica.Data.GachaRecord>();
        
        var query = save.GachaHistory.AsEnumerable();
        if (!string.IsNullOrEmpty(poolId)) query = query.Where(h => h.PoolId == poolId);
        
        return query.OrderByDescending(h => h.Timestamp).Take(limit).ToList();
    }
    
    public GachaProbabilityInfo GetProbabilityInfo(string poolId)
    {
        var pool = GameData.Instance.GetGachaPool(poolId);
        if (pool == null) return null;
        
        return new GachaProbabilityInfo
        {
            PoolId = pool.Id,
            BaseRate3 = 1f - GetBaseRate4(pool) - GetBaseRate5(pool),
            BaseRate4 = GetBaseRate4(pool),
            BaseRate5 = GetBaseRate5(pool),
            SoftPityStart = pool.SoftPityStart,
            HardPity = pool.PityCount,
            RateUpCharacters = pool.RateUpCharacters.Select(r => new RateUpInfo
            {
                CharacterId = r.CharacterId,
                FormId = r.FormId,
                Rate = r.Rate,
                Name = GameData.Instance.GetCharacter(r.CharacterId)?.Name ?? r.CharacterId
            }).ToList()
        };
    }
}

// ===== 数据结构 =====

public class GachaResult
{
    public string PoolId { get; set; }
    public string ItemId { get; set; }
    public string CharacterId { get; set; }
    public string FormId { get; set; }
    public int Rarity { get; set; }
    public bool IsNew { get; set; }
    public bool IsRateUp { get; set; }
    public int PityCount { get; set; }
}

public class GachaProbabilityInfo
{
    public string PoolId { get; set; }
    public float BaseRate3 { get; set; }
    public float BaseRate4 { get; set; }
    public float BaseRate5 { get; set; }
    public int SoftPityStart { get; set; }
    public int HardPity { get; set; }
    public List<RateUpInfo> RateUpCharacters { get; set; } = new();
}

public class RateUpInfo
{
    public string CharacterId { get; set; }
    public string FormId { get; set; }
    public float Rate { get; set; }
    public string Name { get; set; }
}