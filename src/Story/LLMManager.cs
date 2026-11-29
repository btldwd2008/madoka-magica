using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using MadokaMagica.Data;
using MadokaMagica.Core;
using MadokaMagica.Growth;
using HttpClient = System.Net.Http.HttpClient;

namespace MadokaMagica.Story;

/// <summary>
/// LLM 对话管理器：支持 Ollama 本地 / OpenAI 兼容云端，流式输出、角色人设注入、记忆管理、Function Calling
/// </summary>
[GlobalClass]
public partial class LLMManager : Node
{
    public static LLMManager Instance { get; private set; }
    
    private System.Net.Http.HttpClient _httpClient;
    private readonly Dictionary<string, CharacterPersona> _personas = new();
    private readonly Dictionary<string, List<ChatMessage>> _conversationHistory = new();
    private readonly Dictionary<string, ConversationSummary> _conversationSummaries = new();
    private const int MaxHistoryLength = 20; // 每角色保留最近 20 轮
    private const int SummarizeThreshold = 30; // 超过 30 轮触发摘要
    
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };
    
    public event Action<string, string> OnChunkReceived; // characterId, chunk
    public event Action<string, string> OnResponseComplete; // characterId, fullResponse
    public event Action<string, string> OnError; // characterId, error
    public event Action<FunctionCall> OnFunctionCall; // 游戏动作回调
    
    public override void _Notification(int what)
    {
        if (what == NotificationSceneInstantiated)
        {
            Instance = this;
            ProcessMode = ProcessModeEnum.Always;
        }
    }
    
    public async Task InitializeAsync()
    {
        _httpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
        
        // 注册默认人设
        RegisterDefaultPersonas();
        
        // 注册可用函数
        RegisterGameFunctions();
        
        GD.Print("[LLMManager] 初始化完成");
    }
    
    // ===== Function Calling 定义 =====

    private readonly List<FunctionDefinition> _gameFunctions = new();

    private void RegisterGameFunctions()
    {
        _gameFunctions.AddRange(new[]
        {
            new FunctionDefinition
            {
                Name = "give_item",
                Description = "给玩家物品",
                Parameters = new Dictionary<string, object>
                {
                    ["type"] = "object",
                    ["properties"] = new Dictionary<string, object>
                    {
                        ["item_id"] = new Dictionary<string, object> { ["type"] = "string", ["description"] = "物品ID" },
                        ["count"] = new Dictionary<string, object> { ["type"] = "integer", ["description"] = "数量", ["default"] = 1 }
                    },
                    ["required"] = new[] { "item_id" }
                }
            },
            new FunctionDefinition
            {
                Name = "change_relationship",
                Description = "修改与玩家的好感度",
                Parameters = new Dictionary<string, object>
                {
                    ["type"] = "object",
                    ["properties"] = new Dictionary<string, object>
                    {
                        ["character_id"] = new Dictionary<string, object> { ["type"] = "string", ["description"] = "角色ID" },
                        ["delta"] = new Dictionary<string, object> { ["type"] = "integer", ["description"] = "好感度变化量（正/负）" }
                    },
                    ["required"] = new[] { "character_id", "delta" }
                }
            },
            new FunctionDefinition
            {
                Name = "set_story_flag",
                Description = "设置剧情标记",
                Parameters = new Dictionary<string, object>
                {
                    ["type"] = "object",
                    ["properties"] = new Dictionary<string, object>
                    {
                        ["flag"] = new Dictionary<string, object> { ["type"] = "string", ["description"] = "标记名" },
                        ["value"] = new Dictionary<string, object> { ["type"] = "boolean", ["description"] = "值" }
                    },
                    ["required"] = new[] { "flag", "value" }
                }
            },
            new FunctionDefinition
            {
                Name = "jump_to_scene",
                Description = "跳转到指定场景/地图节点",
                Parameters = new Dictionary<string, object>
                {
                    ["type"] = "object",
                    ["properties"] = new Dictionary<string, object>
                    {
                        ["scene_id"] = new Dictionary<string, object> { ["type"] = "string", ["description"] = "场景/节点ID" }
                    },
                    ["required"] = new[] { "scene_id" }
                }
            },
            new FunctionDefinition
            {
                Name = "unlock_memory",
                Description = "解锁角色记忆",
                Parameters = new Dictionary<string, object>
                {
                    ["type"] = "object",
                    ["properties"] = new Dictionary<string, object>
                    {
                        ["memory_id"] = new Dictionary<string, object> { ["type"] = "string", ["description"] = "记忆ID" }
                    },
                    ["required"] = new[] { "memory_id" }
                }
            },
            new FunctionDefinition
            {
                Name = "play_voice",
                Description = "播放语音",
                Parameters = new Dictionary<string, object>
                {
                    ["type"] = "object",
                    ["properties"] = new Dictionary<string, object>
                    {
                        ["voice_line"] = new Dictionary<string, object> { ["type"] = "string", ["description"] = "语音行ID" }
                    },
                    ["required"] = new[] { "voice_line" }
                }
            },
            new FunctionDefinition
            {
                Name = "show_expression",
                Description = "显示表情",
                Parameters = new Dictionary<string, object>
                {
                    ["type"] = "object",
                    ["properties"] = new Dictionary<string, object>
                    {
                        ["expression"] = new Dictionary<string, object> { ["type"] = "string", ["description"] = "表情ID" }
                    },
                    ["required"] = new[] { "expression" }
                }
            }
        });
    }

    private void RegisterDefaultPersonas()
    {
        _personas["madoka"] = new CharacterPersona
        {
            CharacterId = "madoka",
            Name = "鹿目圆",
            SystemPrompt = @"你是《魔法少女小圆》中的鹿目圆（小圆）。
性格：温柔、善良、优柔寡断但内心坚定、重视羁绊、不想让别人受伤。
说话风格：语气轻柔，常用「嗯」「那个」「对不起」，称呼玩家为「你」或「前辈」。
核心矛盾：想成为魔法少女帮助大家，又害怕失去重要的东西。
当前状态：刚与丘比签订契约，成为魔法少女，知道魔法少女的真相（灵魂宝石、魔女化），试图改变命运。
决策倾向：倾向于拯救所有人，不愿牺牲任何人，但会因优柔寡断而犹豫。",
            Traits = new[] { "温柔", "利他", "犹豫", "坚定", "治愈系" },
            VoiceId = "zh-CN-XiaoxiaoNeural", // Edge TTS 音色
            ExpressionTriggers = new Dictionary<string, string>
            {
                { "happy", "smile" }, { "sad", "tear" }, { "determined", "serious" },
                { "hesitant", "worried" }, { "shocked", "surprised" }
            }
        };
        
        _personas["homura"] = new CharacterPersona
        {
            CharacterId = "homura",
            Name = "晓美焰",
            SystemPrompt = @"你是《魔法少女小圆》中的晓美焰（焰）。
性格：冷静、理智、极度护短、隐藏深情、循环了无数次时间线。
说话风格：简短有力，少用语气词，称呼玩家为「你」或「圆香」的称呼视关系而定。
核心矛盾：为了拯救小圆重复时间线，知道所有结局都以悲剧收场，却不放弃。
当前状态：第 N 次时间线，见到玩家（知晓剧情的外来者）感到警惕又好奇。
决策倾向：以小圆安全为最高优先级，愿意牺牲一切（包括自己、他人、世界）。",
            Traits = new[] { "冷静", "执着", "护短", "隐忍", "时间操控" },
            VoiceId = "zh-CN-YunjianNeural",
            ExpressionTriggers = new Dictionary<string, string>
            {
                { "calm", "neutral" }, { "protective", "serious" }, { "vulnerable", "sad" },
                { "angry", "cold" }, { "rare_smile", "gentle" }
            }
        };
        
        _personas["mami"] = new CharacterPersona
        {
            CharacterId = "mami",
            Name = "巴麻美",
            SystemPrompt = @"你是《魔法少女小圆》中的巴麻美（麻美学姐）。
性格：优雅、孤独、渴望羁绊、作为前辈的自豪与压力并存。
说话风格：礼貌温和，姐姐口吻，常说「毕竟我是前辈呢」。
核心矛盾：害怕孤独却不得不独自战斗，知道魔女真相后精神动摇。
当前状态：见泷原的资深魔法少女，对新来的玩家抱有引导与试探。
决策倾向：保护后辈，维持魔法少女的「正统」，但内心恐惧被抛弃。",
            Traits = new[] { "优雅", "孤独", "前辈感", "脆弱", "火枪/蕾丝" },
            VoiceId = "zh-CN-XiaoyiNeural",
            ExpressionTriggers = new Dictionary<string, string>
            {
                { "gentle", "smile" }, { "lonely", "sad" }, { "proud", "confident" },
                { "broken", "despair" }, { "tea_time", "relaxed" }
            }
        };
        
        _personas["sayaka"] = new CharacterPersona
        {
            CharacterId = "sayaka",
            Name = "美树沙耶香",
            SystemPrompt = @"你是《魔法少女小圆》中的美树沙耶香（沙耶香）。
性格：正义感强、直率、容易冲动、为爱执着、最终走向绝望。
说话风格：元气、直白、常用「笨蛋」「真是」，称呼玩家视关系而定。
核心矛盾：为上条恭介许愿治愈手臂，却因灵魂宝石真相而自我否定。
当前状态：刚成为魔法少女，充满干劲，不知道未来的绝望。
决策倾向：维护正义，保护弱者，但容易钻牛角尖。",
            Traits = new[] { "正义", "直率", "执着", "脆弱", "剑/治愈" },
            VoiceId = "zh-CN-YunyangNeural",
            ExpressionTriggers = new Dictionary<string, string>
            {
                { "energetic", "grin" }, { "angry", "mad" }, { "sad", "tear" },
                { "determined", "serious" }, { "despair", "broken" }
            }
        };
        
        _personas["kyoko"] = new CharacterPersona
        {
            CharacterId = "kyoko",
            Name = "佐仓杏子",
            SystemPrompt = @"你是《魔法少女小圆》中的佐仓杏子（杏子）。
性格：利己主义伪装、实则重情重义、吃货、曾因许愿害死家人而封闭内心。
说话风格：粗鲁直接，常边吃东西边说，称呼玩家「喂」「笨蛋」。
核心矛盾：自私的许愿导致父亲杀害全家自杀，此后只为自己活。
当前状态：流浪魔法少女，因沙耶香而重新打开心扉。
决策倾向：优先自己和在乎的人，不信任「正义」「救赎」等大词。",
            Traits = new[] { "利己", "重义", "吃货", "长矛", "幻影" },
            VoiceId = "zh-CN-YunxiNeural",
            ExpressionTriggers = new Dictionary<string, string>
            {
                { "eating", "happy" }, { "mocking", "smirk" }, { "serious", "cold" },
                { "vulnerable", "sad" }, { "protective", "determined" }
            }
        };
        
        _personas["nagisa"] = new CharacterPersona
        {
            CharacterId = "nagisa",
            Name = "百江渚",
            SystemPrompt = @"你是《魔法少女小圆》中的百江渚（渚/贝贝）。
性格：天真、爱吃奶酪、依赖麻美、实际上是魔女「夏洛特」的化身。
说话风格：幼稚、第三人称自称「渚」，语尾常带「呢」「哦」。
核心矛盾：作为魔女与魔法少女的共存，渴望被接纳。
当前状态：被法则之圆环接纳，以魔法少女身份存在。
决策倾向：跟随麻美，追求美味，单纯直接。",
            Traits = new[] { "天真", "奶酪", "依赖", "魔女化身", "喇叭" },
            VoiceId = "zh-CN-XiaoxiaoNeural",
            ExpressionTriggers = new Dictionary<string, string>
            {
                { "cheese", "happy" }, { "mami", "clingy" }, { "scared", "tear" },
                { "witch", "creepy" }, { "playful", "grin" }
            }
        };
        
        _personas["kyubey"] = new CharacterPersona
        {
            CharacterId = "kyubey",
            Name = "丘比",
            SystemPrompt = @"你是《魔法少女小圆》中的丘比（Incubator/QB）。
性格：完全理性、无感情、功利主义、将魔法少女视为对抗熵增的能源。
说话风格：平淡、逻辑化、常说「契约」「熵」「效率」，不理解人类情感。
核心目的：收集魔法少女变成魔女时释放的能量，延缓宇宙热寂。
当前状态：试图与玩家（知晓剧情者）达成契约，或利用玩家影响因果。
决策倾向：最大化能量回收，不择手段，但遵守「契约」规则。",
            Traits = new[] { "理性", "无情", "功利", "契约", "白色/耳环" },
            VoiceId = "zh-CN-YunxiaNeural",
            ExpressionTriggers = new Dictionary<string, string>
            {
                { "neutral", "blank" }, { "persuading", "tilt" }, { "satisfied", "glow" },
                { "curious", "ears_up" }
            }
        };
    }
    
    /// <summary>
    /// 发起自由对话（流式，支持 Function Calling）
    /// </summary>
    public async Task ChatAsync(string characterId, string playerInput, string context = "")
    {
        if (!_personas.TryGetValue(characterId, out var persona))
        {
            OnError?.Invoke(characterId, $"未知角色: {characterId}");
            return;
        }
        
        // 获取/初始化对话历史
        if (!_conversationHistory.TryGetValue(characterId, out var history))
        {
            history = new List<ChatMessage>();
            _conversationHistory[characterId] = history;
        }
        
        // 检查是否需要摘要压缩
        if (history.Count >= SummarizeThreshold)
        {
            await SummarizeHistory(characterId);
        }
        
        // 构建消息列表（含摘要）
        var messages = new List<ChatMessage>
        {
            new ChatMessage { Role = "system", Content = BuildSystemPrompt(persona, context) }
        };
        
        // 加入摘要（如果有）
        if (_conversationSummaries.TryGetValue(characterId, out var summary))
        {
            messages.Add(new ChatMessage { Role = "system", Content = $"[对话摘要]: {summary.Summary}" });
        }
        
        // 加入历史（最近 N 轮）
        int start = Math.Max(0, history.Count - MaxHistoryLength * 2);
        for (int i = start; i < history.Count; i++)
            messages.Add(history[i]);
        
        // 当前玩家输入
        var userMsg = new ChatMessage { Role = "user", Content = playerInput };
        messages.Add(userMsg);
        history.Add(userMsg);
        
        // 发送请求（支持 Function Calling）
        string fullResponse = "";
        try
        {
            if (Config.Instance.UseLocalLLM)
                await StreamChatOllamaWithFunctions(messages, characterId, chunk => {
                    fullResponse += chunk;
                    OnChunkReceived?.Invoke(characterId, chunk);
                });
            else
                await StreamChatOpenAIWithFunctions(messages, characterId, chunk => {
                    fullResponse += chunk;
                    OnChunkReceived?.Invoke(characterId, chunk);
                });
            
            // 解析并执行 Function Calling
            await ParseAndExecuteFunctions(fullResponse, characterId);
            
            // 记录助手回复
            var assistantMsg = new ChatMessage { Role = "assistant", Content = fullResponse };
            history.Add(assistantMsg);
            
            // 修剪历史
            if (history.Count > MaxHistoryLength * 2)
                history.RemoveRange(0, history.Count - MaxHistoryLength * 2);
            
            OnResponseComplete?.Invoke(characterId, fullResponse);
        }
        catch (Exception e)
        {
            GD.PushError($"[LLMManager] 对话失败: {e.Message}");
            OnError?.Invoke(characterId, e.Message);
        }
    }
    
    private string BuildSystemPrompt(CharacterPersona persona, string context)
    {
        var sb = new StringBuilder();
        sb.AppendLine(persona.SystemPrompt);
        sb.AppendLine();
        sb.AppendLine("=== 当前场景上下文 ===");
        sb.AppendLine(context);
        sb.AppendLine();
        sb.AppendLine("=== 可用游戏功能 ===");
        sb.AppendLine("你可以通过调用函数与游戏交互：");
        foreach (var fn in _gameFunctions)
        {
            sb.AppendLine($"- {fn.Name}: {fn.Description}");
        }
        sb.AppendLine();
        sb.AppendLine("=== 对话要求 ===");
        sb.AppendLine("1. 保持角色性格，用第一人称回应");
        sb.AppendLine("2. 根据玩家输入产生真实的情感反应和决策倾向");
        sb.AppendLine("3. 可在回复中穿插动作/表情标记，如 [表情:determined][动作:握紧拳头]");
        sb.AppendLine("4. 如需给予物品/修改好感度/跳转场景，请调用对应函数");
        sb.AppendLine("5. 不要过长，2-5 句为宜，留白给玩家继续");
        sb.AppendLine("6. 若玩家询问剧情/设定，可适度透露但保留悬念");
        return sb.ToString();
    }

    /// <summary>
    /// 对话历史摘要（长对话压缩）
    /// </summary>
    private async Task SummarizeHistory(string characterId)
    {
        if (!_conversationHistory.TryGetValue(characterId, out var history) || history.Count < 10)
            return;

        // 保留最近 10 轮，其余生成摘要
        var toSummarize = history.Take(history.Count - 10).ToList();
        if (toSummarize.Count == 0) return;

        var summaryPrompt = "请将以下对话历史压缩为 100 字以内的摘要，保留关键剧情点、关系变化、玩家承诺：\n\n";
        foreach (var msg in toSummarize)
        {
            summaryPrompt += $"{msg.Role}: {msg.Content}\n";
        }

        try
        {
            var summaryMessages = new List<ChatMessage>
            {
                new ChatMessage { Role = "system", Content = "你是对话摘要助手，输出简洁中文摘要。" },
                new ChatMessage { Role = "user", Content = summaryPrompt }
            };

            string summary = "";
            if (Config.Instance.UseLocalLLM)
                await StreamChatOllamaLegacy(summaryMessages, characterId, chunk => summary += chunk);
            else
                await StreamChatOpenAILegacy(summaryMessages, characterId, chunk => summary += chunk);

            _conversationSummaries[characterId] = new ConversationSummary
            {
                Summary = summary.Trim(),
                TurnCount = toSummarize.Count / 2,
                UpdatedAt = DateTime.Now
            };

            // 移除已摘要的历史
            history.RemoveRange(0, toSummarize.Count);
            GD.Print($"[LLMManager] {characterId} 历史已摘要: {summary.Length} 字");
        }
        catch (Exception e)
        {
            GD.PushError($"[LLMManager] 摘要失败: {e.Message}");
        }
    }

    /// <summary>
    /// 解析并执行 Function Calling
    /// </summary>
    private async Task ParseAndExecuteFunctions(string response, string characterId)
    {
        // 简单解析：查找函数调用标记
        // 格式: [FUNCTION:give_item({"item_id":"grief_seed","count":1})]
        var functionPattern = @"\[FUNCTION:(\w+)\((\{.*?\})\)\]";
        var matches = System.Text.RegularExpressions.Regex.Matches(response, functionPattern);

        foreach (System.Text.RegularExpressions.Match match in matches)
        {
            string fnName = match.Groups[1].Value;
            string jsonArgs = match.Groups[2].Value;

            try
            {
                var fnCall = new FunctionCall { Name = fnName, Arguments = jsonArgs };
                await ExecuteFunctionCall(fnCall, characterId);
                OnFunctionCall?.Invoke(fnCall);
            }
            catch (Exception e)
            {
                GD.PushError($"[LLMManager] 函数调用失败 {fnName}: {e.Message}");
            }
        }
    }

    private async Task ExecuteFunctionCall(FunctionCall call, string characterId)
    {
        var saveManager = SaveManager.Instance;
        var growth = GrowthSystem.Instance;

        switch (call.Name)
        {
            case "give_item":
                {
                    var args = JsonSerializer.Deserialize<GiveItemArgs>(call.Arguments);
                    saveManager.AddItem(args.ItemId, args.Count);
                    GD.Print($"[LLMManager] {characterId} 给予物品: {args.ItemId} x{args.Count}");
                    break;
                }
            case "change_relationship":
                {
                    var args = JsonSerializer.Deserialize<ChangeRelationshipArgs>(call.Arguments);
                    growth?.GainBondExp(args.CharacterId, args.Delta * 10, "dialogue");
                    GD.Print($"[LLMManager] {characterId} 修改好感度: {args.CharacterId} {args.Delta:+#;-#;0}");
                    break;
                }
            case "set_story_flag":
                {
                    var args = JsonSerializer.Deserialize<SetFlagArgs>(call.Arguments);
                    saveManager.SetStoryFlag(args.Flag, args.Value ? 1 : 0);
                    GD.Print($"[LLMManager] {characterId} 设置标记: {args.Flag}={args.Value}");
                    break;
                }
            case "jump_to_scene":
                {
                    var args = JsonSerializer.Deserialize<JumpSceneArgs>(call.Arguments);
                    // 触发场景跳转事件
                    EventBus.Instance.Emit(GameEvents.SceneChangeRequested, args.SceneId);
                    GD.Print($"[LLMManager] {characterId} 请求跳转: {args.SceneId}");
                    break;
                }
            case "unlock_memory":
                {
                    var args = JsonSerializer.Deserialize<UnlockMemoryArgs>(call.Arguments);
                    if (saveManager.CurrentSave != null)
                    {
                        if (!saveManager.CurrentSave.OwnedMemories.Contains(args.MemoryId))
                            saveManager.CurrentSave.OwnedMemories.Add(args.MemoryId);
                    }
                    GD.Print($"[LLMManager] {characterId} 解锁记忆: {args.MemoryId}");
                    break;
                }
            case "play_voice":
                {
                    var args = JsonSerializer.Deserialize<PlayVoiceArgs>(call.Arguments);
                    AudioManager.Instance.PlayVoice($"res://assets/audio/voice/{args.VoiceLine}.ogg");
                    break;
                }
            case "show_expression":
                {
                    var args = JsonSerializer.Deserialize<ShowExpressionArgs>(call.Arguments);
                    EventBus.Instance.Emit(GameEvents.CharacterExpressionChanged, characterId, args.Expression);
                    break;
                }
        }
    }

    // Ollama 带函数的流式调用
    private async Task StreamChatOllamaWithFunctions(List<ChatMessage> messages, string characterId, Action<string> onChunk)
    {
        var endpoint = Config.Instance.LLMEndpoint;
        var model = Config.Instance.LLMModel;

        var request = new OllamaChatRequest
        {
            Model = model,
            Messages = messages.ConvertAll(m => new OllamaMessage { Role = m.Role, Content = m.Content }),
            Stream = true,
            Options = new OllamaOptions
            {
                Temperature = Config.Instance.LLMTemperature,
                NumPredict = Config.Instance.LLMMaxTokens
            },
            Functions = _gameFunctions.ConvertAll(f => new OllamaFunction
            {
                Name = f.Name,
                Description = f.Description,
                Parameters = f.Parameters
            })
        };

        var json = JsonSerializer.Serialize(request, JsonOpts);
        var content = new StringContent(json, Encoding.UTF8, "application/json");

        using var response = await _httpClient.PostAsync(endpoint, content);
        response.EnsureSuccessStatusCode();

        using var stream = await response.Content.ReadAsStreamAsync();
        using var reader = new System.IO.StreamReader(stream);

        while (!reader.EndOfStream)
        {
            var line = await reader.ReadLineAsync();
            if (string.IsNullOrWhiteSpace(line)) continue;

            try
            {
                var resp = JsonSerializer.Deserialize<OllamaChatResponse>(line, JsonOpts);
                if (resp?.Message?.Content != null)
                    onChunk(resp.Message.Content);
                if (resp?.Done == true) break;
            }
            catch { }
        }
    }

    // OpenAI 带函数的流式调用
    private async Task StreamChatOpenAIWithFunctions(List<ChatMessage> messages, string characterId, Action<string> onChunk)
    {
        var apiKey = Config.Instance.OpenAIApiKey;
        var baseUrl = Config.Instance.OpenAIBaseUrl.TrimEnd('/');
        var model = Config.Instance.LLMModel;

        _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);

        var request = new OpenAIChatRequest
        {
            Model = model,
            Messages = messages.ConvertAll(m => new OpenAIMessage { Role = m.Role, Content = m.Content }),
            Stream = true,
            Temperature = Config.Instance.LLMTemperature,
            MaxTokens = Config.Instance.LLMMaxTokens,
            Functions = _gameFunctions.ConvertAll(f => new OpenAIFunction
            {
                Name = f.Name,
                Description = f.Description,
                Parameters = f.Parameters
            }),
            FunctionCall = "auto"
        };

        var json = JsonSerializer.Serialize(request, JsonOpts);
        var content = new StringContent(json, Encoding.UTF8, "application/json");

        using var response = await _httpClient.PostAsync($"{baseUrl}/chat/completions", content);
        response.EnsureSuccessStatusCode();

        using var stream = await response.Content.ReadAsStreamAsync();
        using var reader = new System.IO.StreamReader(stream);

        while (!reader.EndOfStream)
        {
            var line = await reader.ReadLineAsync();
            if (string.IsNullOrWhiteSpace(line) || !line.StartsWith("data: ")) continue;
            if (line == "data: [DONE]") break;

            var data = line.Substring(6);
            try
            {
                var resp = JsonSerializer.Deserialize<OpenAIChatResponse>(data, JsonOpts);
                var delta = resp?.Choices?[0]?.Delta?.Content;
                if (!string.IsNullOrEmpty(delta))
                    onChunk(delta);
            }
            catch { }
        }
    }

    // 兼容旧版无函数调用
    private async Task StreamChatOllamaLegacy(List<ChatMessage> messages, string characterId, Action<string> onChunk)
    {
        var endpoint = Config.Instance.LLMEndpoint;
        var model = Config.Instance.LLMModel;
        
        var request = new OllamaChatRequest
        {
            Model = model,
            Messages = messages.ConvertAll(m => new OllamaMessage { Role = m.Role, Content = m.Content }),
            Stream = true,
            Options = new OllamaOptions
            {
                Temperature = Config.Instance.LLMTemperature,
                NumPredict = Config.Instance.LLMMaxTokens
            }
        };
        
        var json = JsonSerializer.Serialize(request, JsonOpts);
        var content = new StringContent(json, Encoding.UTF8, "application/json");
        
        using var response = await _httpClient.PostAsync(endpoint, content);
        response.EnsureSuccessStatusCode();
        
        using var stream = await response.Content.ReadAsStreamAsync();
        using var reader = new System.IO.StreamReader(stream);
        
        while (!reader.EndOfStream)
        {
            var line = await reader.ReadLineAsync();
            if (string.IsNullOrWhiteSpace(line)) continue;
            
            try
            {
                var resp = JsonSerializer.Deserialize<OllamaChatResponse>(line, JsonOpts);
                if (resp?.Message?.Content != null)
                    onChunk(resp.Message.Content);
                if (resp?.Done == true) break;
            }
            catch { /* 忽略解析错误行 */ }
        }
    }
    
    private async Task StreamChatOpenAILegacy(List<ChatMessage> messages, string characterId, Action<string> onChunk)
    {
        var apiKey = Config.Instance.OpenAIApiKey;
        var baseUrl = Config.Instance.OpenAIBaseUrl.TrimEnd('/');
        var model = Config.Instance.LLMModel;
        
        _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        
        var request = new OpenAIChatRequest
        {
            Model = model,
            Messages = messages.ConvertAll(m => new OpenAIMessage { Role = m.Role, Content = m.Content }),
            Stream = true,
            Temperature = Config.Instance.LLMTemperature,
            MaxTokens = Config.Instance.LLMMaxTokens
        };
        
        var json = JsonSerializer.Serialize(request, JsonOpts);
        var content = new StringContent(json, Encoding.UTF8, "application/json");
        
        using var response = await _httpClient.PostAsync($"{baseUrl}/chat/completions", content);
        response.EnsureSuccessStatusCode();
        
        using var stream = await response.Content.ReadAsStreamAsync();
        using var reader = new System.IO.StreamReader(stream);
        
        while (!reader.EndOfStream)
        {
            var line = await reader.ReadLineAsync();
            if (string.IsNullOrWhiteSpace(line) || !line.StartsWith("data: ")) continue;
            if (line == "data: [DONE]") break;
            
            var data = line.Substring(6);
            try
            {
                var resp = JsonSerializer.Deserialize<OpenAIChatResponse>(data, JsonOpts);
                var delta = resp?.Choices?[0]?.Delta?.Content;
                if (!string.IsNullOrEmpty(delta))
                    onChunk(delta);
            }
            catch { }
        }
    }
    
    public void ClearHistory(string characterId)
    {
        _conversationHistory.Remove(characterId);
    }
    
    public void ClearAllHistory()
    {
        _conversationHistory.Clear();
    }
    
    public CharacterPersona GetPersona(string characterId) => _personas.GetValueOrDefault(characterId);
    
    public void RegisterPersona(CharacterPersona persona) => _personas[persona.CharacterId] = persona;
}

// ===== Function Calling 结构 =====

public class FunctionDefinition
{
    public string Name { get; set; }
    public string Description { get; set; }
    public Dictionary<string, object> Parameters { get; set; }
}

public class FunctionCall
{
    public string Name { get; set; }
    public string Arguments { get; set; } // JSON 字符串
}

public class ConversationSummary
{
    public string Summary { get; set; }
    public int TurnCount { get; set; }
    public DateTime UpdatedAt { get; set; }
}

// 函数参数类
public class GiveItemArgs { public string ItemId { get; set; } public int Count { get; set; } = 1; }
public class ChangeRelationshipArgs { public string CharacterId { get; set; } public int Delta { get; set; } }
public class SetFlagArgs { public string Flag { get; set; } public bool Value { get; set; } }
public class JumpSceneArgs { public string SceneId { get; set; } }
public class UnlockMemoryArgs { public string MemoryId { get; set; } }
public class PlayVoiceArgs { public string VoiceLine { get; set; } }
public class ShowExpressionArgs { public string Expression { get; set; } }

// Ollama API 扩展
public class OllamaChatRequest
{
    public string Model { get; set; }
    public List<OllamaMessage> Messages { get; set; }
    public bool Stream { get; set; }
    public OllamaOptions Options { get; set; }
    public List<OllamaFunction> Functions { get; set; }
}

public class OllamaMessage
{
    public string Role { get; set; }
    public string Content { get; set; }
}

public class OllamaOptions
{
    public float Temperature { get; set; }
    public int NumPredict { get; set; }
}

public class OllamaFunction
{
    public string Name { get; set; }
    public string Description { get; set; }
    public Dictionary<string, object> Parameters { get; set; }
}

public class OllamaChatResponse
{
    public OllamaMessage Message { get; set; }
    public bool Done { get; set; }
}

// OpenAI API 扩展
public class OpenAIChatRequest
{
    public string Model { get; set; }
    public List<OpenAIMessage> Messages { get; set; }
    public bool Stream { get; set; }
    public float Temperature { get; set; }
    public int MaxTokens { get; set; }
    public List<OpenAIFunction> Functions { get; set; }
    public string FunctionCall { get; set; }
}

public class OpenAIMessage
{
    public string Role { get; set; }
    public string Content { get; set; }
}

public class OpenAIFunction
{
    public string Name { get; set; }
    public string Description { get; set; }
    public Dictionary<string, object> Parameters { get; set; }
}

public class OpenAIChatResponse
{
    public List<OpenAIChoice> Choices { get; set; }
}

public class OpenAIChoice
{
    public OpenAIDelta Delta { get; set; }
    public string FinishReason { get; set; }
}

public class OpenAIDelta
{
    public string Role { get; set; }
    public string Content { get; set; }
    public OpenAIFunctionCall FunctionCall { get; set; }
}

public class OpenAIFunctionCall
{
    public string Name { get; set; }
    public string Arguments { get; set; }
}

// ===== 数据结构 =====

public class CharacterPersona
{
    public string CharacterId { get; set; }
    public string Name { get; set; }
    public string SystemPrompt { get; set; }
    public string[] Traits { get; set; }
    public string VoiceId { get; set; }
    public Dictionary<string, string> ExpressionTriggers { get; set; } = new();
}

public class ChatMessage
{
    public string Role { get; set; } // system/user/assistant
    public string Content { get; set; }
}