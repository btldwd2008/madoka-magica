extends Control

# 图鉴场景：CG、音乐、记忆、敌人、成就

@onready var cg_grid = $TabContainer/CGTab/CGGrid
@onready var music_list = $TabContainer/MusicTab/MusicList
@onready var memory_grid = $TabContainer/MemoryTab/MemoryGrid
@onready var enemy_grid = $TabContainer/EnemyTab/EnemyGrid
@onready var achievement_list = $TabContainer/AchievementTab/AchievementList
@onready var progress_label = $TopBar/ProgressLabel
@onready var close_btn = $TopBar/CloseBtn

# 详情面板
@onready var cg_detail_panel = $DetailPanel
@onready var cg_detail_image = $DetailPanel/DetailContent/DetailImage
@onready var cg_detail_name = $DetailPanel/DetailContent/DetailName
@onready var cg_detail_desc = $DetailPanel/DetailContent/DetailDesc
@onready var cg_detail_unlock = $DetailPanel/DetailContent/DetailUnlock
@onready var audio_player = $DetailPanel/DetailContent/AudioPlayer
@onready var play_btn = $DetailPanel/DetailContent/PlayBtn
@onready var music_progress = $DetailPanel/DetailContent/MusicProgress

@onready var enemy_detail_panel = $EnemyDetailPanel
@onready var enemy_detail_image = $EnemyDetailPanel/EnemyDetailContent/EnemyDetailImage
@onready var enemy_detail_name = $EnemyDetailPanel/EnemyDetailContent/EnemyDetailName
@onready var enemy_detail_type = $EnemyDetailPanel/EnemyDetailContent/EnemyDetailType
@onready var enemy_detail_desc = $EnemyDetailPanel/EnemyDetailContent/EnemyDetailDesc
@onready var enemy_detail_stats = $EnemyDetailPanel/EnemyDetailContent/EnemyDetailStats
@onready var enemy_detail_drops = $EnemyDetailPanel/EnemyDetailContent/EnemyDetailDrops

@onready var achievement_detail_panel = $AchievementDetailPanel
@onready var achievement_detail_icon = $AchievementDetailPanel/AchievementDetailContent/AchievementDetailIcon
@onready var achievement_detail_name = $AchievementDetailPanel/AchievementDetailContent/AchievementDetailName
@onready var achievement_detail_desc = $AchievementDetailPanel/AchievementDetailContent/AchievementDetailDesc
@onready var achievement_detail_reward = $AchievementDetailPanel/AchievementDetailContent/AchievementDetailReward

var current_detail_type: String = ""
var current_detail_id: String = ""

func _ready():
    Game.Instance.connect("GameStateChanged", Callable(self, "_on_game_state_changed"))
    close_btn.pressed.connect(_on_close_pressed)
    play_btn.pressed.connect(_on_play_pressed)
    music_progress.value_changed.connect(_on_music_progress_changed)
    $TabContainer.tab_changed.connect(_on_tab_changed)
    
    refresh_all()

func _on_game_state_changed(new_state):
    if new_state == Game.GameState.Album:
        refresh_all()

func _on_tab_changed(tab_index):
    hide_all_details()
    refresh_current_tab()

func refresh_all():
    refresh_cgs()
    refresh_music()
    refresh_memories()
    refresh_enemies()
    refresh_achievements()
    update_progress()

func refresh_current_tab():
    match $TabContainer.current_tab:
        0: refresh_cgs()
        1: refresh_music()
        2: refresh_memories()
        3: refresh_enemies()
        4: refresh_achievements()

func update_progress():
    var save = SaveManager.Instance.CurrentSave
    if not save: return
    
    var total_cgs = GameData.Instance.GetAllCGs().size()
    var unlocked_cgs = save.UnlockedCGs.size()
    var total_music = GameData.Instance.GetAllMusicTracks().size()
    var unlocked_music = save.UnlockedBGMs.size()
    var total_memories = GameData.Instance.GetAllMemories().size()
    var owned_memories = save.OwnedMemories.size()
    var total_enemies = GameData.Instance.GetAllEnemies().size()
    var defeated_enemies = save.DefeatedEnemies.size()
    var total_achievements = GameData.Instance.GetAllAchievements().size()
    var unlocked_achievements = 0 # TODO: 成就系统
    
    progress_label.text = "CG: %d/%d  音乐: %d/%d  记忆: %d/%d  敌人: %d/%d  成就: %d/%d" % [
        unlocked_cgs, total_cgs, unlocked_music, total_music,
        owned_memories, total_memories, defeated_enemies, total_enemies,
        unlocked_achievements, total_achievements
    ]

func refresh_cgs():
    clear_grid(cg_grid)
    var save = SaveManager.Instance.CurrentSave
    if not save: return
    
    for cg_data in GameData.Instance.GetAllCGs().values():
        var unlocked = save.UnlockedCGs.has(cg_data.Id)
        var btn = create_cg_button(cg_data, unlocked)
        cg_grid.add_child(btn)

func create_cg_button(cg_data, unlocked: bool) -> Button:
    var btn = Button.new()
    btn.custom_minimum_size = Vector2(240, 160)
    btn.flat = false
    
    var texture = TextureRect.new()
    texture.custom_minimum_size = Vector2(240, 160)
    texture.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_COVERED
    texture.expand_mode = TextureRect.EXPAND_KEEP_SIZE
    if unlocked and cg_data.ImagePath != "":
        texture.texture = load(cg_data.ImagePath)
    else:
        texture.texture = load("res://assets/ui/album/cg_locked.png")
        texture.modulate = Color(0.3, 0.3, 0.3, 1)
    btn.add_child(texture)
    
    var overlay = ColorRect.new()
    overlay.custom_minimum_size = Vector2(240, 160)
    overlay.color = Color(0, 0, 0, 0)
    btn.add_child(overlay)
    
    if not unlocked:
        var lock = TextureRect.new()
        lock.custom_minimum_size = Vector2(48, 48)
        lock.anchors_preset = Control.PRESET_CENTER
        lock.texture = load("res://assets/ui/icons/lock.png")
        btn.add_child(lock)
    
    btn.gui_input.connect(Callable(self, "_on_cg_gui_input").bind(cg_data.Id, unlocked))
    return btn

func _on_cg_gui_input(event: InputEvent, cg_id: String, unlocked: bool):
    if event is InputEventMouseButton and event.pressed and event.button_index == MOUSE_BUTTON_LEFT:
        show_cg_detail(cg_id, unlocked)

func show_cg_detail(cg_id: String, unlocked: bool):
    current_detail_type = "cg"
    current_detail_id = cg_id
    
    var cg_data = GameData.Instance.GetCG(cg_id)
    if not cg_data: return
    
    cg_detail_name.text = cg_data.Name
    cg_detail_desc.text = cg_data.Description
    var unlock_text = "无"
    if cg_data.UnlockCondition != "":
        unlock_text = cg_data.UnlockCondition
    cg_detail_unlock.text = "解锁条件: " + unlock_text
    
    if unlocked and cg_data.ImagePath != "":
        cg_detail_image.texture = load(cg_data.ImagePath)
        cg_detail_image.modulate = Color(1, 1, 1, 1)
    else:
        cg_detail_image.texture = load("res://assets/ui/album/cg_locked.png")
        cg_detail_image.modulate = Color(0.5, 0.5, 0.5, 1)
    
    cg_detail_panel.visible = true
    hide_other_details("cg")

func refresh_music():
    for child in music_list.get_children():
        child.queue_free()
    
    var save = SaveManager.Instance.CurrentSave
    if not save: return
    
    for track_data in GameData.Instance.GetAllMusicTracks().values():
        var unlocked = save.UnlockedBGMs.has(track_data.Id)
        var item = create_music_item(track_data, unlocked)
        music_list.add_child(item)

func create_music_item(track_data, unlocked: bool) -> HBoxContainer:
    var hbox = HBoxContainer.new()
    hbox.add_theme_constant_override("separation", 15)
    hbox.custom_minimum_size = Vector2(0, 60)
    
    var play_icon = TextureButton.new()
    play_icon.custom_minimum_size = Vector2(48, 48)
    play_icon.texture_normal = load("res://assets/ui/icons/play.png")
    play_icon.texture_hover = load("res://assets/ui/icons/play_h.png")
    play_icon.disabled = not unlocked
    play_icon.pressed.connect(Callable(self, "_on_music_play").bind(track_data.Id, track_data.AudioPath))
    hbox.add_child(play_icon)
    
    var vbox = VBoxContainer.new()
    var name_label = Label.new()
    name_label.text = track_data.Title
    name_label.add_theme_font_size_override("font_size", 18)
    var name_color = Color(0.5, 0.5, 0.5)
    if unlocked:
        name_color = Color(1, 0.95, 0.9)
    name_label.add_theme_color_override("font_color", name_color)
    vbox.add_child(name_label)
    
    var info_label = Label.new()
    info_label.text = "作曲: %s  |  类别: %s" % [track_data.Composer, track_data.Category]
    info_label.add_theme_font_size_override("font_size", 14)
    info_label.add_theme_color_override("font_color", Color(0.8, 0.7, 0.9))
    vbox.add_child(info_label)
    
    if not unlocked:
        var lock_label = Label.new()
        var lock_text = "未解锁"
        if track_data.UnlockCondition != "":
            lock_text = track_data.UnlockCondition
        lock_label.text = "🔒 " + lock_text
        lock_label.add_theme_font_size_override("font_size", 14)
        lock_label.add_theme_color_override("font_color", Color(0.7, 0.6, 0.8))
        vbox.add_child(lock_label)
    
    hbox.add_child(vbox)
    hbox.h_size_flags = Control.SIZE_EXPAND_FILL
    
    return hbox

func _on_music_play(track_id: String, audio_path: String):
    current_detail_type = "music"
    current_detail_id = track_id
    
    var track_data = GameData.Instance.GetMusicTrack(track_id)
    if not track_data: return
    
    cg_detail_name.text = track_data.Title
    cg_detail_desc.text = "作曲: %s\n类别: %s" % [track_data.Composer, track_data.Category]
    cg_detail_unlock.text = ""
    
    if track_data.AudioPath != "":
        var stream = load(track_data.AudioPath)
        if stream:
            audio_player.stream = stream
            audio_player.play()
            play_btn.text = "暂停"
            play_btn.visible = true
            music_progress.visible = true
            music_progress.max_value = audio_player.get_stream_length()
    
    cg_detail_image.texture = load("res://assets/ui/album/music_bg.png")
    cg_detail_panel.visible = true
    hide_other_details("music")

func _on_play_pressed():
    if audio_player.playing:
        audio_player.pause()
        play_btn.text = "播放"
    else:
        audio_player.play()
        play_btn.text = "暂停"

func _on_music_progress_changed(value: float):
    if audio_player.playing:
        audio_player.seek(value)

func refresh_memories():
    clear_grid(memory_grid)
    var save = SaveManager.Instance.CurrentSave
    if not save: return
    
    for mem_data in GameData.Instance.GetAllMemories().values():
        var owned = save.OwnedMemories.has(mem_data.Id)
        var btn = create_memory_button(mem_data, owned)
        memory_grid.add_child(btn)

func create_memory_button(mem_data, owned: bool) -> Button:
    var btn = Button.new()
    btn.custom_minimum_size = Vector2(180, 220)
    btn.flat = false
    
    var vbox = VBoxContainer.new()
    btn.add_child(vbox)
    
    var icon = TextureRect.new()
    icon.custom_minimum_size = Vector2(120, 120)
    icon.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
    if owned and mem_data.IconPath != "":
        icon.texture = load(mem_data.IconPath)
    else:
        icon.texture = load("res://assets/ui/album/memory_locked.png")
        icon.modulate = Color(0.4, 0.4, 0.4, 1)
    vbox.add_child(icon)
    
    var name_label = Label.new()
    name_label.text = mem_data.Name
    name_label.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
    name_label.add_theme_font_size_override("font_size", 16)
    var name_color = Color(0.5, 0.5, 0.5)
    if owned:
        name_color = Color(1, 0.95, 0.9)
    name_label.add_theme_color_override("font_color", name_color)
    name_label.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
    vbox.add_child(name_label)
    
    var attr_label = Label.new()
    attr_label.text = mem_data.AttributeText
    attr_label.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
    attr_label.add_theme_font_size_override("font_size", 12)
    var attr_color = Color(0.5, 0.5, 0.5)
    if owned:
        attr_color = Color(0.7, 1, 0.7)
    attr_label.add_theme_color_override("font_color", attr_color)
    vbox.add_child(attr_label)
    
    if not owned:
        var lock = TextureRect.new()
        lock.custom_minimum_size = Vector2(32, 32)
        lock.anchors_preset = Control.PRESET_CENTER
        lock.texture = load("res://assets/ui/icons/lock.png")
        btn.add_child(lock)
    
    btn.gui_input.connect(Callable(self, "_on_memory_gui_input").bind(mem_data.Id, owned))
    return btn

func _on_memory_gui_input(event: InputEvent, mem_id: String, owned: bool):
    if event is InputEventMouseButton and event.pressed and event.button_index == MOUSE_BUTTON_LEFT:
        show_memory_detail(mem_id, owned)

func show_memory_detail(mem_id: String, owned: bool):
    current_detail_type = "memory"
    current_detail_id = mem_id
    
    var mem_data = GameData.Instance.GetMemory(mem_id)
    if not mem_data: return
    
    cg_detail_name.text = mem_data.Name
    cg_detail_desc.text = mem_data.Description + "\n\n效果: " + mem_data.AttributeText
    var mem_unlock_text = "无"
    if mem_data.UnlockCondition != "":
        mem_unlock_text = mem_data.UnlockCondition
    cg_detail_unlock.text = "解锁条件: " + mem_unlock_text
    cg_detail_unlock.visible = not owned
    
    if owned and mem_data.IconPath != "":
        cg_detail_image.texture = load(mem_data.IconPath)
    else:
        cg_detail_image.texture = load("res://assets/ui/album/memory_locked.png")
    
    cg_detail_panel.visible = true
    hide_other_details("memory")

func refresh_enemies():
    clear_grid(enemy_grid)
    var save = SaveManager.Instance.CurrentSave
    if not save: return
    
    for enemy_data in GameData.Instance.GetAllEnemies().values():
        var defeated_count = 0
        for key in save.DefeatedEnemies:
            if key.begins_with(enemy_data.Id + ":"):
                defeated_count = key.split(":")[1].to_int()
                break
        var defeated = defeated_count > 0
        var btn = create_enemy_button(enemy_data, defeated, defeated_count)
        enemy_grid.add_child(btn)

func create_enemy_button(enemy_data, defeated: bool, count: int) -> Button:
    var btn = Button.new()
    btn.custom_minimum_size = Vector2(180, 220)
    btn.flat = false
    
    var vbox = VBoxContainer.new()
    btn.add_child(vbox)
    
    var icon = TextureRect.new()
    icon.custom_minimum_size = Vector2(120, 120)
    icon.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
    if defeated and enemy_data.PortraitBase != "":
        icon.texture = load(enemy_data.PortraitBase)
    else:
        icon.texture = load("res://assets/ui/album/enemy_silhouette.png")
        icon.modulate = Color(0.3, 0.3, 0.3, 1)
    vbox.add_child(icon)
    
    var name_label = Label.new()
    name_label.text = enemy_data.Name
    name_label.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
    name_label.add_theme_font_size_override("font_size", 16)
    var enemy_color = Color(0.5, 0.5, 0.5)
    if defeated:
        enemy_color = Color(1, 0.95, 0.9)
    name_label.add_theme_color_override("font_color", enemy_color)
    vbox.add_child(name_label)
    
    var count_label = Label.new()
    count_label.text = "击败: %d" % count
    count_label.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
    count_label.add_theme_font_size_override("font_size", 14)
    count_label.add_theme_color_override("font_color", Color(0.8, 0.7, 0.9))
    vbox.add_child(count_label)
    
    if not defeated:
        var lock = TextureRect.new()
        lock.custom_minimum_size = Vector2(32, 32)
        lock.anchors_preset = Control.PRESET_CENTER
        lock.texture = load("res://assets/ui/icons/lock.png")
        btn.add_child(lock)
    
    btn.gui_input.connect(Callable(self, "_on_enemy_gui_input").bind(enemy_data.Id, defeated))
    return btn

func _on_enemy_gui_input(event: InputEvent, enemy_id: String, defeated: bool):
    if event is InputEventMouseButton and event.pressed and event.button_index == MOUSE_BUTTON_LEFT:
        show_enemy_detail(enemy_id, defeated)

func show_enemy_detail(enemy_id: String, defeated: bool):
    current_detail_type = "enemy"
    current_detail_id = enemy_id
    
    var enemy_data = GameData.Instance.GetEnemy(enemy_id)
    if not enemy_data: return
    
    enemy_detail_name.text = enemy_data.Name
    enemy_detail_type.text = "类型: %s  |  大小: %s" % [enemy_data.Type, enemy_data.Size]
    enemy_detail_desc.text = enemy_data.Description
    
    if defeated and enemy_data.PortraitBase != "":
        enemy_detail_image.texture = load(enemy_data.PortraitBase)
    else:
        enemy_detail_image.texture = load("res://assets/ui/album/enemy_silhouette.png")
        enemy_detail_image.modulate = Color(0.5, 0.5, 0.5, 1)
    
    # 属性
    for child in enemy_detail_stats.get_children():
        child.queue_free()
    add_stat_row(enemy_detail_stats, "HP", str(enemy_data.BaseStats.HP))
    add_stat_row(enemy_detail_stats, "攻击", str(enemy_data.BaseStats.ATK))
    add_stat_row(enemy_detail_stats, "防御", str(enemy_data.BaseStats.DEF))
    add_stat_row(enemy_detail_stats, "魔力", str(enemy_data.BaseStats.MAG))
    add_stat_row(enemy_detail_stats, "魔防", str(enemy_data.BaseStats.MDF))
    add_stat_row(enemy_detail_stats, "速度", str(enemy_data.BaseStats.SPD))
    add_stat_row(enemy_detail_stats, "暴击", "%.1f%%" % (enemy_data.BaseStats.CRT * 100))
    add_stat_row(enemy_detail_stats, "爆伤", "%.1f%%" % (enemy_data.BaseStats.CDMG * 100))
    
    # 掉落
    for child in enemy_detail_drops.get_children():
        child.queue_free()
    var drops_label = Label.new()
    drops_label.text = "可能掉落:"
    drops_label.add_theme_font_size_override("font_size", 16)
    drops_label.add_theme_color_override("font_color", Color(1, 0.85, 0.3))
    enemy_detail_drops.add_child(drops_label)
    
    for drop in enemy_data.DropTable:
        var item_data = GameData.Instance.GetItem(drop.ItemId)
        var drop_text = "  %s x%d~%d (%.0f%%)" % [
            drop.ItemId, drop.MinCount, drop.MaxCount, drop.Rate * 100
        ]
        if item_data:
            drop_text = "  %s x%d~%d (%.0f%%)" % [
                item_data.Name, drop.MinCount, drop.MaxCount, drop.Rate * 100
            ]
        var drop_label = Label.new()
        drop_label.text = drop_text
        drop_label.add_theme_font_size_override("font_size", 14)
        drop_label.add_theme_color_override("font_color", Color(0.9, 0.85, 0.95))
        enemy_detail_drops.add_child(drop_label)
    
    enemy_detail_panel.visible = true
    hide_other_details("enemy")

func add_stat_row(parent: GridContainer, name: String, value: String):
    var name_label = Label.new()
    name_label.text = name
    name_label.add_theme_font_size_override("font_size", 14)
    name_label.add_theme_color_override("font_color", Color(0.8, 0.7, 0.9))
    parent.add_child(name_label)
    
    var value_label = Label.new()
    value_label.text = value
    value_label.add_theme_font_size_override("font_size", 14)
    value_label.add_theme_color_override("font_color", Color(1, 0.95, 0.9))
    value_label.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
    parent.add_child(value_label)

func refresh_achievements():
    for child in achievement_list.get_children():
        child.queue_free()
    
    var save = SaveManager.Instance.CurrentSave
    if not save: return
    
    for ach_data in GameData.Instance.GetAllAchievements().values():
        var unlocked = false # TODO: 成就系统
        var item = create_achievement_item(ach_data, unlocked)
        achievement_list.add_child(item)

func create_achievement_item(ach_data, unlocked: bool) -> HBoxContainer:
    var hbox = HBoxContainer.new()
    hbox.add_theme_constant_override("separation", 15)
    hbox.custom_minimum_size = Vector2(0, 80)
    
    var icon = TextureRect.new()
    icon.custom_minimum_size = Vector2(64, 64)
    icon.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
    if unlocked and ach_data.IconPath != "":
        icon.texture = load(ach_data.IconPath)
    else:
        icon.texture = load("res://assets/ui/ach/ach_locked.png")
        icon.modulate = Color(0.4, 0.4, 0.4, 1)
    hbox.add_child(icon)
    
    var vbox = VBoxContainer.new()
    var name_label = Label.new()
    name_label.text = ach_data.Name
    name_label.add_theme_font_size_override("font_size", 18)
    var name_color = Color(0.5, 0.5, 0.5)
    if unlocked:
        name_color = Color(1, 0.95, 0.9)
    name_label.add_theme_color_override("font_color", name_color)
    vbox.add_child(name_label)
    
    var desc_label = Label.new()
    desc_label.text = ach_data.Description
    desc_label.add_theme_font_size_override("font_size", 14)
    desc_label.add_theme_color_override("font_color", Color(0.8, 0.7, 0.9))
    vbox.add_child(desc_label)
    
    if not unlocked and ach_data.Hidden:
        name_label.text = "???"
        desc_label.text = "隐藏成就"
    
    hbox.add_child(vbox)
    hbox.h_size_flags = Control.SIZE_EXPAND_FILL
    
    hbox.gui_input.connect(Callable(self, "_on_achievement_gui_input").bind(ach_data.Id, unlocked))
    return hbox

func _on_achievement_gui_input(event: InputEvent, ach_id: String, unlocked: bool):
    if event is InputEventMouseButton and event.pressed and event.button_index == MOUSE_BUTTON_LEFT:
        show_achievement_detail(ach_id, unlocked)

func show_achievement_detail(ach_id: String, unlocked: bool):
    current_detail_type = "achievement"
    current_detail_id = ach_id
    
    var ach_data = GameData.Instance.GetAchievement(ach_id)
    if not ach_data: return
    
    if unlocked and ach_data.IconPath != "":
        achievement_detail_icon.texture = load(ach_data.IconPath)
    else:
        achievement_detail_icon.texture = load("res://assets/ui/ach/ach_locked.png")
    
    achievement_detail_name.text = ach_data.Name
    achievement_detail_desc.text = ach_data.Description
    achievement_detail_reward.text = "奖励: " + ach_data.Rewards
    
    achievement_detail_panel.visible = true
    hide_other_details("achievement")

func hide_all_details():
    cg_detail_panel.visible = false
    enemy_detail_panel.visible = false
    achievement_detail_panel.visible = false

func hide_other_details(keep_type: String):
    if keep_type != "cg" and keep_type != "music" and keep_type != "memory":
        cg_detail_panel.visible = false
    if keep_type != "enemy":
        enemy_detail_panel.visible = false
    if keep_type != "achievement":
        achievement_detail_panel.visible = false

func _on_close_pressed():
    Game.Instance.ChangeState(Game.GameState.Map)
    hide_all_details()

func clear_grid(grid: GridContainer):
    for child in grid.get_children():
        child.queue_free()