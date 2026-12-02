extends Control

# 主菜单场景脚本

@onready var btn_continue = $MenuButtons/BtnContinue
@onready var btn_new_game = $MenuButtons/BtnNewGame
@onready var btn_new_game_plus = $MenuButtons/BtnNewGamePlus
@onready var btn_gacha = $MenuButtons/BtnGacha
@onready var btn_party = $MenuButtons/BtnParty
@onready var btn_bag = $MenuButtons/BtnBag
@onready var btn_album = $MenuButtons/BtnAlbum
@onready var btn_settings = $MenuButtons/BtnSettings

func _ready():
    Game.Instance.connect("GameStateChanged", Callable(self, "_on_game_state_changed"))
    
    btn_continue.pressed.connect(_on_continue_pressed)
    btn_new_game.pressed.connect(_on_new_game_pressed)
    btn_new_game_plus.pressed.connect(_on_new_game_plus_pressed)
    btn_gacha.pressed.connect(_on_gacha_pressed)
    btn_party.pressed.connect(_on_party_pressed)
    btn_bag.pressed.connect(_on_bag_pressed)
    btn_album.pressed.connect(_on_album_pressed)
    btn_settings.pressed.connect(_on_settings_pressed)
    
    update_continue_button()

func _on_game_state_changed(new_state):
    if new_state == Game.GameState.MainMenu:
        update_continue_button()
        show()

func update_continue_button():
    var save = SaveManager.Instance.CurrentSave
    var has_save = save and save.Characters.size() > 0
    btn_continue.disabled = not has_save
    if not has_save:
        btn_continue.text = "继续游戏 (无存档)"
    else:
        var chapter = "序章"
        var playtime = format_time(save.PlayTimeSeconds)
        if save.CurrentChapter != "":
            chapter = save.CurrentChapter
        btn_continue.text = "继续游戏 [%s | %s]" % [chapter, playtime]

func format_time(seconds: float) -> String:
    var hours = int(seconds / 3600)
    var minutes = int(fmod(seconds, 3600.0) / 60.0)
    return "%d:%02d" % [hours, minutes]

func _on_continue_pressed():
    if not SaveManager.Instance.CurrentSave:
        return
    
    var save = SaveManager.Instance.CurrentSave
    # 恢复 GrowthSystem 数据
    GrowthSystem.Instance.LoadAllFromSave()
    
    # 根据存档位置决定跳转
    if save.CurrentMapNode != "" and save.CurrentMapNode != "node_start":
        Game.Instance.ChangeState(Game.GameState.Map)
        MapSystem.Instance.SetCurrentNode(save.CurrentMapNode)
    elif save.CurrentChapter != "":
        Game.Instance.ChangeState(Game.GameState.Story)
        StorySystem.Instance.StartChapter(save.CurrentChapter)
    else:
        Game.Instance.ChangeState(Game.GameState.Map)
        MapSystem.Instance.SetCurrentNode("node_start")

func _on_new_game_pressed():
    var dialog = ConfirmationDialog.new()
    dialog.dialog_text = "开始新游戏将覆盖当前存档槽位，确定吗？"
    dialog.ok_button_text = "确定"
    dialog.cancel_button_text = "取消"
    dialog.confirmed.connect(_do_new_game)
    add_child(dialog)
    dialog.popup_centered()

func _do_new_game():
    SaveManager.Instance.NewGame(false)
    GrowthSystem.Instance.LoadAllFromSave()
    Game.Instance.ChangeState(Game.GameState.Story)
    StorySystem.Instance.StartChapter("prologue")

func _on_new_game_plus_pressed():
    var save = SaveManager.Instance.CurrentSave
    if not save or save.Characters.size() == 0:
        show_notification("需要先通关一次才能开始新游戏+")
        return
    
    if save.NewGamePlusCount >= 5:
        show_notification("已达到最大周目数 (5)")
        return
    
    var confirm_scene = load("res://scenes/NewGamePlusConfirm.tscn").instantiate()
    add_child(confirm_scene)
    confirm_scene.popup_centered()

func _on_gacha_pressed():
    Game.Instance.ChangeState(Game.GameState.Gacha)

func _on_party_pressed():
    Game.Instance.ChangeState(Game.GameState.Party)

func _on_bag_pressed():
    Game.Instance.ChangeState(Game.GameState.Bag)

func _on_album_pressed():
    Game.Instance.ChangeState(Game.GameState.Album)

func _on_settings_pressed():
    Game.Instance.ChangeState(Game.GameState.Settings)

func show_notification(message: String):
    var toast = Label.new()
    toast.text = message
    toast.add_theme_constant_override("outline_size", 2)
    toast.add_theme_color_override("font_outline_color", Color(0, 0, 0, 1))
    toast.add_theme_color_override("font_color", Color(1, 1, 1, 1))
    toast.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
    toast.custom_minimum_size = Vector2(300, 60)
    
    var panel = Panel.new()
    panel.add_child(toast)
    panel.add_theme_constant_override("panel_margin_left", 20)
    panel.add_theme_constant_override("panel_margin_right", 20)
    panel.add_theme_constant_override("panel_margin_top", 15)
    panel.add_theme_constant_override("panel_margin_bottom", 15)
    panel.modulate = Color(0.1, 0.1, 0.15, 0.95)
    panel.add_theme_constant_override("panel_border_width", 2)
    panel.add_theme_color_override("panel_border_color", Color(0.5, 0.4, 0.7, 1))
    
    add_child(panel)
    panel.global_position = get_viewport_rect().size / 2 - panel.size / 2
    panel.global_position.y = get_viewport_rect().size.y - 100
    
    var tween = create_tween()
    tween.tween_property(panel, "modulate:a", 0, 2.0).set_delay(1.5)
    tween.finished.connect(Callable(panel, "queue_free"))