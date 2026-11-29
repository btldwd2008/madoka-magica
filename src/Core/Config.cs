using Godot;
using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using FileAccess = Godot.FileAccess;

namespace MadokaMagica.Core;

/// <summary>
/// 全局配置管理：读取 user://config.json，提供默认值
/// </summary>
[GlobalClass]
public partial class Config : Node
{
    public static Config Instance { get; private set; }
    
    // 可配置项
    public string LLMEndpoint { get; set; } = "http://localhost:11434/v1/chat/completions"; // Ollama 默认
    public string LLMModel { get; set; } = "qwen2.5:7b-instruct";
    public float LLMTemperature { get; set; } = 0.8f;
    public int LLMMaxTokens { get; set; } = 512;
    public int LLMMaxHistory { get; set; } = 20;
    public bool LLMStream { get; set; } = true;
    public bool UseLocalLLM { get; set; } = true; // false = OpenAI 兼容云端
    public string OpenAIApiKey { get; set; } = "";
    public string OpenAIBaseUrl { get; set; } = "https://api.openai.com/v1";
    
    public float MasterVolume { get; set; } = 1.0f;
    public float BGMVolume { get; set; } = 0.8f;
    public float SEVolume { get; set; } = 1.0f;
    public float VoiceVolume { get; set; } = 1.0f;
    public bool MuteInBackground { get; set; } = true;
    
    public bool DefaultAutoBattle { get; set; } = false;
    public int AutoBattleSpeed { get; set; } = 1; // 0=1x, 1=2x, 2=4x
    public bool ShowDamageNumbers { get; set; } = true;
    public bool ShowEffectiveness { get; set; } = true;
    public bool ConfirmBeforePull { get; set; } = true;
    public bool SkipStory { get; set; } = false;
    public float TextSpeed { get; set; } = 0.03f; // 秒/字
    public float AutoPlayDelay { get; set; } = 1.5f;
    public bool SkipReadText { get; set; } = false;
    public bool SkipSelectedChoices { get; set; } = false;
    
    // 画面
    public bool VSyncEnabled { get; set; } = true;
    public int FrameRateLimit { get; set; } = 0; // 0=无限制, 1=60, 2=30
    public int RenderScale { get; set; } = 0; // 0=100%, 1=75%, 2=50%
    public bool BloomEnabled { get; set; } = true;
    
    public string Language { get; set; } = "zh_CN";
    public bool EnableEncryption { get; set; } = true;
    
    private const string ConfigPath = "user://config.json";
    
    public override void _Notification(int what)
    {
        if (what == NotificationSceneInstantiated)
        {
            Instance = this;
            ProcessMode = ProcessModeEnum.Always;
        }
    }
    
    public void Load()
    {
        if (FileAccess.FileExists(ConfigPath))
        {
            try
            {
                var file = FileAccess.Open(ConfigPath, FileAccess.ModeFlags.Read);
                var json = file.GetAsText();
                file.Close();
                
                var loaded = JsonConvert.DeserializeObject<ConfigData>(json);
                if (loaded != null) Apply(loaded);
                GD.Print($"[Config] 已加载: {ConfigPath}");
            }
            catch (Exception e)
            {
                GD.PushError($"[Config] 加载失败: {e.Message}");
            }
        }
        else
        {
            Save(); // 生成默认配置
        }
    }
    
    public void Save()
    {
        try
        {
            var data = new ConfigData
            {
                LLMEndpoint = LLMEndpoint,
                LLMModel = LLMModel,
                LLMTemperature = LLMTemperature,
                LLMMaxTokens = LLMMaxTokens,
                LLMMaxHistory = LLMMaxHistory,
                LLMStream = LLMStream,
                UseLocalLLM = UseLocalLLM,
                OpenAIApiKey = OpenAIApiKey,
                OpenAIBaseUrl = OpenAIBaseUrl,
                MasterVolume = MasterVolume,
                BGMVolume = BGMVolume,
                SEVolume = SEVolume,
                VoiceVolume = VoiceVolume,
                MuteInBackground = MuteInBackground,
                DefaultAutoBattle = DefaultAutoBattle,
                AutoBattleSpeed = AutoBattleSpeed,
                ShowDamageNumbers = ShowDamageNumbers,
                ShowEffectiveness = ShowEffectiveness,
                ConfirmBeforePull = ConfirmBeforePull,
                SkipStory = SkipStory,
                TextSpeed = TextSpeed,
                AutoPlayDelay = AutoPlayDelay,
                SkipReadText = SkipReadText,
                SkipSelectedChoices = SkipSelectedChoices,
                VSyncEnabled = VSyncEnabled,
                FrameRateLimit = FrameRateLimit,
                RenderScale = RenderScale,
                BloomEnabled = BloomEnabled,
                Language = Language,
                EnableEncryption = EnableEncryption
            };
            
            var json = JsonConvert.SerializeObject(data, Formatting.Indented);
            var file = FileAccess.Open(ConfigPath, FileAccess.ModeFlags.Write);
            file.StoreString(json);
            file.Close();
            
            GD.Print($"[Config] 已保存: {ConfigPath}");
        }
        catch (Exception e)
        {
            GD.PushError($"[Config] 保存失败: {e.Message}");
        }
    }
    
    private void Apply(ConfigData d)
    {
        LLMEndpoint = d.LLMEndpoint;
        LLMModel = d.LLMModel;
        LLMTemperature = d.LLMTemperature;
        LLMMaxTokens = d.LLMMaxTokens;
        LLMMaxHistory = d.LLMMaxHistory;
        LLMStream = d.LLMStream;
        UseLocalLLM = d.UseLocalLLM;
        OpenAIApiKey = d.OpenAIApiKey;
        OpenAIBaseUrl = d.OpenAIBaseUrl;
        MasterVolume = d.MasterVolume;
        BGMVolume = d.BGMVolume;
        SEVolume = d.SEVolume;
        VoiceVolume = d.VoiceVolume;
        MuteInBackground = d.MuteInBackground;
        DefaultAutoBattle = d.DefaultAutoBattle;
        AutoBattleSpeed = d.AutoBattleSpeed;
        ShowDamageNumbers = d.ShowDamageNumbers;
        ShowEffectiveness = d.ShowEffectiveness;
        ConfirmBeforePull = d.ConfirmBeforePull;
        SkipStory = d.SkipStory;
        TextSpeed = d.TextSpeed;
        AutoPlayDelay = d.AutoPlayDelay;
        SkipReadText = d.SkipReadText;
        SkipSelectedChoices = d.SkipSelectedChoices;
        VSyncEnabled = d.VSyncEnabled;
        FrameRateLimit = d.FrameRateLimit;
        RenderScale = d.RenderScale;
        BloomEnabled = d.BloomEnabled;
        Language = d.Language;
        EnableEncryption = d.EnableEncryption;
    }
    
    public void ApplyVolumes()
    {
        AudioServer.SetBusVolumeDb(AudioServer.GetBusIndex("Master"), Mathf.LinearToDb(MasterVolume));
        AudioServer.SetBusVolumeDb(AudioServer.GetBusIndex("BGM"), Mathf.LinearToDb(BGMVolume));
        AudioServer.SetBusVolumeDb(AudioServer.GetBusIndex("SE"), Mathf.LinearToDb(SEVolume));
        AudioServer.SetBusVolumeDb(AudioServer.GetBusIndex("Voice"), Mathf.LinearToDb(VoiceVolume));
    }
    
    [Serializable]
    private class ConfigData
    {
        public string LLMEndpoint;
        public string LLMModel;
        public float LLMTemperature;
        public int LLMMaxTokens;
        public int LLMMaxHistory;
        public bool LLMStream;
        public bool UseLocalLLM;
        public string OpenAIApiKey;
        public string OpenAIBaseUrl;
        public float MasterVolume;
        public float BGMVolume;
        public float SEVolume;
        public float VoiceVolume;
        public bool MuteInBackground;
        public bool DefaultAutoBattle;
        public int AutoBattleSpeed;
        public bool ShowDamageNumbers;
        public bool ShowEffectiveness;
        public bool ConfirmBeforePull;
        public bool SkipStory;
        public float TextSpeed;
        public float AutoPlayDelay;
        public bool SkipReadText;
        public bool SkipSelectedChoices;
        public bool VSyncEnabled;
        public int FrameRateLimit;
        public int RenderScale;
        public bool BloomEnabled;
        public string Language;
        public bool EnableEncryption;
    }
}