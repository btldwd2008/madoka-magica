using Godot;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using FileAccess = Godot.FileAccess;

namespace MadokaMagica.Core;

/// <summary>
/// 存档管理：JSON + 可选 AES-GCM 加密，支持多槽位、新游戏+ 继承
/// </summary>
[GlobalClass]
public partial class SaveManager : Node
{
    public static SaveManager Instance { get; private set; }
    
    public const int MaxSlots = 10;
    public const string SaveDir = "user://saves/";
    public const string GlobalSavePath = "user://global.json"; // 跨周期数据（图鉴、成就、设置）
    
    private byte[] _encryptionKey;
    private bool _useEncryption = true;
    
    // 当前存档数据（内存镜像）
    public SaveData CurrentSave { get; private set; }
    public GlobalSaveData GlobalData { get; private set; }
    
    public event Action<int> OnSaveCompleted;
    public event Action<int> OnLoadCompleted;
    public event Action<string> OnError;
    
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
        _useEncryption = Config.Instance.EnableEncryption;
        if (_useEncryption) DeriveKey();
        
        EnsureSaveDir();
        await LoadGlobalAsync();
        
        GD.Print("[SaveManager] 初始化完成");
    }
    
    private void DeriveKey()
    {
        // 从设备唯一标识派生密钥（简单版，实际可用 PBKDF2）
        var deviceId = OS.GetUniqueId();
        using var sha = SHA256.Create();
        _encryptionKey = sha.ComputeHash(Encoding.UTF8.GetBytes(deviceId + "MadokaMagica_SaveKey"));
    }
    
    private void EnsureSaveDir()
    {
        var dir = DirAccess.Open(SaveDir);
        if (dir == null)
        {
            DirAccess.MakeDirRecursiveAbsolute(SaveDir);
        }
    }
    
    // ===== 全局存档 =====
    
    public async Task LoadGlobalAsync()
    {
        GlobalData = new GlobalSaveData();
        
        if (FileAccess.FileExists(GlobalSavePath))
        {
            try
            {
                var json = await ReadFileAsync(GlobalSavePath);
                GlobalData = JsonSerializer.Deserialize<GlobalSaveData>(json) ?? new GlobalSaveData();
                GD.Print("[SaveManager] 全局存档已加载");
            }
            catch (Exception e)
            {
                GD.PushError($"[SaveManager] 全局存档加载失败: {e.Message}");
            }
        }
    }
    
    public async Task SaveGlobalAsync()
    {
        try
        {
            GlobalData.LastUpdated = DateTime.UtcNow.ToString("o");
            var json = JsonSerializer.Serialize(GlobalData, JsonOptions);
            await WriteFileAsync(GlobalSavePath, json);
            GD.Print("[SaveManager] 全局存档已保存");
        }
        catch (Exception e)
        {
            GD.PushError($"[SaveManager] 全局存档保存失败: {e.Message}");
        }
    }
    
    // ===== 槽位存档 =====
    
    public async Task<SaveData> LoadSlotAsync(int slot)
    {
        if (slot < 0 || slot >= MaxSlots) return null;
        
        var path = $"{SaveDir}slot_{slot}.json";
        if (!FileAccess.FileExists(path)) return null;
        
        try
        {
            var json = await ReadFileAsync(path);
            var save = JsonSerializer.Deserialize<SaveData>(json);
            CurrentSave = save;
            OnLoadCompleted?.Invoke(slot);
            GD.Print($"[SaveManager] 槽位 {slot} 已加载");
            return save;
        }
        catch (Exception e)
        {
            OnError?.Invoke($"加载槽位 {slot} 失败: {e.Message}");
            return null;
        }
    }
    
    public async Task SaveSlotAsync(int slot, SaveData data = null)
    {
        if (slot < 0 || slot >= MaxSlots) return;
        
        data ??= CurrentSave;
        if (data == null) return;
        
        data.Slot = slot;
        data.Timestamp = DateTime.UtcNow.ToString("o");
        data.PlayTimeSeconds += (float)(((long)Time.GetTicksMsec()) - _sessionStartTime) / 1000f;
        
        try
        {
            var json = JsonSerializer.Serialize(data, JsonOptions);
            var path = $"{SaveDir}slot_{slot}.json";
            await WriteFileAsync(path, json);
            
            // 更新全局存档的槽位预览信息
            GlobalData.SlotPreviews[slot] = new SavePreview
            {
                Slot = slot,
                Chapter = data.CurrentChapter,
                PlayTime = data.PlayTimeSeconds,
                Party = data.Party.Select(p => p.Key).ToArray(),
                Timestamp = data.Timestamp
            };
            await SaveGlobalAsync();
            
            OnSaveCompleted?.Invoke(slot);
            GD.Print($"[SaveManager] 槽位 {slot} 已保存");
        }
        catch (Exception e)
        {
            OnError?.Invoke($"保存槽位 {slot} 失败: {e.Message}");
        }
    }
    
    public void DeleteSlot(int slot)
    {
        if (slot < 0 || slot >= MaxSlots) return;
        var path = $"{SaveDir}slot_{slot}.json";
        if (FileAccess.FileExists(path))
        {
            var dir = DirAccess.Open("user://saves/");
            if (dir != null) dir.Remove($"slot_{slot}.json");
        }
        GlobalData.SlotPreviews.Remove(slot);
    }
    
    public SavePreview[] GetSlotPreviews() => GlobalData.SlotPreviews.Values.OrderBy(p => p.Slot).ToArray();
    
    // ===== 新建游戏 / 新游戏+ =====
    
    public SaveData NewGame(bool newGamePlus = false)
    {
        var save = new SaveData
        {
            Slot = -1,
            Timestamp = DateTime.UtcNow.ToString("o"),
            CurrentChapter = "prologue",
            CurrentMapNode = "mitakihara_station",
            PlayTimeSeconds = 0,
            Flags = new Dictionary<string, bool>(),
            Variables = new Dictionary<string, string>(),
            Party = new Dictionary<string, PartyMemberData>(),
            Inventory = new Dictionary<string, int>(),
            Characters = new Dictionary<string, CharacterSaveData>(),
            UnlockedMaps = new List<string> { "mitakihara" },
            UnlockedStories = new List<string>(),
            CompletedBattles = new List<string>(),
            GachaHistory = new List<MadokaMagica.Data.GachaRecord>(),
            StoryFlags = new Dictionary<string, int>(), // 决策标记：选择索引或计数
            RelationshipValues = new Dictionary<string, float>(), // 角色好感度
            NewGamePlusCount = newGamePlus ? (CurrentSave?.NewGamePlusCount ?? 0) + 1 : 0
        };
        
        // 新游戏+ 继承
        if (newGamePlus && CurrentSave != null)
        {
            save.Inventory = new Dictionary<string, int>(CurrentSave.Inventory
                .Where(kv => GlobalData.ItemCarryOver.Contains(kv.Key))
                .ToDictionary(kv => kv.Key, kv => kv.Value));
            save.Characters = new Dictionary<string, CharacterSaveData>(CurrentSave.Characters
                .Where(kv => GlobalData.CharacterCarryOver.Contains(kv.Key))
                .ToDictionary(kv => kv.Key, kv => kv.Value));
            save.UnlockedMaps = new List<string>(CurrentSave.UnlockedMaps);
            save.UnlockedStories = new List<string>(CurrentSave.UnlockedStories);
            // 重置等级但保留技能解锁
            foreach (var kv in save.Characters)
            {
                kv.Value.Level = 1;
                kv.Value.Exp = 0;
            }
        }
        
        // 初始赠送角色（小圆、晓美焰）
        GrantInitialCharacters(save);
        
        CurrentSave = save;
        _sessionStartTime = (long)Time.GetTicksMsec();
        return save;
    }
    
    private void GrantInitialCharacters(SaveData save)
    {
        // 小圆
        save.Characters["madoka"] = new CharacterSaveData
        {
            CharacterId = "madoka",
            FormId = "base",
            Level = 1,
            Exp = 0,
            Breakthrough = 0,
            SkillLevels = new Dictionary<string, int> { { "skill_connect", 1 }, { "skill_heal", 1 }, { "ult_hope", 1 } },
            BondLevel = 0,
            BondExp = 0,
            EquippedMemories = new List<string>(),
            IsUnlocked = true,
            UnlockedForms = new List<string> { "base" }
        };
        
        // 晓美焰
        save.Characters["homura"] = new CharacterSaveData
        {
            CharacterId = "homura",
            FormId = "base",
            Level = 1,
            Exp = 0,
            Breakthrough = 0,
            SkillLevels = new Dictionary<string, int> { { "skill_time_stop", 1 }, { "skill_gun", 1 }, { "ult_rewind", 1 } },
            BondLevel = 0,
            BondExp = 0,
            EquippedMemories = new List<string>(),
            IsUnlocked = true,
            UnlockedForms = new List<string> { "base" }
        };
        
        save.Party["slot_1"] = new PartyMemberData { CharacterId = "madoka", FormId = "base", Slot = 1 };
        save.Party["slot_2"] = new PartyMemberData { CharacterId = "homura", FormId = "base", Slot = 2 };
    }
    
    // ===== 运行时数据访问 =====
    
    public T GetFlag<T>(string key, T defaultValue = default)
    {
        if (CurrentSave == null) return defaultValue;
        if (CurrentSave.Flags.TryGetValue(key, out var v) && v is T tv) return tv;
        return defaultValue;
    }
    
    public void SetFlag(string key, bool value)
    {
        if (CurrentSave != null) CurrentSave.Flags[key] = value;
    }
    
    public int GetStoryFlag(string key) => CurrentSave?.StoryFlags.GetValueOrDefault(key) ?? 0;
    public void SetStoryFlag(string key, int value) { if (CurrentSave != null) CurrentSave.StoryFlags[key] = value; }
    public void IncrementStoryFlag(string key) { if (CurrentSave != null) CurrentSave.StoryFlags[key] = GetStoryFlag(key) + 1; }
    public void DecrementStoryFlag(string key) { if (CurrentSave != null) CurrentSave.StoryFlags[key] = GetStoryFlag(key) - 1; }
    
    public float GetRelationship(string characterId) => CurrentSave?.RelationshipValues.GetValueOrDefault(characterId) ?? 0f;
    public void ModifyRelationship(string characterId, float delta) 
    { 
        if (CurrentSave == null) return;
        var current = GetRelationship(characterId);
        CurrentSave.RelationshipValues[characterId] = Math.Clamp(current + delta, -100f, 100f);
    }
    
    public void AddItem(string itemId, int count = 1)
    {
        if (CurrentSave == null) return;
        CurrentSave.Inventory[itemId] = CurrentSave.Inventory.GetValueOrDefault(itemId) + count;
        EventBus.Instance.Emit(GameEvents.ItemAdded, itemId, count);
    }
    
    public bool UseItem(string itemId, int count = 1)
    {
        if (CurrentSave == null) return false;
        if (!CurrentSave.Inventory.TryGetValue(itemId, out var current) || current < count) return false;
        CurrentSave.Inventory[itemId] = current - count;
        if (CurrentSave.Inventory[itemId] <= 0) CurrentSave.Inventory.Remove(itemId);
        EventBus.Instance.Emit(GameEvents.ItemRemoved, itemId, count);
        return true;
    }
    
    public int GetItemCount(string itemId) => CurrentSave?.Inventory.GetValueOrDefault(itemId) ?? 0;
    
    // ===== 加密读写 =====
    
    private async Task<string> ReadFileAsync(string path)
    {
        var file = FileAccess.Open(path, FileAccess.ModeFlags.Read);
        if (file == null) return "";
        var bytes = file.GetBuffer((long)file.GetLength());
        file.Close();
        
        if (_useEncryption && bytes.Length > 0) bytes = Decrypt(bytes);
        return Encoding.UTF8.GetString(bytes);
    }
    
    private async Task WriteFileAsync(string path, string json)
    {
        var bytes = Encoding.UTF8.GetBytes(json);
        if (_useEncryption) bytes = Encrypt(bytes);
        
        var file = FileAccess.Open(path, FileAccess.ModeFlags.Write);
        file.StoreBuffer(bytes);
        file.Close();
    }
    
    private byte[] Encrypt(byte[] plaintext)
    {
        using var aes = Aes.Create();
        aes.Key = _encryptionKey;
        aes.GenerateIV();
        
        using var encryptor = aes.CreateEncryptor();
        var ciphertext = encryptor.TransformFinalBlock(plaintext, 0, plaintext.Length);
        
        // IV (16) + ciphertext
        var result = new byte[16 + ciphertext.Length];
        Buffer.BlockCopy(aes.IV, 0, result, 0, 16);
        Buffer.BlockCopy(ciphertext, 0, result, 16, ciphertext.Length);
        return result;
    }
    
    private byte[] Decrypt(byte[] ciphertextWithIv)
    {
        if (ciphertextWithIv.Length < 16) return ciphertextWithIv;
        
        using var aes = Aes.Create();
        aes.Key = _encryptionKey;
        
        var iv = new byte[16];
        var ciphertext = new byte[ciphertextWithIv.Length - 16];
        Buffer.BlockCopy(ciphertextWithIv, 0, iv, 0, 16);
        Buffer.BlockCopy(ciphertextWithIv, 16, ciphertext, 0, ciphertext.Length);
        aes.IV = iv;
        
        using var decryptor = aes.CreateDecryptor();
        return decryptor.TransformFinalBlock(ciphertext, 0, ciphertext.Length);
    }
    
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
    };
    
    private long _sessionStartTime = 0;
    
    public override void _EnterTree()
    {
        _sessionStartTime = (long)Time.GetTicksMsec();
    }
}

// ===== 存档数据结构 =====

public class SaveData
{
    public int Slot { get; set; }
    public string Timestamp { get; set; }
    public string CurrentChapter { get; set; }
    public string CurrentMapNode { get; set; }
    public float PlayTimeSeconds { get; set; }
    public Dictionary<string, bool> Flags { get; set; } = new();
    public Dictionary<string, string> Variables { get; set; } = new();
    public Dictionary<string, PartyMemberData> Party { get; set; } = new();
    public Dictionary<string, int> Inventory { get; set; } = new();
    public Dictionary<string, CharacterSaveData> Characters { get; set; } = new();
    public List<string> UnlockedMaps { get; set; } = new();
    public List<string> UnlockedStories { get; set; } = new();
    public List<string> CompletedBattles { get; set; } = new();
    public List<MadokaMagica.Data.GachaRecord> GachaHistory { get; set; } = new();
    public Dictionary<string, int> StoryFlags { get; set; } = new(); // 决策标记：选择索引或计数
    public Dictionary<string, float> RelationshipValues { get; set; } = new(); // 角色好感度
    public int NewGamePlusCount { get; set; } = 0;

    // GrowthSystem 兼容字段
    public Dictionary<string, int> BondLevels { get; set; } = new();
    public Dictionary<string, long> BondExp { get; set; } = new();
    public Dictionary<string, Dictionary<string, int>> SkillLevels { get; set; } = new();
    public Dictionary<string, List<string>> EquippedMemories { get; set; } = new();
    public HashSet<string> UnlockedForms { get; set; } = new();
    public Dictionary<string, int> Breakthroughs { get; set; } = new();
    public Dictionary<string, long> CharacterExp { get; set; } = new();
    public Dictionary<string, string> CurrentForms { get; set; } = new();
    public Dictionary<string, List<string>> EquippedSkills { get; set; } = new();

    // Album 系统
    public HashSet<string> OwnedMemories { get; set; } = new();
    public HashSet<string> UnlockedCGs { get; set; } = new();
    public HashSet<string> UnlockedMusic { get; set; } = new();
    public HashSet<string> DefeatedEnemies { get; set; } = new(); // enemyId -> count (存为 "enemyId:count")
}

public class CharacterSaveData
{
    public string CharacterId { get; set; }
    public string FormId { get; set; }
    public int Level { get; set; }
    public long Exp { get; set; }
    public int Breakthrough { get; set; } // 0-6
    public Dictionary<string, int> SkillLevels { get; set; } = new();
    public int BondLevel { get; set; }
    public long BondExp { get; set; }
    public List<string> EquippedMemories { get; set; } = new(); // 装备的回忆/装备
    public bool IsUnlocked { get; set; }
    public List<string> UnlockedForms { get; set; } = new();
}

public class PartyMemberData
{
    public string CharacterId { get; set; }
    public string FormId { get; set; }
    public int Slot { get; set; } // 1-4
}

public class GlobalSaveData
{
    public Dictionary<int, SavePreview> SlotPreviews { get; set; } = new();
    public HashSet<string> UnlockedCGs { get; set; } = new();
    public HashSet<string> UnlockedBGMs { get; set; } = new();
    public HashSet<string> UnlockedCharacters { get; set; } = new();
    public HashSet<string> UnlockedEnemies { get; set; } = new();
    public Dictionary<string, int> TotalDefeats { get; set; } = new();
    public Dictionary<string, long> TotalDamageDealt { get; set; } = new();
    public List<string> ItemCarryOver { get; set; } = new() { "grief_seed", "magic_gem" }; // 新游戏+可继承的物品
    public List<string> CharacterCarryOver { get; set; } = new(); // 新游戏+可继承的角色
    public string LastUpdated { get; set; }
}

public class SavePreview
{
    public int Slot { get; set; }
    public string Chapter { get; set; }
    public float PlayTime { get; set; }
    public string[] Party { get; set; }
    public string Timestamp { get; set; }
}