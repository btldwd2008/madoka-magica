using Godot;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using FileAccess = Godot.FileAccess;

namespace MadokaMagica.AI;

/// <summary>
/// AI 资产管线：提示词管理、资产导入校验、自动图集生成、命名规范强制
/// </summary>
[GlobalClass]
public partial class AssetManager : Node
{
    public static AssetManager Instance { get; private set; }
    
    private readonly Dictionary<string, AssetPrompt> _prompts = new();
    private readonly Dictionary<string, AssetSpec> _specs = new();
    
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
        LoadPromptLibrary();
        LoadAssetSpecs();
        GD.Print("[AssetManager] 初始化完成");
    }
    
    private void LoadPromptLibrary()
    {
        var promptsDir = "res://prompts/";
        var dir = DirAccess.Open(promptsDir);
        if (dir == null) return;
        
        dir.ListDirBegin();
        string file = dir.GetNext();
        while (file != "")
        {
            if (!dir.CurrentIsDir() && file.EndsWith(".json"))
            {
                var path = promptsDir + file;
                var f = FileAccess.Open(path, FileAccess.ModeFlags.Read);
                var json = f.GetAsText();
                f.Close();
                
                try
                {
                    var prompt = JsonSerializer.Deserialize<AssetPrompt>(json, JsonOptions);
                    if (prompt != null) _prompts[prompt.Id] = prompt;
                }
                catch (Exception e)
                {
                    GD.PushError($"[AssetManager] 提示词解析失败 {file}: {e.Message}");
                }
            }
            file = dir.GetNext();
        }
        dir.ListDirEnd();
        
        GD.Print($"[AssetManager] 加载提示词: {_prompts.Count} 个");
    }
    
    private void LoadAssetSpecs()
    {
        var specsPath = "res://data_tables/asset_specs.json";
        if (!FileAccess.FileExists(specsPath)) return;
        
        var f = FileAccess.Open(specsPath, FileAccess.ModeFlags.Read);
        var json = f.GetAsText();
        f.Close();
        
        var list = JsonSerializer.Deserialize<List<AssetSpec>>(json, JsonOptions);
        if (list != null)
        {
            foreach (var spec in list) _specs[spec.Id] = spec;
        }
        GD.Print($"[AssetManager] 加载资产规范: {_specs.Count} 个");
    }
    
    // ===== 提示词生成 =====
    
    /// <summary>
    /// 根据角色数据生成立绘/Spine/语音提示词
    /// </summary>
    public AssetPrompt GenerateCharacterPrompts(CharacterData data)
    {
        var prompt = new AssetPrompt
        {
            Id = $"char_{data.Id}",
            Type = "character",
            CharacterId = data.Id,
            CharacterName = data.Name,
            Version = 1,
            Prompts = new Dictionary<string, string>()
        };
        
        // 基础外观描述（用于所有生成的基础）
        var baseDesc = BuildBaseDescription(data);
        
        // 1. 立绘：基础/破损/技能/待机/羁绊
        prompt.Prompts["portrait_base"] = $"{baseDesc}, masterpiece, best quality, anime key visual, detailed face, beautiful eyes, {data.OutfitDesc}, standing pose, white background, high resolution";
        prompt.Prompts["portrait_broken"] = $"{baseDesc}, battle damaged, torn clothes, dirt, scratches, determined expression, fighting spirit, white background";
        prompt.Prompts["portrait_skill1"] = $"{baseDesc}, using {data.SkillNames[0]}, magical effect, dynamic pose, glowing {data.ElementColor}, white background";
        prompt.Prompts["portrait_skill2"] = $"{baseDesc}, using {data.SkillNames[1]}, magical effect, dynamic pose, glowing {data.ElementColor}, white background";
        prompt.Prompts["portrait_ult"] = $"{baseDesc}, ultimate skill activation, overwhelming magical power, {data.ElementColor} aura, dramatic lighting, white background";
        prompt.Prompts["portrait_bond"] = $"{baseDesc}, casual clothes, gentle smile, warm lighting, slice of life atmosphere, white background";
        
        // 2. Spine 骨骼动画参考图（用于建模参考）
        prompt.Prompts["spine_ref_front"] = $"{baseDesc}, character design sheet, front view, T-pose, flat colors, separate layers for head/body/arms/legs, white background";
        prompt.Prompts["spine_ref_side"] = $"{baseDesc}, character design sheet, side view, T-pose, flat colors, white background";
        prompt.Prompts["spine_ref_back"] = $"{baseDesc}, character design sheet, back view, T-pose, flat colors, white background";
        
        // 3. Live2D 参考（如果用 Live2D）
        prompt.Prompts["live2d_layers"] = $"{baseDesc}, Live2D ready layer separation: head, face parts (eyes, eyebrows, mouth), hair front/back, body, arms, legs, outfit parts, transparent background";
        
        // 4. 语音文本（Edge-TTS / CosyVoice 用）
        prompt.Prompts["voice_lines"] = GenerateVoiceLines(data);
        
        _prompts[prompt.Id] = prompt;
        return prompt;
    }
    
    private string BuildBaseDescription(CharacterData data)
    {
        return $"{data.Name}, {data.Age} years old, {data.Height}cm, {data.BodyType}, " +
               $"{data.HairDesc}, {data.EyeDesc}, {data.OutfitDesc}, " +
               $"magical girl, {data.Element} element, {data.WeaponDesc}, " +
               $"{string.Join(", ", data.PersonalityTraits)}, {data.OriginSeries}";
    }
    
    private string GenerateVoiceLines(CharacterData data)
    {
        var lines = new List<string>
        {
            $"# {data.Name} 语音台词",
            $"# 音色: {data.VoiceId}",
            $"# 语速: {data.VoiceSpeed}, 音调: {data.VoicePitch}",
            "",
            "## 战斗通用",
            $"atk_1: {data.BattleQuotes[0]}",
            $"atk_2: {data.BattleQuotes[1]}",
            $"skill: {data.SkillQuote}",
            $"ult: {data.UltQuote}",
            $"hurt: {data.HurtQuote}",
            $"down: {data.DownQuote}",
            $"win: {data.WinQuote}",
            "",
            "## 日常/羁绊",
            $"home_1: {data.HomeQuotes[0]}",
            $"home_2: {data.HomeQuotes[1]}",
            $"home_3: {data.HomeQuotes[2]}",
            $"gift_like: {data.GiftLikeQuote}",
            $"gift_dislike: {data.GiftDislikeQuote}",
            $"bond_max: {data.BondMaxQuote}",
            "",
            "## 剧情专用（按章节生成）"
        };
        return string.Join("\n", lines);
    }
    
    /// <summary>
    /// 生成敌人/怪物提示词
    /// </summary>
    public AssetPrompt GenerateEnemyPrompts(EnemyData data)
    {
        var prompt = new AssetPrompt
        {
            Id = $"enemy_{data.Id}",
            Type = "enemy",
            CharacterId = data.Id,
            CharacterName = data.Name,
            Version = 1,
            Prompts = new Dictionary<string, string>()
        };
        
        var baseDesc = $"{data.Name}, {data.Type}, {data.Size}, {data.BodyDesc}, " +
                       $"{data.Element} element, {data.WeaponDesc}, " +
                       $"witch familiar / magical beast, dark fantasy, grotesque, {data.OriginSeries}";
        
        prompt.Prompts["portrait_base"] = $"{baseDesc}, bestiary illustration, white background, detailed texture";
        prompt.Prompts["portrait_broken"] = $"{baseDesc}, defeated, crumbling, magical energy leaking, white background";
        prompt.Prompts["spine_ref_front"] = $"{baseDesc}, front view, T-pose, separate parts for animation, white background";
        prompt.Prompts["spine_ref_side"] = $"{baseDesc}, side view, T-pose, white background";
        
        _prompts[prompt.Id] = prompt;
        return prompt;
    }
    
    /// <summary>
    /// 生成场景/地图提示词
    /// </summary>
    public AssetPrompt GenerateMapPrompts(MapData data)
    {
        var prompt = new AssetPrompt
        {
            Id = $"map_{data.Id}",
            Type = "map",
            CharacterId = data.Id,
            CharacterName = data.DisplayName,
            Version = 1,
            Prompts = new Dictionary<string, string>()
        };
        
        var baseDesc = $"{data.DisplayName}, {data.Description}, {data.TimeOfDay}, {data.Weather}, " +
                       $"Mitakihara city, magical girl anime background, detailed architecture, atmospheric lighting";
        
        prompt.Prompts["bg_main"] = $"{baseDesc}, game background, 16:9, high resolution, suitable for 2D game";
        prompt.Prompts["bg_node"] = $"{baseDesc}, zoomed in area, node location marker, clean composition";
        prompt.Prompts["minimap"] = $"{data.DisplayName}, minimap icon, top-down view, simplified, symbolic, transparent background";
        
        _prompts[prompt.Id] = prompt;
        return prompt;
    }
    
    /// <summary>
    /// 导出所有提示词为 JSON（供 AI 生成工具批量读取）
    /// </summary>
    public void ExportPrompts(string outputDir = "user://prompts_export/")
    {
        DirAccess.MakeDirRecursiveAbsolute(outputDir);
        
        foreach (var kv in _prompts)
        {
            var path = $"{outputDir}{kv.Key}.json";
            var json = JsonSerializer.Serialize(kv.Value, JsonOptions);
            var f = FileAccess.Open(path, FileAccess.ModeFlags.Write);
            f.StoreString(json);
            f.Close();
        }
        
        // 生成汇总 README
        var readme = new System.Text.StringBuilder();
        readme.AppendLine("# AI 生成提示词库");
        readme.AppendLine($"生成时间: {DateTime.UtcNow:yyyy-MM-dd HH:mm:ss}");
        readme.AppendLine($"总计: {_prompts.Count} 组");
        readme.AppendLine();
        
        foreach (var kv in _prompts.OrderBy(x => x.Key))
        {
            readme.AppendLine($"## {kv.Key} ({kv.Value.Type})");
            readme.AppendLine($"- 角色: {kv.Value.CharacterName}");
            readme.AppendLine($"- 提示词数: {kv.Value.Prompts.Count}");
            foreach (var pk in kv.Value.Prompts.Keys)
                readme.AppendLine($"  - `{pk}`");
            readme.AppendLine();
        }
        
        var readmePath = $"{outputDir}README.md";
        var rf = FileAccess.Open(readmePath, FileAccess.ModeFlags.Write);
        rf.StoreString(readme.ToString());
        rf.Close();
        
        GD.Print($"[AssetManager] 提示词已导出至: {outputDir}");
    }
    
    // ===== 资产导入校验 =====
    
    /// <summary>
    /// 校验导入的资产是否符合规范（命名、尺寸、格式）
    /// </summary>
    public AssetValidationResult ValidateAsset(string assetPath, string expectedSpecId)
    {
        var result = new AssetValidationResult { AssetPath = assetPath, SpecId = expectedSpecId };
        
        if (!_specs.TryGetValue(expectedSpecId, out var spec))
        {
            result.Errors.Add($"未找到规范: {expectedSpecId}");
            return result;
        }
        
        var file = FileAccess.Open(assetPath, FileAccess.ModeFlags.Read);
        if (file == null)
        {
            result.Errors.Add("文件不存在");
            return result;
        }
        
        // 检查文件扩展名
        var ext = Path.GetExtension(assetPath).ToLower();
        if (!spec.AllowedExtensions.Contains(ext))
        {
            result.Errors.Add($"扩展名不匹配: {ext}，允许: {string.Join(", ", spec.AllowedExtensions)}");
        }
        
        // 检查文件大小
        var size = (long)file.GetLength();
        file.Close();
        if (size > spec.MaxSizeBytes)
        {
            result.Warnings.Add($"文件过大: {size} bytes > {spec.MaxSizeBytes} bytes");
        }
        
        // 图片特定检查（需要加载 Texture2D）
        if (spec.Type == "texture")
        {
            var tex = GD.Load<Texture2D>(assetPath);
            if (tex != null)
            {
                var w = tex.GetWidth();
                var h = tex.GetHeight();
                
                if (spec.RequiredWidth > 0 && w != spec.RequiredWidth)
                    result.Warnings.Add($"宽度不符: {w} != {spec.RequiredWidth}");
                if (spec.RequiredHeight > 0 && h != spec.RequiredHeight)
                    result.Warnings.Add($"高度不符: {h} != {spec.RequiredHeight}");
                if (spec.RequirePowerOfTwo && (!IsPowerOfTwo(w) || !IsPowerOfTwo(h)))
                    result.Warnings.Add($"非 2 的幂尺寸: {w}x{h}");
                
                result.Metadata["width"] = w;
                result.Metadata["height"] = h;
            }
        }
        
        // Spine 检查
        if (spec.Type == "spine")
        {
            if (!assetPath.EndsWith(".spine") && !assetPath.EndsWith(".json"))
                result.Errors.Add("Spine 文件需为 .spine 或 .json");
        }
        
        // 音频检查
        if (spec.Type == "audio")
        {
            var audio = GD.Load<AudioStream>(assetPath);
            if (audio == null)
                result.Errors.Add("音频加载失败，格式可能不支持");
        }
        
        result.IsValid = result.Errors.Count == 0;
        return result;
    }
    
    private bool IsPowerOfTwo(int v) => (v & (v - 1)) == 0;
    
    public AssetPrompt GetPrompt(string id) => _prompts.GetValueOrDefault(id);
    public AssetSpec GetSpec(string id) => _specs.GetValueOrDefault(id);
    public IReadOnlyDictionary<string, AssetPrompt> AllPrompts => _prompts;
    
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };
}

// ===== 数据结构 =====

public class AssetPrompt
{
    public string Id { get; set; }
    public string Type { get; set; } // character/enemy/map/vfx/ui
    public string CharacterId { get; set; }
    public string CharacterName { get; set; }
    public int Version { get; set; }
    public Dictionary<string, string> Prompts { get; set; } = new();
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class AssetSpec
{
    public string Id { get; set; }
    public string Type { get; set; } // texture/spine/audio/json
    public string[] AllowedExtensions { get; set; }
    public long MaxSizeBytes { get; set; } = 50 * 1024 * 1024; // 50MB
    public int RequiredWidth { get; set; } = 0;
    public int RequiredHeight { get; set; } = 0;
    public bool RequirePowerOfTwo { get; set; } = false;
    public string Description { get; set; }
}

public class AssetValidationResult
{
    public string AssetPath { get; set; }
    public string SpecId { get; set; }
    public bool IsValid { get; set; }
    public List<string> Errors { get; set; } = new();
    public List<string> Warnings { get; set; } = new();
    public Dictionary<string, object> Metadata { get; set; } = new();
}

// ===== 策划填表用的基础数据结构（对应 CSV）=====

public class CharacterData
{
    public string Id { get; set; }
    public string Name { get; set; }
    public int Age { get; set; }
    public int Height { get; set; }
    public string BodyType { get; set; } // petite/slender/average/athletic
    public string HairDesc { get; set; } // "pink twintails, hair ribbons"
    public string EyeDesc { get; set; } // "pink eyes, gentle"
    public string OutfitDesc { get; set; } // "white pink magical girl dress, frills, soul gem ring"
    public string Element { get; set; } // light/fire/water/wind/dark/holy
    public string ElementColor { get; set; } // "#ff69b4"
    public string WeaponDesc { get; set; } // "bow and arrow, pink energy arrows"
    public string[] PersonalityTraits { get; set; }
    public string OriginSeries { get; set; } = "Mahou Shoujo Madoka Magica";
    public string VoiceId { get; set; } = "zh-CN-XiaoxiaoNeural";
    public float VoiceSpeed { get; set; } = 1.0f;
    public float VoicePitch { get; set; } = 1.0f;
    public string[] SkillNames { get; set; } = new string[2];
    public string[] BattleQuotes { get; set; } = new string[2];
    public string SkillQuote { get; set; }
    public string UltQuote { get; set; }
    public string HurtQuote { get; set; }
    public string DownQuote { get; set; }
    public string WinQuote { get; set; }
    public string[] HomeQuotes { get; set; } = new string[3];
    public string GiftLikeQuote { get; set; }
    public string GiftDislikeQuote { get; set; }
    public string BondMaxQuote { get; set; }
}

public class EnemyData
{
    public string Id { get; set; }
    public string Name { get; set; }
    public string Type { get; set; } // familiar/witch/boss
    public string Size { get; set; } // small/medium/large/huge
    public string BodyDesc { get; set; }
    public string Element { get; set; }
    public string WeaponDesc { get; set; }
    public string OriginSeries { get; set; } = "Mahou Shoujo Madoka Magica";
}

public class MapData
{
    public string Id { get; set; }
    public string DisplayName { get; set; }
    public string Description { get; set; }
    public string TimeOfDay { get; set; } // dawn/day/dusk/night
    public string Weather { get; set; } // clear/cloudy/rain/snow
}