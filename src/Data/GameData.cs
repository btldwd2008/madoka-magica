using Godot;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CsvHelper;
using CsvHelper.Configuration;
using System.Globalization;
using Newtonsoft.Json;
using FileAccess = Godot.FileAccess;

namespace MadokaMagica.Data;

/// <summary>
/// 游戏数据中心：加载 CSV/JSON，提供运行时查询接口，支持热更
/// </summary>
[GlobalClass]
public partial class GameData : Node
{
    public static GameData Instance { get; private set; }
    
    // 角色数据
    private readonly Dictionary<string, CharacterData> _characters = new();
    private readonly Dictionary<string, CharacterFormData> _characterForms = new();
    private readonly Dictionary<string, List<string>> _characterFormIds = new();
    
    // 技能数据
    private readonly Dictionary<string, SkillData> _skills = new();
    
    // 敌人数据
    private readonly Dictionary<string, EnemyData> _enemies = new();
    private readonly Dictionary<string, EnemyGroupData> _enemyGroups = new();
    
    // 地图数据
    private readonly Dictionary<string, MapData> _maps = new();
    private readonly Dictionary<string, MapNodeData> _mapNodes = new();
    private readonly Dictionary<string, List<MapEncounterData>> _mapEncounters = new();
    
    // 物品数据
    private readonly Dictionary<string, ItemData> _items = new();
    
    // 抽卡数据
    private readonly Dictionary<string, GachaPoolData> _gachaPools = new();
    
    // 剧情数据
    private readonly Dictionary<string, StoryChapterData> _storyChapters = new();
    
    // 成长曲线
    private readonly Dictionary<GrowthType, GrowthCurve> _growthCurves = new();

    // 新增：图鉴/音乐/记忆数据
    private readonly Dictionary<string, MemoryData> _memories = new();
    private readonly Dictionary<string, CGData> _cgs = new();
    private readonly Dictionary<string, MusicTrackData> _musicTracks = new();
    
    public bool IsLoaded { get; private set; } = false;
    
    public override void _Notification(int what)
    {
        if (what == NotificationSceneInstantiated)
        {
            Instance = this;
            ProcessMode = ProcessModeEnum.Always;
        }
    }
    
    public async Task LoadAllAsync()
    {
        GD.Print("[GameData] 开始加载游戏数据...");
        
        // 并行加载各类数据
        var tasks = new List<Task>
        {
            Task.Run(LoadCharacters),
            Task.Run(LoadSkills),
            Task.Run(LoadEnemies),
            Task.Run(LoadMaps),
            Task.Run(LoadItems),
            Task.Run(LoadGachaPools),
            Task.Run(LoadStoryChapters),
            Task.Run(LoadGrowthCurves),
            Task.Run(LoadMemories),
            Task.Run(LoadCGs),
            Task.Run(LoadMusicTracks)
        };
        
        await Task.WhenAll(tasks);
        
        // 交叉引用修正
        ResolveReferences();
        
        IsLoaded = true;
        GD.Print($"[GameData] 加载完成: 角色{_characters.Count}, 技能{_skills.Count}, 敌人{_enemies.Count}, 地图{_maps.Count}, 物品{_items.Count}, 卡池{_gachaPools.Count}, 章节{_storyChapters.Count}, 记忆{_memories.Count}, CG{_cgs.Count}, 音乐{_musicTracks.Count}");
    }
    
    private void LoadCharacters()
    {
        LoadCsv("res://data_tables/characters.csv", row =>
        {
            var data = new CharacterData
            {
                Id = row.GetField("id"),
                Name = row.GetField("name"),
                Age = row.GetField<int>("age"),
                Height = row.GetField<int>("height"),
                BodyType = row.GetField("body_type"),
                HairDesc = row.GetField("hair_desc"),
                EyeDesc = row.GetField("eye_desc"),
                OutfitDesc = row.GetField("outfit_desc"),
                Element = row.GetField("element"),
                ElementColor = row.GetField("element_color"),
                WeaponType = row.GetField("weapon_type"),
                WeaponDesc = row.GetField("weapon_desc"),
                PersonalityTraits = row.GetField("personality").Split('|'),
                OriginSeries = row.GetField("origin_series"),
                VoiceId = row.GetField("voice_id"),
                VoiceSpeed = row.GetField<float>("voice_speed"),
                VoicePitch = row.GetField<float>("voice_pitch"),
                VoicePrefix = row.GetField("voice_prefix"),
                SkillNames = row.GetField("skills").Split('|'),
                BattleQuotes = row.GetField("battle_quotes").Split('|'),
                SkillQuote = row.GetField("skill_quote"),
                UltQuote = row.GetField("ult_quote"),
                HurtQuote = row.GetField("hurt_quote"),
                DownQuote = row.GetField("down_quote"),
                WinQuote = row.GetField("win_quote"),
                HomeQuotes = row.GetField("home_quotes").Split('|'),
                GiftLikeQuote = row.GetField("gift_like_quote"),
                GiftDislikeQuote = row.GetField("gift_dislike_quote"),
                BondMaxQuote = row.GetField("bond_max_quote"),
                BaseStats = ParseBaseStats(row),
                GrowthType = Enum.Parse<GrowthType>(row.GetField("growth_type"))
            };
            _characters[data.Id] = data;
        });
        
        // 形态数据
        LoadCsv("res://data_tables/character_forms.csv", row =>
        {
            var data = new CharacterFormData
            {
                CharacterId = row.GetField("character_id"),
                FormId = row.GetField("form_id"),
                FormName = row.GetField("form_name"),
                Description = row.GetField("description"),
                SpinePath = row.GetField("spine_path"),
                PortraitBase = row.GetField("portrait_base"),
                PortraitBroken = row.GetField("portrait_broken"),
                PortraitSkill1 = row.GetField("portrait_skill1"),
                PortraitSkill2 = row.GetField("portrait_skill2"),
                PortraitUlt = row.GetField("portrait_ult"),
                PortraitBond = row.GetField("portrait_bond"),
                StatModifiers = ParseFormModifiers(row),
                Skills = row.GetField("skills").Split('|').Where(s => !string.IsNullOrEmpty(s)).ToList(),
                Ultimate = row.GetField("ultimate"),
                Passives = row.GetField("passives").Split('|').Where(s => !string.IsNullOrEmpty(s)).ToList(),
                UnlockCondition = row.GetField("unlock_condition"),
                IsDefault = row.GetField<bool>("is_default")
            };
            
            var key = $"{data.CharacterId}_{data.FormId}";
            _characterForms[key] = data;
            
            if (!_characterFormIds.ContainsKey(data.CharacterId))
                _characterFormIds[data.CharacterId] = new List<string>();
            _characterFormIds[data.CharacterId].Add(data.FormId);
        });
    }
    
    private void LoadSkills()
    {
        LoadCsv("res://data_tables/skills.csv", row =>
        {
            var data = new SkillData
            {
                Id = row.GetField("id"),
                Name = row.GetField("name"),
                Description = row.GetField("description"),
                Type = Enum.Parse<SkillType>(row.GetField("type")),
                TargetType = Enum.Parse<TargetType>(row.GetField("target_type")),
                TargetCount = row.GetField<int>("target_count"),
                CostType = Enum.Parse<CostType>(row.GetField("cost_type")),
                Cost = row.GetField<int>("cost"),
                Element = row.GetField("element"),
                Multiplier = row.GetField<float>("multiplier"),
                ScalingStat = row.GetField("scaling_stat"),
                CritBonus = row.GetField<float>("crit_bonus"),
                CritDmgBonus = row.GetField<float>("crit_dmg_bonus"),
                EnergyGain = row.GetField<float>("energy_gain"),
                HealMultiplier = row.GetField<float>("heal_multiplier"),
                Buffs = ParseBuffs(row.GetField("buffs")),
                Debuffs = ParseDebuffs(row.GetField("debuffs")),
                AnimationTrigger = row.GetField("animation_trigger"),
                VfxPath = row.GetField("vfx_path"),
                SfxPath = row.GetField("sfx_path"),
                CameraShake = row.GetField<float>("camera_shake"),
                HitStopFrames = row.GetField<int>("hit_stop_frames")
            };
            _skills[data.Id] = data;
        });
    }
    
    private void LoadEnemies()
    {
        LoadCsv("res://data_tables/enemies.csv", row =>
        {
            var data = new EnemyData
            {
                Id = row.GetField("id"),
                Name = row.GetField("name"),
                Type = Enum.Parse<EnemyType>(row.GetField("type")),
                Size = Enum.Parse<EnemySize>(row.GetField("size")),
                BodyDesc = row.GetField("body_desc"),
                Element = row.GetField("element"),
                WeaponType = row.GetField("weapon_type"),
                WeaponDesc = row.GetField("weapon_desc"),
                OriginSeries = row.GetField("origin_series"),
                BaseStats = ParseBaseStats(row),
                Skills = row.GetField("skills").Split('|').Where(s => !string.IsNullOrEmpty(s)).ToList(),
                Ultimate = row.GetField("ultimate"),
                Passives = row.GetField("passives").Split('|').Where(s => !string.IsNullOrEmpty(s)).ToList(),
                SpinePath = row.GetField("spine_path"),
                PortraitBase = row.GetField("portrait_base"),
                PortraitBroken = row.GetField("portrait_broken"),
                VoicePrefix = row.GetField("voice_prefix"),
                AIPattern = row.GetField("ai_pattern"),
                DropTable = ParseDropTable(row.GetField("drop_table"))
            };
            _enemies[data.Id] = data;
        });
        
        LoadCsv("res://data_tables/enemy_groups.csv", row =>
        {
            var data = new EnemyGroupData
            {
                Id = row.GetField("id"),
                Name = row.GetField("name"),
                Description = row.GetField("description"),
                Enemies = ParseEnemyEntries(row.GetField("enemies")),
                BackgroundMusic = row.GetField("bgm"),
                BattleBackground = row.GetField("battle_bg")
            };
            _enemyGroups[data.Id] = data;
        });
    }
    
    private void LoadMaps()
    {
        LoadCsv("res://data_tables/maps.csv", row =>
        {
            var data = new MapData
            {
                Id = row.GetField("id"),
                DisplayName = row.GetField("display_name"),
                Description = row.GetField("description"),
                BackgroundPath = row.GetField("background_path"),
                MinimapPath = row.GetField("minimap_path"),
                BgmPath = row.GetField("bgm_path"),
                UnlockCondition = row.GetField("unlock_condition"),
                RecommendedLevel = row.GetField<int>("recommended_level")
            };
            _maps[data.Id] = data;
        });
        
        LoadCsv("res://data_tables/map_nodes.csv", row =>
        {
            var data = new MapNodeData
            {
                Id = row.GetField("id"),
                MapId = row.GetField("map_id"),
                NodeName = row.GetField("node_name"),
                NodeType = Enum.Parse<MapNodeType>(row.GetField("node_type")),
                PositionX = row.GetField<float>("pos_x"),
                PositionY = row.GetField<float>("pos_y"),
                ConnectedNodes = row.GetField("connections").Split('|').Where(s => !string.IsNullOrEmpty(s)).ToList(),
                EncounterTableId = row.GetField("encounter_table"),
                StoryId = row.GetField("story_id"),
                EventId = row.GetField("event_id"),
                IsStartNode = row.GetField<bool>("is_start"),
                IsBossNode = row.GetField<bool>("is_boss"),
                UnlockCondition = row.GetField("unlock_condition"),
                IconPath = row.GetField("icon_path")
            };
            _mapNodes[data.Id] = data;
            
            if (!_mapEncounters.ContainsKey(data.EncounterTableId))
                _mapEncounters[data.EncounterTableId] = new List<MapEncounterData>();
        });
        
        LoadCsv("res://data_tables/map_encounters.csv", row =>
        {
            var data = new MapEncounterData
            {
                TableId = row.GetField("table_id"),
                EnemyGroupId = row.GetField("enemy_group_id"),
                Weight = row.GetField<int>("weight"),
                MinLevel = row.GetField<int>("min_level"),
                MaxLevel = row.GetField<int>("max_level"),
                SpecialDrop = row.GetField("special_drop"),
                Condition = row.GetField("condition")
            };
            
            if (!_mapEncounters.ContainsKey(data.TableId))
                _mapEncounters[data.TableId] = new List<MapEncounterData>();
            _mapEncounters[data.TableId].Add(data);
        });
    }
    
    private void LoadItems()
    {
        LoadCsv("res://data_tables/items.csv", row =>
        {
            var data = new ItemData
            {
                Id = row.GetField("id"),
                Name = row.GetField("name"),
                Description = row.GetField("description"),
                Type = Enum.Parse<ItemType>(row.GetField("type")),
                Rarity = row.GetField<int>("rarity"),
                IconPath = row.GetField("icon_path"),
                MaxStack = row.GetField<int>("max_stack"),
                SellPrice = row.GetField<int>("sell_price"),
                UseEffect = row.GetField("use_effect"),
                UseTarget = Enum.Parse<ItemTarget>(row.GetField("use_target")),
                UseParams = row.GetField("use_params"),
                CanCarryOver = row.GetField<bool>("can_carry_over")
            };
            _items[data.Id] = data;
        });
    }
    
    private void LoadGachaPools()
    {
        LoadCsv("res://data_tables/gacha_pools.csv", row =>
        {
            var data = new GachaPoolData
            {
                Id = row.GetField("id"),
                Name = row.GetField("name"),
                Description = row.GetField("description"),
                BannerImage = row.GetField("banner_image"),
                CostType = row.GetField("cost_type"),
                SingleCost = row.GetField<int>("single_cost"),
                TenCost = row.GetField<int>("ten_cost"),
                PityCount = row.GetField<int>("pity_count"),
                SoftPityStart = row.GetField<int>("soft_pity_start"),
                RateUpCharacters = ParseRateUps(row.GetField("rate_ups")),
                Items = ParseGachaItems(row.GetField("items")),
                StartTime = row.GetField("start_time"),
                EndTime = row.GetField("end_time"),
                IsPermanent = row.GetField<bool>("is_permanent")
            };
            _gachaPools[data.Id] = data;
        });
    }
    
    private void LoadStoryChapters()
    {
        var dir = DirAccess.Open("res://data_tables/story/");
        if (dir != null)
        {
            dir.ListDirBegin();
            string file = dir.GetNext();
            while (file != "")
            {
                if (!dir.CurrentIsDir() && file.EndsWith(".json"))
                {
                    var path = $"res://data_tables/story/{file}";
                    var f = FileAccess.Open(path, FileAccess.ModeFlags.Read);
                    var json = f.GetAsText();
                    f.Close();
                    
                    try
                    {
                        var chapter = JsonConvert.DeserializeObject<StoryChapterData>(json);
                        if (chapter != null) _storyChapters[chapter.Id] = chapter;
                    }
                    catch (Exception e)
                    {
                        GD.PushError($"[GameData] 剧情解析失败 {file}: {e.Message}");
                    }
                }
                file = dir.GetNext();
            }
            dir.ListDirEnd();
        }
    }
    
    private void LoadGrowthCurves()
    {
        foreach (GrowthType type in Enum.GetValues(typeof(GrowthType)))
        {
            _growthCurves[type] = new GrowthCurve { Type = type };
        }
    }

    private void LoadMemories()
    {
        LoadCsv("res://data_tables/memories.csv", row =>
        {
            var data = new MemoryData
            {
                Id = row.GetField("id"),
                Name = row.GetField("name"),
                Description = row.GetField("description"),
                Category = row.GetField("category"),
                IconPath = row.GetField("icon_path"),
                AttributeText = row.GetField("attribute_text"),
                Rarity = row.GetField<int>("rarity"),
                UnlockCondition = row.GetField("unlock_condition")
            };
            _memories[data.Id] = data;
        });
    }

    private void LoadCGs()
    {
        LoadCsv("res://data_tables/cgs.csv", row =>
        {
            var data = new CGData
            {
                Id = row.GetField("id"),
                Name = row.GetField("name"),
                Description = row.GetField("description"),
                ImagePath = row.GetField("image_path"),
                UnlockCondition = row.GetField("unlock_condition"),
                Category = row.GetField("category")
            };
            _cgs[data.Id] = data;
        });
    }

    private void LoadMusicTracks()
    {
        LoadCsv("res://data_tables/music_tracks.csv", row =>
        {
            var data = new MusicTrackData
            {
                Id = row.GetField("id"),
                Title = row.GetField("title"),
                Composer = row.GetField("composer"),
                AudioPath = row.GetField("audio_path"),
                Category = row.GetField("category"),
                UnlockCondition = row.GetField("unlock_condition")
            };
            _musicTracks[data.Id] = data;
        });
    }
    
    private void ResolveReferences()
    {
        // 验证技能引用
        foreach (var charData in _characters.Values)
        {
            foreach (var skillId in charData.SkillNames)
            {
                if (!_skills.ContainsKey(skillId) && !string.IsNullOrEmpty(skillId))
                    GD.PushWarning($"[GameData] 角色 {charData.Id} 引用不存在的技能: {skillId}");
            }
        }
        
        // 验证形态引用
        foreach (var formData in _characterForms.Values)
        {
            foreach (var skillId in formData.Skills)
            {
                if (!_skills.ContainsKey(skillId) && !string.IsNullOrEmpty(skillId))
                    GD.PushWarning($"[GameData] 形态 {formData.CharacterId}_{formData.FormId} 引用不存在的技能: {skillId}");
            }
        }
    }
    
    // ===== 解析辅助 =====
    
    private void LoadCsv(string path, Action<CsvReader> processRow)
    {
        if (!FileAccess.FileExists(path))
        {
            GD.PushWarning($"[GameData] 文件不存在: {path}");
            return;
        }
        
        var file = FileAccess.Open(path, FileAccess.ModeFlags.Read);
        var text = file.GetAsText();
        file.Close();
        
        using var reader = new StringReader(text);
        using var csv = new CsvReader(reader, new CsvConfiguration(CultureInfo.InvariantCulture)
        {
            HeaderValidated = null,
            MissingFieldFound = null,
            TrimOptions = TrimOptions.Trim
        });
        
        csv.Read();
        csv.ReadHeader();
        
        while (csv.Read())
        {
            try { processRow(csv); }
            catch (Exception e) { GD.PushError($"[GameData] CSV 行解析失败 {path}: {e.Message}"); }
        }
    }
    
    private BaseStats ParseBaseStats(dynamic row)
    {
        return new BaseStats
        {
            HP = row.GetField<int>("base_hp"),
            SP = row.GetField<int>("base_sp"),
            ATK = row.GetField<int>("base_atk"),
            DEF = row.GetField<int>("base_def"),
            MAG = row.GetField<int>("base_mag"),
            MDF = row.GetField<int>("base_mdf"),
            SPD = row.GetField<int>("base_spd"),
            CRT = row.GetField<float>("base_crt"),
            CDMG = row.GetField<float>("base_cdmg")
        };
    }
    
    private FormStatModifiers ParseFormModifiers(dynamic row)
    {
        return new FormStatModifiers
        {
            HPMult = row.GetField<float>("hp_mult"),
            SPMult = row.GetField<float>("sp_mult"),
            ATKMult = row.GetField<float>("atk_mult"),
            DEFMult = row.GetField<float>("def_mult"),
            MAGMult = row.GetField<float>("mag_mult"),
            MDFMult = row.GetField<float>("mdf_mult"),
            SPDMult = row.GetField<float>("spd_mult"),
            CRTMult = row.GetField<float>("crt_mult"),
            CDMGMult = row.GetField<float>("cdmg_mult")
        };
    }
    
    private List<SkillBuffData> ParseBuffs(string csvField)
    {
        var list = new List<SkillBuffData>();
        if (string.IsNullOrEmpty(csvField)) return list;
        
        var parts = csvField.Split(';');
        foreach (var part in parts)
        {
            var kv = part.Split(':');
            if (kv.Length >= 4)
            {
                list.Add(new SkillBuffData
                {
                    Id = kv[0],
                    Name = kv[1],
                    Duration = int.Parse(kv[2]),
                    TargetSelf = bool.Parse(kv[3]),
                    StatModifiers = ParseStatMods(kv.Length > 4 ? kv[4] : "")
                });
            }
        }
        return list;
    }
    
    private List<SkillDebuffData> ParseDebuffs(string csvField)
    {
        var list = new List<SkillDebuffData>();
        if (string.IsNullOrEmpty(csvField)) return list;
        
        var parts = csvField.Split(';');
        foreach (var part in parts)
        {
            var kv = part.Split(':');
            if (kv.Length >= 5)
            {
                list.Add(new SkillDebuffData
                {
                    Id = kv[0],
                    Name = kv[1],
                    Duration = int.Parse(kv[2]),
                    Chance = float.Parse(kv[3]),
                    Type = Enum.Parse<DebuffType>(kv[4]),
                    StatModifiers = ParseStatMods(kv.Length > 5 ? kv[5] : "")
                });
            }
        }
        return list;
    }
    
    private Dictionary<string, float> ParseStatMods(string str)
    {
        var dict = new Dictionary<string, float>();
        if (string.IsNullOrEmpty(str)) return dict;
        
        var parts = str.Split(',');
        foreach (var part in parts)
        {
            var kv = part.Split('=');
            if (kv.Length == 2)
                dict[kv[0]] = float.Parse(kv[1]);
        }
        return dict;
    }
    
    private List<DropEntry> ParseDropTable(string csvField)
    {
        var list = new List<DropEntry>();
        if (string.IsNullOrEmpty(csvField)) return list;
        
        var parts = csvField.Split(';');
        foreach (var part in parts)
        {
            var kv = part.Split(':');
            if (kv.Length >= 3)
            {
                list.Add(new DropEntry
                {
                    ItemId = kv[0],
                    Rate = float.Parse(kv[1]),
                    MinCount = int.Parse(kv[2]),
                    MaxCount = kv.Length > 3 ? int.Parse(kv[3]) : int.Parse(kv[2])
                });
            }
        }
        return list;
    }
    
    private List<EnemyGroupEntry> ParseEnemyEntries(string csvField)
    {
        var list = new List<EnemyGroupEntry>();
        if (string.IsNullOrEmpty(csvField)) return list;
        
        var parts = csvField.Split(';');
        foreach (var part in parts)
        {
            var kv = part.Split(':');
            if (kv.Length >= 3)
            {
                list.Add(new EnemyGroupEntry
                {
                    EnemyId = kv[0],
                    Count = int.Parse(kv[1]),
                    Level = int.Parse(kv[2])
                });
            }
        }
        return list;
    }
    
    private List<GachaRateUp> ParseRateUps(string csvField)
    {
        var list = new List<GachaRateUp>();
        if (string.IsNullOrEmpty(csvField)) return list;
        
        var parts = csvField.Split(';');
        foreach (var part in parts)
        {
            var kv = part.Split(':');
            if (kv.Length >= 3)
            {
                list.Add(new GachaRateUp
                {
                    CharacterId = kv[0],
                    FormId = kv[1],
                    Rate = float.Parse(kv[2])
                });
            }
        }
        return list;
    }
    
    private List<GachaItemData> ParseGachaItems(string csvField)
    {
        var list = new List<GachaItemData>();
        if (string.IsNullOrEmpty(csvField)) return list;
        
        var parts = csvField.Split(';');
        foreach (var part in parts)
        {
            var kv = part.Split(':');
            if (kv.Length >= 4)
            {
                list.Add(new GachaItemData
                {
                    ItemId = kv[0],
                    Rarity = int.Parse(kv[1]),
                    BaseRate = float.Parse(kv[2]),
                    IsCharacter = bool.Parse(kv[3]),
                    CharacterId = kv.Length > 4 ? kv[4] : "",
                    FormId = kv.Length > 5 ? kv[5] : "base"
                });
            }
        }
        return list;
    }
    
    // ===== 查询接口 =====
    
    public CharacterData GetCharacter(string id) => _characters.GetValueOrDefault(id);
    public IReadOnlyDictionary<string, CharacterData> AllCharacters => _characters;
    public List<string> GetCharacterFormIds(string characterId) => _characterFormIds.GetValueOrDefault(characterId, new List<string>());
    public CharacterFormData GetCharacterForm(string characterId, string formId) => _characterForms.GetValueOrDefault($"{characterId}_{formId}");
    
    public SkillData GetSkill(string id) => _skills.GetValueOrDefault(id);
    public IReadOnlyDictionary<string, SkillData> AllSkills => _skills;
    
    public EnemyData GetEnemy(string id) => _enemies.GetValueOrDefault(id);
    public EnemyGroupData GetEnemyGroup(string id) => _enemyGroups.GetValueOrDefault(id);
    public IReadOnlyDictionary<string, EnemyData> AllEnemies => _enemies;
    
    public MapData GetMap(string id) => _maps.GetValueOrDefault(id);
    public MapNodeData GetMapNode(string id) => _mapNodes.GetValueOrDefault(id);
    public List<MapNodeData> GetMapNodes(string mapId) => _mapNodes.Values.Where(n => n.MapId == mapId).ToList();
    public List<MapEncounterData> GetEncounterTable(string tableId) => _mapEncounters.GetValueOrDefault(tableId, new List<MapEncounterData>());
    
    public ItemData GetItem(string id) => _items.GetValueOrDefault(id);
    public IReadOnlyDictionary<string, ItemData> AllItems => _items;
    
    public GachaPoolData GetGachaPool(string id) => _gachaPools.GetValueOrDefault(id);
    public IReadOnlyDictionary<string, GachaPoolData> AllGachaPools => _gachaPools;
    
    public StoryChapterData GetStoryChapter(string id) => _storyChapters.GetValueOrDefault(id);
    public IReadOnlyDictionary<string, StoryChapterData> AllStoryChapters => _storyChapters;
    
    public MemoryData GetMemory(string id) => _memories.GetValueOrDefault(id);
    public IReadOnlyDictionary<string, MemoryData> AllMemories => _memories;
    
    public IReadOnlyDictionary<string, CharacterFormData> AllCharacterForms => _characterForms;
    
    public CGData GetCG(string id) => _cgs.GetValueOrDefault(id);
    public IReadOnlyDictionary<string, CGData> AllCGs => _cgs;
    
    public MusicTrackData GetMusicTrack(string id) => _musicTracks.GetValueOrDefault(id);
    public IReadOnlyDictionary<string, MusicTrackData> AllMusicTracks => _musicTracks;
    
    public GrowthCurve GetGrowthCurve(GrowthType type) => _growthCurves.GetValueOrDefault(type);
    
    // 热更支持
    public void ReloadTable(string tableName)
    {
        switch (tableName)
        {
            case "characters": _characters.Clear(); _characterForms.Clear(); _characterFormIds.Clear(); LoadCharacters(); break;
            case "skills": _skills.Clear(); LoadSkills(); break;
            case "enemies": _enemies.Clear(); _enemyGroups.Clear(); LoadEnemies(); break;
            case "maps": _maps.Clear(); _mapNodes.Clear(); _mapEncounters.Clear(); LoadMaps(); break;
            case "items": _items.Clear(); LoadItems(); break;
            case "gacha": _gachaPools.Clear(); LoadGachaPools(); break;
        }
        ResolveReferences();
        GD.Print($"[GameData] 表 {tableName} 已热更");
    }
}

// ===== 数据结构 =====

public class CharacterData
{
    public string Id { get; set; }
    public string Name { get; set; }
    public int Age { get; set; }
    public int Height { get; set; }
    public string BodyType { get; set; }
    public string HairDesc { get; set; }
    public string EyeDesc { get; set; }
    public string OutfitDesc { get; set; }
    public string Element { get; set; }
    public string ElementColor { get; set; }
    public string WeaponType { get; set; }
    public string WeaponDesc { get; set; }
    public string[] PersonalityTraits { get; set; }
    public string OriginSeries { get; set; }
    public string VoiceId { get; set; }
    public float VoiceSpeed { get; set; }
    public float VoicePitch { get; set; }
    public string VoicePrefix { get; set; }
    public string[] SkillNames { get; set; }
    public string[] BattleQuotes { get; set; }
    public string SkillQuote { get; set; }
    public string UltQuote { get; set; }
    public string HurtQuote { get; set; }
    public string DownQuote { get; set; }
    public string WinQuote { get; set; }
    public string[] HomeQuotes { get; set; }
    public string GiftLikeQuote { get; set; }
    public string GiftDislikeQuote { get; set; }
    public string BondMaxQuote { get; set; }
    public BaseStats BaseStats { get; set; }
    public GrowthType GrowthType { get; set; }
}

public class CharacterFormData
{
    public string CharacterId { get; set; }
    public string FormId { get; set; }
    public string FormName { get; set; }
    public string Description { get; set; }
    public string SpinePath { get; set; }
    public string PortraitBase { get; set; }
    public string PortraitBroken { get; set; }
    public string PortraitSkill1 { get; set; }
    public string PortraitSkill2 { get; set; }
    public string PortraitUlt { get; set; }
    public string PortraitBond { get; set; }
    public FormStatModifiers StatModifiers { get; set; }
    public List<string> Skills { get; set; } = new();
    public string Ultimate { get; set; }
    public List<string> Passives { get; set; } = new();
    public string UnlockCondition { get; set; }
    public bool IsDefault { get; set; }
}

public class BaseStats
{
    public int HP { get; set; }
    public int SP { get; set; }
    public int ATK { get; set; }
    public int DEF { get; set; }
    public int MAG { get; set; }
    public int MDF { get; set; }
    public int SPD { get; set; }
    public float CRT { get; set; }
    public float CDMG { get; set; }
}

public class FormStatModifiers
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

public class SkillData
{
    public string Id { get; set; }
    public string Name { get; set; }
    public string Description { get; set; }
    public SkillType Type { get; set; }
    public TargetType TargetType { get; set; }
    public int TargetCount { get; set; }
    public CostType CostType { get; set; }
    public int Cost { get; set; }
    public string Element { get; set; }
    public float Multiplier { get; set; }
    public string ScalingStat { get; set; }
    public float CritBonus { get; set; }
    public float CritDmgBonus { get; set; }
    public float EnergyGain { get; set; }
    public float HealMultiplier { get; set; }
    public List<SkillBuffData> Buffs { get; set; } = new();
    public List<SkillDebuffData> Debuffs { get; set; } = new();
    public string AnimationTrigger { get; set; }
    public string VfxPath { get; set; }
    public string SfxPath { get; set; }
    public float CameraShake { get; set; }
    public int HitStopFrames { get; set; }
    public int MaxLevel { get; set; } = 10;
}

public class SkillBuffData
{
    public string Id { get; set; }
    public string Name { get; set; }
    public int Duration { get; set; }
    public bool TargetSelf { get; set; }
    public Dictionary<string, float> StatModifiers { get; set; } = new();
}

public class SkillDebuffData
{
    public string Id { get; set; }
    public string Name { get; set; }
    public int Duration { get; set; }
    public float Chance { get; set; }
    public DebuffType Type { get; set; }
    public Dictionary<string, float> StatModifiers { get; set; } = new();
}

public class EnemyData
{
    public string Id { get; set; }
    public string Name { get; set; }
    public EnemyType Type { get; set; }
    public EnemySize Size { get; set; }
    public string BodyDesc { get; set; }
    public string Element { get; set; }
    public string WeaponType { get; set; }
    public string WeaponDesc { get; set; }
    public string OriginSeries { get; set; }
    public BaseStats BaseStats { get; set; }
    public List<string> Skills { get; set; } = new();
    public string Ultimate { get; set; }
    public List<string> Passives { get; set; } = new();
    public string SpinePath { get; set; }
    public string PortraitBase { get; set; }
    public string PortraitBroken { get; set; }
    public string VoicePrefix { get; set; }
    public string AIPattern { get; set; }
    public List<DropEntry> DropTable { get; set; } = new();
}

public class EnemyGroupData
{
    public string Id { get; set; }
    public string Name { get; set; }
    public string Description { get; set; }
    public List<EnemyGroupEntry> Enemies { get; set; } = new();
    public string BackgroundMusic { get; set; }
    public string BattleBackground { get; set; }
}

public class EnemyGroupEntry
{
    public string EnemyId { get; set; }
    public int Count { get; set; }
    public int Level { get; set; }
}

public class MapData
{
    public string Id { get; set; }
    public string DisplayName { get; set; }
    public string Description { get; set; }
    public string BackgroundPath { get; set; }
    public string MinimapPath { get; set; }
    public string BgmPath { get; set; }
    public string UnlockCondition { get; set; }
    public int RecommendedLevel { get; set; }
}

public class MapNodeData
{
    public string Id { get; set; }
    public string MapId { get; set; }
    public string NodeName { get; set; }
    public MapNodeType NodeType { get; set; }
    public float PositionX { get; set; }
    public float PositionY { get; set; }
    public List<string> ConnectedNodes { get; set; } = new();
    public string EncounterTableId { get; set; }
    public string StoryId { get; set; }
    public string EventId { get; set; }
    public bool IsStartNode { get; set; }
    public bool IsBossNode { get; set; }
    public string UnlockCondition { get; set; }
    public string IconPath { get; set; }
}

public class MapEncounterData
{
    public string TableId { get; set; }
    public string EnemyGroupId { get; set; }
    public int Weight { get; set; }
    public int MinLevel { get; set; }
    public int MaxLevel { get; set; }
    public string SpecialDrop { get; set; }
    public string Condition { get; set; }
}

public class ItemData
{
    public string Id { get; set; }
    public string Name { get; set; }
    public string Description { get; set; }
    public ItemType Type { get; set; }
    public int Rarity { get; set; }
    public string IconPath { get; set; }
    public int MaxStack { get; set; } = 99;
    public int SellPrice { get; set; }
    public string UseEffect { get; set; }
    public ItemTarget UseTarget { get; set; }
    public string UseParams { get; set; }
    public bool CanCarryOver { get; set; }
}

public class GachaPoolData
{
    public string Id { get; set; }
    public string Name { get; set; }
    public string Description { get; set; }
    public string BannerImage { get; set; }
    public string CostType { get; set; }
    public int SingleCost { get; set; }
    public int TenCost { get; set; }
    public int PityCount { get; set; }
    public int SoftPityStart { get; set; }
    public List<GachaRateUp> RateUpCharacters { get; set; } = new();
    public List<GachaItemData> Items { get; set; } = new();
    public string StartTime { get; set; }
    public string EndTime { get; set; }
    public bool IsPermanent { get; set; }
}

public class GachaRateUp
{
    public string CharacterId { get; set; }
    public string FormId { get; set; }
    public float Rate { get; set; }
}

public class GachaItemData
{
    public string ItemId { get; set; }
    public int Rarity { get; set; }
    public float BaseRate { get; set; }
    public bool IsCharacter { get; set; }
    public string CharacterId { get; set; }
    public string FormId { get; set; }
}

public class StoryChapterData
{
    public string Id { get; set; }
    public string Title { get; set; }
    public string Description { get; set; }
    public List<StorySceneData> Scenes { get; set; } = new();
    public string UnlockCondition { get; set; }
    public List<string> Rewards { get; set; } = new();
}

public class StorySceneData
{
    public string Id { get; set; }
    public string Background { get; set; }
    public List<StoryDialogueData> Dialogues { get; set; } = new();
    public List<StoryChoiceData> Choices { get; set; } = new();
    public string NextSceneId { get; set; }
    public Dictionary<string, string> Flags { get; set; } = new();
}

public class StoryDialogueData
{
    public string SpeakerId { get; set; } // "narrator", "player", or characterId
    public string Text { get; set; }
    public string Expression { get; set; }
    public string VoiceLine { get; set; }
    public float Delay { get; set; }
    public string Condition { get; set; }
}

public class StoryChoiceData
{
    public string Id { get; set; }
    public string Text { get; set; }
    public string NextSceneId { get; set; }
    public string Condition { get; set; }
    public Dictionary<string, int> FlagChanges { get; set; } = new();
    public Dictionary<string, float> RelationshipChanges { get; set; } = new();
}

public class GrowthCurve
{
    public GrowthType Type { get; set; }
    // 具体曲线参数在 BattleSystem.GetRequiredExp 中实现
}

// ===== 缺失的数据类 =====

public class MemoryData
{
    public string Id { get; set; }
    public string Name { get; set; }
    public string Description { get; set; }
    public string Category { get; set; } // Character, Story, Bond
    public string IconPath { get; set; }
    public string AttributeText { get; set; } // "ATK+10, DEF+5"
    public int Rarity { get; set; }
    public string UnlockCondition { get; set; }
}

public class CGData
{
    public string Id { get; set; }
    public string Name { get; set; }
    public string Description { get; set; }
    public string ImagePath { get; set; }
    public string UnlockCondition { get; set; }
    public string Category { get; set; } // Story, Character, Daily, Event, Ending
}

public class MusicTrackData
{
    public string Id { get; set; }
    public string Title { get; set; }
    public string Composer { get; set; }
    public string AudioPath { get; set; }
    public string Category { get; set; } // Main, Daily, Battle, Boss, Map, Gacha, Story, Ending, Voice
    public string UnlockCondition { get; set; }
}

public class DropEntry
{
    public string ItemId { get; set; }
    public float Rate { get; set; }
    public int MinCount { get; set; } = 1;
    public int MaxCount { get; set; } = 1;
}

public enum EnemyType { Familiar, Witch, Boss, Event }
public enum EnemySize { Small, Medium, Large, Huge }
public enum MapNodeType { Normal, Battle, Elite, Boss, Event, Shop, Rest, Story }
public enum ItemType { Material, Consumable, Equipment, Memory, Gift, Currency, Key }
public enum ItemTarget { Self, Ally, AllAllies, Enemy, AllEnemies, None }

public enum CostType { SP, Energy, HP, None }
public enum SkillType { Active, Passive, Ultimate, Basic }
public enum TargetType { SingleEnemy, AllEnemies, RandomEnemies, SingleAlly, AllAllies, Self }
public enum DebuffType { Stun, Silence, Poison, Burn, Freeze, DefenseDown, SpeedDown, AttackDown, MagicDown }
public enum GrowthType { Balanced, Physical, Magical, Speed, Tank, Support }

public class GachaRecord
{
    public string PoolId { get; set; }
    public string CharacterId { get; set; }
    public string FormId { get; set; }
    public int Rarity { get; set; }
    public bool IsNew { get; set; }
    public string Timestamp { get; set; }
}