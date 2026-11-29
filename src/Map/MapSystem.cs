using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using MadokaMagica.Data;
using MadokaMagica.Core;
using MadokaMagica.Battle;

namespace MadokaMagica.Map;

/// <summary>
/// 地图系统：节点式地图、随机遇敌、掉落、奖励结算、节点解锁
/// </summary>
[GlobalClass]
public partial class MapSystem : Node
{
    public static MapSystem Instance { get; private set; }
    
    public MapData CurrentMap { get; private set; }
    public MapNodeData CurrentNode { get; private set; }
    public List<MapNodeData> VisitedNodes { get; private set; } = new();
    public List<MapNodeData> AvailableNodes { get; private set; } = new();
    public int CurrentActionPoints { get; private set; }
    public int MaxActionPoints { get; private set; } = 10;
    
    public event Action<MapNodeData> OnNodeReached;
    public event Action<MapEncounterResult> OnEncounter;
    public event Action<RewardData> OnReward;
    public event Action<string> OnMapComplete;
    public event Action OnAPChanged;
    
    private RandomNumberGenerator _rng = new();
    
    public override void _Notification(int what)
    {
        if (what == NotificationSceneInstantiated)
        {
            Instance = this;
            ProcessMode = ProcessModeEnum.Always;
        }
    }
    
    /// <summary>
    /// 进入地图
    /// </summary>
    public bool EnterMap(string mapId)
    {
        var map = GameData.Instance.GetMap(mapId);
        if (map == null) return false;
        
        // 检查解锁条件
        if (!CheckUnlockCondition(map.UnlockCondition))
        {
            GD.Print($"[MapSystem] 地图 {mapId} 未解锁");
            return false;
        }
        
        CurrentMap = map;
        VisitedNodes.Clear();
        CurrentActionPoints = MaxActionPoints;
        
        // 找到起始节点
        var startNodes = GameData.Instance.GetMapNodes(mapId).Where(n => n.IsStartNode).ToList();
        if (startNodes.Count > 0)
        {
            CurrentNode = startNodes[0];
            UpdateAvailableNodes();
        }
        
        OnNodeReached?.Invoke(CurrentNode);
        OnAPChanged?.Invoke();
        
        GD.Print($"[MapSystem] 进入地图: {map.DisplayName}");
        return true;
    }
    
    /// <summary>
    /// 移动到指定节点
    /// </summary>
    public bool MoveToNode(string nodeId)
    {
        if (CurrentMap == null || CurrentNode == null) return false;
        if (!AvailableNodes.Any(n => n.Id == nodeId)) return false;
        if (CurrentActionPoints <= 0) return false;
        
        var targetNode = GameData.Instance.GetMapNode(nodeId);
        if (targetNode == null) return false;
        
        // 消耗行动力
        CurrentActionPoints--;
        OnAPChanged?.Invoke();
        
        // 移动
        CurrentNode = targetNode;
        VisitedNodes.Add(targetNode);
        UpdateAvailableNodes();
        
        OnNodeReached?.Invoke(targetNode);
        
        // 触发节点事件
        ProcessNodeEvent(targetNode);
        
        return true;
    }
    
    private void UpdateAvailableNodes()
    {
        AvailableNodes.Clear();
        
        if (CurrentNode == null) return;
        
        foreach (var connectedId in CurrentNode.ConnectedNodes)
        {
            var node = GameData.Instance.GetMapNode(connectedId);
            if (node == null) continue;
            if (VisitedNodes.Any(v => v.Id == node.Id)) continue;
            if (!CheckUnlockCondition(node.UnlockCondition)) continue;
            
            AvailableNodes.Add(node);
        }
    }
    
    private void ProcessNodeEvent(MapNodeData node)
    {
        switch (node.NodeType)
        {
            case MapNodeType.Battle:
            case MapNodeType.Elite:
            case MapNodeType.Boss:
                TriggerEncounter(node);
                break;
            case MapNodeType.Event:
                TriggerEvent(node);
                break;
            case MapNodeType.Shop:
                OpenShop(node);
                break;
            case MapNodeType.Rest:
                RestAtNode(node);
                break;
            case MapNodeType.Story:
                TriggerStory(node);
                break;
        }
        
        // 检查地图完成
        if (node.IsBossNode && CheckMapComplete())
        {
            CompleteMap();
        }
    }
    
    private void TriggerEncounter(MapNodeData node)
    {
        var encounterTable = GameData.Instance.GetEncounterTable(node.EncounterTableId);
        if (encounterTable == null || encounterTable.Count == 0) return;
        
        // 加权随机选择遇敌组
        var totalWeight = encounterTable.Sum(e => e.Weight);
        var roll = _rng.RandiRange(1, totalWeight);
        int accum = 0;
        MapEncounterData selected = encounterTable[0];
        
        foreach (var enc in encounterTable)
        {
            accum += enc.Weight;
            if (roll <= accum)
            {
                selected = enc;
                break;
            }
        }
        
        // 等级调整
        int enemyLevel = _rng.RandiRange(selected.MinLevel, selected.MaxLevel);
        
        var result = new MapEncounterResult
        {
            NodeId = node.Id,
            EnemyGroupId = selected.EnemyGroupId,
            EnemyLevel = enemyLevel,
            IsBoss = node.NodeType == MapNodeType.Boss,
            IsElite = node.NodeType == MapNodeType.Elite,
            SpecialDrop = selected.SpecialDrop
        };
        
        OnEncounter?.Invoke(result);
        
        // 战斗结束后由 BattleSystem 回调给奖励
        BattleSystem.Instance.OnBattleEnded += (BattleSystem.BattleResult battleResult, Dictionary<string, int> itemDrops) =>
        {
            if (battleResult == BattleSystem.BattleResult.Victory)
            {
                var rewards = BattleSystem.Instance.GetPendingRewards();
                var reward = new RewardData
                {
                    Source = $"encounter_{node.Id}",
                    Exp = rewards.Exp,
                    Gold = rewards.Gold,
                    Items = rewards.ItemDrops,
                    CharacterExp = rewards.CharacterExp
                };
                OnReward?.Invoke(reward);
            }
        };
    }
    
    private void TriggerEvent(MapNodeData node)
    {
        // 触发随机事件（可扩展为事件系统）
        GD.Print($"[MapSystem] 触发事件节点: {node.NodeName}");
        
        // 简单示例：随机获得物品/回复/遭遇
        var roll = _rng.Randf();
        if (roll < 0.4f)
        {
            // 获得物品
            var item = GetRandomMapItem();
            if (item != null)
            {
                var reward = new RewardData { Items = new Dictionary<string, int> { { item, 1 } } };
                OnReward?.Invoke(reward);
                EventBus.Instance.Emit(GameEvents.MapItemPickup, item, 1);
            }
        }
        else if (roll < 0.7f)
        {
            // 回复 HP/SP
            EventBus.Instance.Emit("map_heal", 0.3f); // 回复 30%
        }
        else
        {
            // 小型遭遇战
            TriggerEncounter(node);
        }
    }
    
    private void OpenShop(MapNodeData node)
    {
        GD.Print($"[MapSystem] 打开商店: {node.NodeName}");
        // 由 UI 处理商店界面
        EventBus.Instance.Emit("map_shop_open", node.Id);
    }
    
    private void RestAtNode(MapNodeData node)
    {
        GD.Print($"[MapSystem] 休息节点: {node.NodeName}");
        EventBus.Instance.Emit("map_rest", 0.5f); // 回复 50% HP/SP
        CurrentActionPoints = Math.Min(MaxActionPoints, CurrentActionPoints + 2);
        OnAPChanged?.Invoke();
    }
    
    private void TriggerStory(MapNodeData node)
    {
        if (!string.IsNullOrEmpty(node.StoryId))
        {
            EventBus.Instance.Emit(GameEvents.StoryStart, node.StoryId);
        }
    }
    
    private string GetRandomMapItem()
    {
        // 从当前地图推荐等级范围内的素材中随机
        var items = GameData.Instance.AllItems.Values
            .Where(i => i.Type == ItemType.Material && i.Rarity <= 3)
            .Select(i => i.Id)
            .ToList();
        
        if (items.Count == 0) return null;
        return items[_rng.RandiRange(0, items.Count - 1)];
    }
    
    private bool CheckMapComplete()
    {
        if (CurrentMap == null) return false;
        
        // 检查是否所有 Boss 节点已访问
        var bossNodes = GameData.Instance.GetMapNodes(CurrentMap.Id).Where(n => n.IsBossNode).ToList();
        return bossNodes.All(b => VisitedNodes.Any(v => v.Id == b.Id));
    }
    
    private void CompleteMap()
    {
        GD.Print($"[MapSystem] 地图完成: {CurrentMap.DisplayName}");
        
        // 解锁下一地图
        if (!SaveManager.Instance.CurrentSave.UnlockedMaps.Contains(CurrentMap.Id))
        {
            SaveManager.Instance.CurrentSave.UnlockedMaps.Add(CurrentMap.Id);
        }
        
        // 完成奖励
        var reward = new RewardData
        {
            Source = $"map_complete_{CurrentMap.Id}",
            Exp = CurrentMap.RecommendedLevel * 50,
            Gold = CurrentMap.RecommendedLevel * 20,
            Items = new Dictionary<string, int> { { "grief_seed", 1 } }
        };
        OnReward?.Invoke(reward);
        
        OnMapComplete?.Invoke(CurrentMap.Id);
        EventBus.Instance.Emit(GameEvents.MapComplete, CurrentMap.Id);
    }
    
    private bool CheckUnlockCondition(string condition)
    {
        if (string.IsNullOrEmpty(condition)) return true;
        
        // 简单条件解析：flag:flag_name, map:map_id, level:min_level
        var parts = condition.Split(',');
        foreach (var part in parts)
        {
            var kv = part.Split(':');
            if (kv.Length != 2) continue;
            
            switch (kv[0].Trim())
            {
                case "flag":
                    if (!SaveManager.Instance.GetFlag<bool>(kv[1].Trim())) return false;
                    break;
                case "map":
                    if (!SaveManager.Instance.CurrentSave.UnlockedMaps.Contains(kv[1].Trim())) return false;
                    break;
                case "level":
                    // 检查队伍平均等级
                    var avgLevel = SaveManager.Instance.CurrentSave.Party.Values
                        .Select(p => SaveManager.Instance.CurrentSave.Characters.GetValueOrDefault(p.CharacterId)?.Level ?? 1)
                        .DefaultIfEmpty(1).Average();
                    if (avgLevel < int.Parse(kv[1].Trim())) return false;
                    break;
            }
        }
        return true;
    }
    
    public void RestoreActionPoints(int amount = -1)
    {
        CurrentActionPoints = amount >= 0 ? amount : MaxActionPoints;
        OnAPChanged?.Invoke();
    }
    
    public List<MapNodeData> GetVisitedNodes() => new List<MapNodeData>(VisitedNodes);
    public List<MapNodeData> GetAvailableNodes() => new List<MapNodeData>(AvailableNodes);
}

// ===== 数据结构 =====

public class MapEncounterResult
{
    public string NodeId { get; set; }
    public string EnemyGroupId { get; set; }
    public int EnemyLevel { get; set; }
    public bool IsBoss { get; set; }
    public bool IsElite { get; set; }
    public string SpecialDrop { get; set; }
}

public class RewardData
{
    public string Source { get; set; }
    public int Exp { get; set; }
    public int Gold { get; set; }
    public Dictionary<string, int> Items { get; set; } = new();
    public Dictionary<string, int> CharacterExp { get; set; } = new();
}

public static class BattleEvents
{
    public const string BattleEnd = "battle_end_result";
}