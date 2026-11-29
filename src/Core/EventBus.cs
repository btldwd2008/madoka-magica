using Godot;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;

namespace MadokaMagica.Core;

/// <summary>
/// 全局事件总线：解耦系统间通信
/// 使用方式：EventBus.Instance.Emit("battle_start", enemyGroupId);
///           EventBus.Instance.On("battle_start", id => ...);
/// </summary>
[GlobalClass]
public partial class EventBus : Node
{
    public static EventBus Instance { get; private set; }
    
    private readonly ConcurrentDictionary<string, List<Delegate>> _subscribers = new();
    private readonly object _lock = new();
    
    public override void _Notification(int what)
    {
        if (what == NotificationSceneInstantiated)
        {
            Instance = this;
            ProcessMode = ProcessModeEnum.Always;
        }
    }
    
    /// <summary>
    /// 订阅事件（无参数）
    /// </summary>
    public IDisposable On(string eventName, Action handler)
    {
        lock (_lock)
        {
            if (!_subscribers.TryGetValue(eventName, out var list))
            {
                list = new List<Delegate>();
                _subscribers[eventName] = list;
            }
            list.Add(handler);
        }
        
        return new Subscription(eventName, handler, this);
    }
    
    /// <summary>
    /// 订阅事件（带参数）
    /// </summary>
    public IDisposable On<T>(string eventName, Action<T> handler)
    {
        lock (_lock)
        {
            if (!_subscribers.TryGetValue(eventName, out var list))
            {
                list = new List<Delegate>();
                _subscribers[eventName] = list;
            }
            list.Add(handler);
        }
        
        return new Subscription(eventName, handler, this);
    }
    
    /// <summary>
    /// 订阅事件（多参数）
    /// </summary>
    public IDisposable On<T1, T2>(string eventName, Action<T1, T2> handler)
    {
        lock (_lock)
        {
            if (!_subscribers.TryGetValue(eventName, out var list))
            {
                list = new List<Delegate>();
                _subscribers[eventName] = list;
            }
            list.Add(handler);
        }
        return new Subscription(eventName, handler, this);
    }
    
    /// <summary>
    /// 发射事件（无参数）
    /// </summary>
    public void Emit(string eventName)
    {
        if (!_subscribers.TryGetValue(eventName, out var list)) return;
        
        foreach (var handler in list)
        {
            try
            {
                if (handler is Action a) a.Invoke();
            }
            catch (Exception e)
            {
                GD.PushError($"[EventBus] 事件处理异常: {eventName} -> {e.Message}");
            }
        }
    }
    
    /// <summary>
    /// 发射事件（带参数）
    /// </summary>
    public void Emit<T>(string eventName, T arg)
    {
        if (!_subscribers.TryGetValue(eventName, out var list)) return;
        
        foreach (var handler in list)
        {
            try
            {
                if (handler is Action<T> actionT) actionT.Invoke(arg);
                else if (handler is Action action) action.Invoke(); // 兼容无参订阅
            }
            catch (Exception e)
            {
                GD.PushError($"[EventBus] 事件处理异常: {eventName} -> {e.Message}");
            }
        }
    }
    
    public void Emit<T1, T2>(string eventName, T1 arg1, T2 arg2)
    {
        if (!_subscribers.TryGetValue(eventName, out var list)) return;
        
        foreach (var handler in list)
        {
            try
            {
                if (handler is Action<T1, T2> actionT2) actionT2.Invoke(arg1, arg2);
                else if (handler is Action<T1> actionT1) actionT1.Invoke(arg1);
                else if (handler is Action action) action.Invoke();
            }
            catch (Exception e)
            {
                GD.PushError($"[EventBus] 事件处理异常: {eventName} -> {e.Message}");
            }
        }
    }
    
    internal void Unsubscribe(string eventName, Delegate handler)
    {
        lock (_lock)
        {
            if (_subscribers.TryGetValue(eventName, out var list))
            {
                list.Remove(handler);
                if (list.Count == 0) _subscribers.TryRemove(eventName, out _);
            }
        }
    }
    
    public void Clear(string eventName = null)
    {
        lock (_lock)
        {
            if (eventName == null)
                _subscribers.Clear();
            else
                _subscribers.TryRemove(eventName, out _);
        }
    }
    
    private class Subscription : IDisposable
    {
        private readonly string _eventName;
        private readonly Delegate _handler;
        private readonly EventBus _bus;
        private bool _disposed = false;
        
        public Subscription(string eventName, Delegate handler, EventBus bus)
        {
            _eventName = eventName;
            _handler = handler;
            _bus = bus;
        }
        
        public void Dispose()
        {
            if (!_disposed)
            {
                _bus.Unsubscribe(_eventName, _handler);
                _disposed = true;
            }
        }
    }
}

/// <summary>
/// 常用事件名常量（避免字符串拼写错误）
/// </summary>
public static class GameEvents
{
    // 战斗
    public const string BattleStart = "battle_start";
    public const string BattleEnd = "battle_end";
    public const string BattleTurnStart = "battle_turn_start";
    public const string BattleTurnEnd = "battle_turn_end";
    public const string BattleSkillUsed = "battle_skill_used";
    public const string BattleDamage = "battle_damage";
    public const string BattleUnitDied = "battle_unit_died";
    
    // 地图
    public const string MapEnter = "map_enter";
    public const string MapNodeReached = "map_node_reached";
    public const string MapEncounter = "map_encounter";
    public const string MapItemPickup = "map_item_pickup";
    public const string MapComplete = "map_complete";
    
    // 剧情
    public const string StoryStart = "story_start";
    public const string StoryEnd = "story_end";
    public const string StoryChoice = "story_choice";
    public const string StoryFlagSet = "story_flag_set";
    public const string SceneChangeRequested = "scene_change_requested";
    public const string CharacterExpressionChanged = "character_expression_changed";
    
    // 养成
    public const string ExpGained = "exp_gained";
    public const string LevelUp = "level_up";
    public const string SkillUpgraded = "skill_upgraded";
    public const string Breakthrough = "breakthrough";
    public const string BondChanged = "bond_changed";
    
    // 抽卡
    public const string GachaDraw = "gacha_draw";
    public const string GachaResult = "gacha_result";
    
    // 物品
    public const string ItemAdded = "item_added";
    public const string ItemRemoved = "item_removed";
    public const string ItemUsed = "item_used";
    
    // 系统
    public const string SaveCompleted = "save_completed";
    public const string LoadCompleted = "load_completed";
    public const string SettingsChanged = "settings_changed";
}