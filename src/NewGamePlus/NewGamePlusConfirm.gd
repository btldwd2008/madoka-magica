extends Control

# 新游戏+ 确认对话框

@onready var cancel_btn = $Panel/Content/ButtonContainer/CancelBtn
@onready var confirm_btn = $Panel/Content/ButtonContainer/ConfirmBtn

func _ready():
    cancel_btn.pressed.connect(_on_cancel_pressed)
    confirm_btn.pressed.connect(_on_confirm_pressed)

func _on_cancel_pressed():
    queue_free()

func _on_confirm_pressed():
    var save_manager: SaveManager = SaveManager
    var current_save = save_manager.CurrentSave
    
    if not current_save:
        queue_free()
        return
    
    # 执行新游戏+ 逻辑
    start_new_game_plus(current_save)
    queue_free()

func start_new_game_plus(old_save):
    var global = SaveManager.GlobalData
    
    # 计算继承物品
    var inherited_items = {}
    for item_id in global.ItemCarryOver:
        var count = old_save.Inventory.get(item_id, 0)
        if count > 0:
            inherited_items[item_id] = count
    
    # 创建新存档
    var new_slot = old_save.Slot
    var new_save = {}
    new_save["Slot"] = new_slot
    new_save["Timestamp"] = Time.get_unix_time_from_system()
    new_save["CurrentChapter"] = "prologue"
    new_save["CurrentMapNode"] = "node_start"
    new_save["PlayTimeSeconds"] = 0
    new_save["NewGamePlusCount"] = old_save.NewGamePlusCount + 1
    
    # 继承角色数据
    for char_id in old_save.Characters:
        new_save.Characters[char_id] = old_save.Characters[char_id]
        new_save.CharacterExp[char_id] = old_save.CharacterExp.get(char_id, 0)
        new_save.Breakthroughs[char_id] = old_save.Breakthroughs.get(char_id, 0)
        new_save.CurrentForms[char_id] = old_save.CurrentForms.get(char_id, "base")
        new_save.EquippedSkills[char_id] = old_save.EquippedSkills.get(char_id, [])
    
    # 继承羁绊
    new_save.BondLevels = old_save.BondLevels.duplicate()
    new_save.BondExp = old_save.BondExp.duplicate()
    new_save.SkillLevels = old_save.SkillLevels.duplicate()
    new_save.EquippedMemories = old_save.EquippedMemories.duplicate()
    new_save.UnlockedForms = old_save.UnlockedForms.duplicate()
    
    # 继承图鉴
    new_save.UnlockedCGs = old_save.UnlockedCGs.duplicate()
    new_save.UnlockedBGMs = old_save.UnlockedBGMs.duplicate()
    new_save.UnlockedCharacters = old_save.UnlockedCharacters.duplicate()
    new_save.UnlockedEnemies = old_save.UnlockedEnemies.duplicate()
    new_save.TotalDefeats = old_save.TotalDefeats.duplicate()
    new_save.TotalDamageDealt = old_save.TotalDamageDealt.duplicate()
    
    # 继承物品
    for item_id in inherited_items:
        new_save.Inventory[item_id] = inherited_items[item_id]
    
    # 继承角色解锁
    for char_id in global.CharacterCarryOver:
        if old_save.Characters.has(char_id):
            new_save.UnlockedCharacters.add(char_id)
    
    # 设置为当前存档并保存
    save_manager.CurrentSave = new_save
    save_manager.SaveSlot(new_slot)
    save_manager.SaveGlobalAsync()
    
    # 重新初始化 GrowthSystem
    GrowthSystem.Instance.LoadAllFromSave()
    
    # 跳转到序章
    Game.Instance.ChangeState(Game.GameState.Story)
    StorySystem.Instance.StartChapter("prologue")
    
    show_notification("新游戏+ 已开始 (周目: %d)" % new_save.NewGamePlusCount)

func show_notification(message: String):
    var toast = Label.new()
    toast.text = message
    toast.add_theme_constant_override("outline_size", 2)
    toast.add_theme_color_override("font_outline_color", Color(0, 0, 0, 1))
    toast.add_theme_color_override("font_color", Color(1, 1, 1, 1))
    toast.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
    toast.custom_minimum_size = Vector2(400, 60)
    
    var panel = Panel.new()
    panel.add_child(toast)
    panel.add_theme_constant_override("panel_margin_left", 20)
    panel.add_theme_constant_override("panel_margin_right", 20)
    panel.add_theme_constant_override("panel_margin_top", 15)
    panel.add_theme_constant_override("panel_margin_bottom", 15)
    panel.modulate = Color(0.1, 0.1, 0.15, 0.95)
    panel.add_theme_constant_override("panel_border_width", 2)
    panel.add_theme_color_override("panel_border_color", Color(0.6, 0.4, 0.8, 1))
    
    get_tree().root.add_child(panel)
    panel.global_position = get_viewport_rect().size / 2 - panel.size / 2
    panel.global_position.y = get_viewport_rect().size.y - 100
    
    var tween = create_tween()
    tween.tween_property(panel, "modulate:a", 0, 2.0).set_delay(1.5)
    tween.finished.connect(Callable(panel, "queue_free"))