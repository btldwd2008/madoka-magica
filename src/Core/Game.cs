using Godot;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using MadokaMagica.Story;
using MadokaMagica.AI;

namespace MadokaMagica.Core;

/// <summary>
/// 游戏主入口单例：管理场景切换、全局状态、初始化顺序
/// </summary>
[GlobalClass]
public partial class Game : Node
{
    public enum GameState { Boot, MainMenu, Map, Battle, Story, Gacha, Paused }
    
    public GameState CurrentState { get; private set; } = GameState.Boot;
    public bool IsInitialized { get; private set; } = false;
    
    // 当前上下文数据
    public string CurrentMapId { get; set; }
    public string CurrentStoryId { get; set; }
    public Dictionary<string, object> TempData { get; } = new();
    
    public event Action<GameState, GameState> OnStateChanged;
    
    public override void _Notification(int what)
    {
        if (what == NotificationSceneInstantiated)
        {
            ProcessMode = ProcessModeEnum.Always;
        }
    }
    
    public async Task InitializeAsync()
    {
        if (IsInitialized) return;
        
        GD.Print("[Game] 初始化核心系统...");
        
        // 等待所有自动加载单例就绪
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        
        // 初始化顺序固定
        Config.Instance.Load();
        await SaveManager.Instance.InitializeAsync();
        AudioManager.Instance.Initialize();
        await LLMManager.Instance.InitializeAsync();
        AssetManager.Instance.Initialize();
        
        IsInitialized = true;
        ChangeState(GameState.MainMenu);
        
        GD.Print("[Game] 初始化完成");
    }
    
    public void ChangeState(GameState newState)
    {
        if (newState == CurrentState) return;
        
        var oldState = CurrentState;
        CurrentState = newState;
        OnStateChanged?.Invoke(oldState, newState);
        
        GD.Print($"[Game] 状态切换: {oldState} -> {newState}");
    }
    
    public async Task GoToScene(string scenePath, Dictionary<string, object> args = null)
    {
        if (args != null)
        {
            foreach (var kv in args) TempData[kv.Key] = kv.Value;
        }
        
        var currentScene = GetTree().CurrentScene;
        if (currentScene != null)
        {
            currentScene.Free();
        }
        
        var packedScene = GD.Load<PackedScene>(scenePath);
        if (packedScene == null)
        {
            GD.PushError($"[Game] 场景加载失败: {scenePath}");
            return;
        }
        
        var newScene = packedScene.Instantiate();
        GetTree().Root.AddChild(newScene);
        GetTree().CurrentScene = newScene;
        
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }
    
    // 便捷方法
    public Task GoMainMenu() => GoToScene("res://scenes/MainMenu.tscn");
    public Task GoMap(string mapId) { CurrentMapId = mapId; return GoToScene("res://scenes/Map.tscn"); }
    public Task GoBattle(string enemyGroupId) { TempData["enemy_group"] = enemyGroupId; return GoToScene("res://scenes/Battle.tscn"); }
    public Task GoStory(string storyId) { CurrentStoryId = storyId; return GoToScene("res://scenes/Story.tscn"); }
    public Task GoGacha(string poolId) { TempData["gacha_pool"] = poolId; return GoToScene("res://scenes/Gacha.tscn"); }
}