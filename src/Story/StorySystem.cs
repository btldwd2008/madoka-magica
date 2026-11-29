using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using Newtonsoft.Json;
using MadokaMagica.Data;
using MadokaMagica.Core;

namespace MadokaMagica.Story;

/// <summary>
/// 剧情/对话系统：Ink-like JSON 格式、LLM 自由对话、分支选择、标记/变量、打字机效果
/// </summary>
[GlobalClass]
public partial class StorySystem : Node
{
    public static StorySystem Instance { get; private set; }
    
    public StoryChapterData CurrentChapter { get; private set; }
    public StorySceneData CurrentScene { get; private set; }
    public int CurrentDialogueIndex { get; private set; } = 0;
    public bool IsPlaying { get; private set; } = false;
    public bool IsWaitingForChoice { get; private set; } = false;
    public bool IsLLMChatMode { get; private set; } = false;
    public string LLMChatCharacterId { get; private set; }
    
    public event Action<StoryDialogueData> OnDialogue;
    public event Action<List<StoryChoiceData>> OnChoices;
    public event Action<string> OnSceneChange;
    public event Action OnChapterComplete;
    public event Action<string, string> OnLLMChunk; // characterId, chunk
    public event Action<string> OnLLMComplete;
    
    private Dictionary<string, object> _tempVariables = new();
    private StringBuilder _typingBuffer = new();
    private double _typingProgress = 0;
    private const float TypingSpeed = 30f; // 字符/秒
    
    public override void _Notification(int what)
    {
        if (what == NotificationSceneInstantiated)
        {
            Instance = this;
            ProcessMode = ProcessModeEnum.Always;
        }
    }
    
    public override void _Process(double delta)
    {
        if (IsPlaying && !IsWaitingForChoice && !IsLLMChatMode)
        {
            UpdateTyping(delta);
        }
    }
    
    // ===== 章节播放 =====
    
    public bool StartChapter(string chapterId)
    {
        var chapter = GameData.Instance.GetStoryChapter(chapterId);
        if (chapter == null) return false;
        
        // 检查解锁条件
        if (!CheckCondition(chapter.UnlockCondition)) return false;
        
        CurrentChapter = chapter;
        CurrentDialogueIndex = 0;
        _tempVariables.Clear();
        IsPlaying = true;
        
        // 进入第一个场景
        if (chapter.Scenes.Count > 0)
        {
            EnterScene(chapter.Scenes[0].Id);
        }
        
        EventBus.Instance.Emit(GameEvents.StoryStart, chapterId);
        return true;
    }
    
    public void EnterScene(string sceneId)
    {
        if (CurrentChapter == null) return;
        
        var scene = CurrentChapter.Scenes.FirstOrDefault(s => s.Id == sceneId);
        if (scene == null) return;
        
        CurrentScene = scene;
        CurrentDialogueIndex = 0;
        
        // 处理场景标记
        foreach (var kv in scene.Flags)
        {
            if (bool.TryParse(kv.Value, out var flagValue))
                SetFlag(kv.Key, flagValue);
        }
        
        OnSceneChange?.Invoke(sceneId);
        EventBus.Instance.Emit("story_scene_change", sceneId);
        
        PlayNextDialogue();
    }
    
    private void PlayNextDialogue()
    {
        if (CurrentScene == null) return;
        
        if (CurrentDialogueIndex >= CurrentScene.Dialogues.Count)
        {
            // 场景对话结束，处理选择或下一场景
            HandleSceneEnd();
            return;
        }
        
        var dialogue = CurrentScene.Dialogues[CurrentDialogueIndex];
        CurrentDialogueIndex++;
        
        // 检查条件
        if (!CheckCondition(dialogue.Condition))
        {
            PlayNextDialogue(); // 跳过
            return;
        }
        
        // 处理特殊说话者
        if (dialogue.SpeakerId == "narrator")
        {
            // 旁白
            OnDialogue?.Invoke(dialogue);
            // 旁白自动播放完进入下一条
            GetTree().CreateTimer(1.0).Timeout += PlayNextDialogue;
        }
        else if (dialogue.SpeakerId == "player")
        {
            // 玩家独白/内心独白
            OnDialogue?.Invoke(dialogue);
            GetTree().CreateTimer(0.5).Timeout += PlayNextDialogue;
        }
        else if (dialogue.SpeakerId.StartsWith("llm:"))
        {
            // LLM 自由对话模式
            var charId = dialogue.SpeakerId.Substring(4);
            StartLLMChat(charId, dialogue.Text); // dialogue.Text 作为上下文/引导
        }
        else
        {
            // 角色对话
            OnDialogue?.Invoke(dialogue);
        }
    }
    
    private void HandleSceneEnd()
    {
        if (CurrentScene == null) return;
        
        // 有选择分支
        if (CurrentScene.Choices.Count > 0)
        {
            var availableChoices = CurrentScene.Choices.Where(c => CheckCondition(c.Condition)).ToList();
            if (availableChoices.Count > 0)
            {
                IsWaitingForChoice = true;
                OnChoices?.Invoke(availableChoices);
                return;
            }
        }
        
        // 无选择，跳转下一场景
        if (!string.IsNullOrEmpty(CurrentScene.NextSceneId))
        {
            EnterScene(CurrentScene.NextSceneId);
        }
        else
        {
            // 章节结束
            CompleteChapter();
        }
    }
    
    public void MakeChoice(string choiceId)
    {
        if (!IsWaitingForChoice || CurrentScene == null) return;
        
        var choice = CurrentScene.Choices.FirstOrDefault(c => c.Id == choiceId);
        if (choice == null) return;
        
        // 应用标记变更
        foreach (var kv in choice.FlagChanges)
        {
            if (kv.Value > 0)
            {
                for (int i = 0; i < kv.Value; i++)
                    SaveManager.Instance.IncrementStoryFlag(kv.Key);
            }
            else if (kv.Value < 0)
            {
                for (int i = 0; i < -kv.Value; i++)
                    SaveManager.Instance.DecrementStoryFlag(kv.Key);
            }
        }
        
        // 应用好感度变更
        foreach (var kv in choice.RelationshipChanges)
        {
            SaveManager.Instance.ModifyRelationship(kv.Key, kv.Value);
        }
        
        IsWaitingForChoice = false;
        
        if (!string.IsNullOrEmpty(choice.NextSceneId))
        {
            EnterScene(choice.NextSceneId);
        }
        else
        {
            CompleteChapter();
        }
    }
    
    private void CompleteChapter()
    {
        if (CurrentChapter == null) return;
        
        // 标记完成
        if (!SaveManager.Instance.CurrentSave.UnlockedStories.Contains(CurrentChapter.Id))
        {
            SaveManager.Instance.CurrentSave.UnlockedStories.Add(CurrentChapter.Id);
        }
        
        // 给予奖励
        foreach (var rewardId in CurrentChapter.Rewards)
        {
            SaveManager.Instance.AddItem(rewardId, 1);
        }
        
        IsPlaying = false;
        OnChapterComplete?.Invoke();
        EventBus.Instance.Emit(GameEvents.StoryEnd, CurrentChapter.Id);
        
        CurrentChapter = null;
        CurrentScene = null;
    }
    
    // ===== LLM 自由对话 =====
    
    public void StartLLMChat(string characterId, string context = "")
    {
        if (string.IsNullOrEmpty(characterId)) return;
        
        IsLLMChatMode = true;
        LLMChatCharacterId = characterId;
        
        // 构建上下文：包含当前剧情进度、角色关系、玩家状态
        var fullContext = BuildLLMContext(characterId, context);
        
        // 通知 UI 进入聊天模式
        EventBus.Instance.Emit("story_llm_chat_start", characterId, fullContext);
        
        // LLMManager 会通过事件回调返回流式内容
        LLMManager.Instance.OnChunkReceived += OnLLMChunkReceived;
        LLMManager.Instance.OnResponseComplete += OnLLMResponseComplete;
        LLMManager.Instance.OnError += OnLLMError;
    }
    
    public void SendLLMMessage(string playerInput)
    {
        if (!IsLLMChatMode || string.IsNullOrEmpty(LLMChatCharacterId)) return;
        
        var context = BuildLLMContext(LLMChatCharacterId, "");
        LLMManager.Instance.ChatAsync(LLMChatCharacterId, playerInput, context);
    }
    
    public void EndLLMChat()
    {
        if (!IsLLMChatMode) return;
        
        LLMManager.Instance.OnChunkReceived -= OnLLMChunkReceived;
        LLMManager.Instance.OnResponseComplete -= OnLLMResponseComplete;
        LLMManager.Instance.OnError -= OnLLMError;
        
        IsLLMChatMode = false;
        LLMChatCharacterId = null;
        
        // 继续剧情
        PlayNextDialogue();
        
        EventBus.Instance.Emit("story_llm_chat_end");
    }
    
    private void OnLLMChunkReceived(string characterId, string chunk)
    {
        if (characterId == LLMChatCharacterId)
        {
            OnLLMChunk?.Invoke(characterId, chunk);
        }
    }
    
    private void OnLLMResponseComplete(string characterId, string fullResponse)
    {
        if (characterId == LLMChatCharacterId)
        {
            OnLLMComplete?.Invoke(fullResponse);
            
            // 解析表情/动作标记
            ParseExpressionTags(fullResponse);
        }
    }
    
    private void OnLLMError(string characterId, string error)
    {
        if (characterId == LLMChatCharacterId)
        {
            GD.PushError($"[StorySystem] LLM 对话错误: {error}");
            EndLLMChat();
        }
    }
    
    private string BuildLLMContext(string characterId, string sceneContext)
    {
        var save = SaveManager.Instance.CurrentSave;
        var charSave = save?.Characters.GetValueOrDefault(characterId);
        var charData = GameData.Instance.GetCharacter(characterId);
        
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("=== 当前游戏状态 ===");
        sb.AppendLine($"章节: {CurrentChapter?.Title ?? "无"}");
        sb.AppendLine($"场景: {CurrentScene?.Id ?? "无"}");
        sb.AppendLine($"角色好感度: {SaveManager.Instance.GetRelationship(characterId):F1}");
        sb.AppendLine($"角色等级: {charSave?.Level ?? 1}");
        sb.AppendLine($"角色形态: {charSave?.FormId ?? "base"}");
        sb.AppendLine($"周目: {save?.NewGamePlusCount ?? 0}");
        sb.AppendLine();
        sb.AppendLine("=== 玩家队伍 ===");
        if (save?.Party != null)
        {
            foreach (var p in save.Party.Values)
            {
                var c = save.Characters.GetValueOrDefault(p.CharacterId);
                sb.AppendLine($"- {GameData.Instance.GetCharacter(p.CharacterId)?.Name ?? p.CharacterId} Lv.{c?.Level ?? 1}");
            }
        }
        sb.AppendLine();
        sb.AppendLine("=== 重要剧情标记 ===");
        if (save?.StoryFlags != null)
        {
            foreach (var kv in save.StoryFlags.Where(f => f.Value > 0).Take(10))
            {
                sb.AppendLine($"- {kv.Key}: {kv.Value}");
            }
        }
        sb.AppendLine();
        sb.AppendLine("=== 场景上下文 ===");
        sb.AppendLine(sceneContext);
        
        return sb.ToString();
    }
    
    private void ParseExpressionTags(string response)
    {
        // 解析 [表情:xxx][动作:xxx] 标记，触发对应事件
        var exprMatches = System.Text.RegularExpressions.Regex.Matches(response, @"\[表情:([^\]]+)\]");
        foreach (System.Text.RegularExpressions.Match m in exprMatches)
        {
            EventBus.Instance.Emit("story_expression", LLMChatCharacterId, m.Groups[1].Value);
        }
        
        var actionMatches = System.Text.RegularExpressions.Regex.Matches(response, @"\[动作:([^\]]+)\]");
        foreach (System.Text.RegularExpressions.Match m in actionMatches)
        {
            EventBus.Instance.Emit("story_action", LLMChatCharacterId, m.Groups[1].Value);
        }
    }
    
    // ===== 打字机效果 =====
    
    private void UpdateTyping(double delta)
    {
        if (CurrentScene == null || CurrentDialogueIndex == 0) return;
        
        var dialogue = CurrentScene.Dialogues[CurrentDialogueIndex - 1];
        if (string.IsNullOrEmpty(dialogue.Text)) return;
        
        _typingProgress += delta * TypingSpeed;
        int charCount = (int)_typingProgress;
        
        if (charCount >= dialogue.Text.Length)
        {
            _typingProgress = dialogue.Text.Length;
            // 播放完毕，延迟后自动下一条
            GetTree().CreateTimer(1.5).Timeout += PlayNextDialogue;
        }
        
        // 这里实际应由 UI 处理显示，系统只负责进度通知
    }
    
    public void SkipTyping()
    {
        _typingProgress = CurrentScene?.Dialogues[CurrentDialogueIndex - 1]?.Text.Length ?? 0;
    }
    
    // ===== 标记/变量系统 =====
    
    public T GetFlag<T>(string key, T defaultValue = default) => SaveManager.Instance.GetFlag(key, defaultValue);
    public bool GetFlag(string key) => GetFlag<bool>(key);
    public void SetFlag(string key, bool value) => SaveManager.Instance.SetFlag(key, value);
    public int GetStoryFlag(string key) => SaveManager.Instance.GetStoryFlag(key);
    public void SetStoryFlag(string key, int value) => SaveManager.Instance.SetStoryFlag(key, value);
    public void IncrementFlag(string key, int delta = 1) => SaveManager.Instance.IncrementStoryFlag(key);
    
    public bool CheckCondition(string condition)
    {
        if (string.IsNullOrEmpty(condition)) return true;
        
        // 格式：flag:key, flag!:key(非), var:key>value, level:min, relationship:char>value
        var parts = condition.Split(',');
        foreach (var part in parts)
        {
            var trimmed = part.Trim();
            if (trimmed.StartsWith("flag:"))
            {
                var key = trimmed.Substring(5);
                if (!GetFlag(key)) return false;
            }
            else if (trimmed.StartsWith("flag!"))
            {
                var key = trimmed.Substring(6);
                if (GetFlag(key)) return false;
            }
            else if (trimmed.StartsWith("level:"))
            {
                var minLevel = int.Parse(trimmed.Substring(6));
                var avgLevel = SaveManager.Instance.CurrentSave?.Party.Values
                    .Select(p => SaveManager.Instance.CurrentSave.Characters.GetValueOrDefault(p.CharacterId)?.Level ?? 1)
                    .DefaultIfEmpty(1).Average() ?? 1;
                if (avgLevel < minLevel) return false;
            }
            else if (trimmed.StartsWith("relationship:"))
            {
                var kv = trimmed.Substring(13).Split('>');
                if (kv.Length == 2)
                {
                    var charId = kv[0];
                    var minVal = float.Parse(kv[1]);
                    if (SaveManager.Instance.GetRelationship(charId) < minVal) return false;
                }
            }
        }
        return true;
    }
    
    // ===== 存档数据扩展 =====
    
    // 在 SaveData 中已有 StoryFlags, RelationshipVariables 等字段
}

// ===== 扩展 StoryChapterData (在 GameData.cs 中定义，这里补充) =====

// Note: StoryDialogueData and StoryChoiceData are defined in GameData.cs with Condition property