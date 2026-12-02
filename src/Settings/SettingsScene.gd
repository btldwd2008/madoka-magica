extends Control

# 设置场景

@onready var close_btn = $TopBar/CloseBtn

# 游戏标签
@onready var language_option = $TabContainer/GameplayTab/GameplayContent/LanguageSection/LanguageOption
@onready var text_speed_slider = $TabContainer/GameplayTab/GameplayContent/TextSpeedSection/TextSpeedSlider
@onready var text_speed_value = $TabContainer/GameplayTab/GameplayContent/TextSpeedSection/TextSpeedValue
@onready var auto_play_slider = $TabContainer/GameplayTab/GameplayContent/AutoPlaySection/AutoPlaySlider
@onready var auto_play_value = $TabContainer/GameplayTab/GameplayContent/AutoPlaySection/AutoPlayValue
@onready var skip_read_check = $TabContainer/GameplayTab/GameplayContent/SkipSection/SkipReadText
@onready var skip_choices_check = $TabContainer/GameplayTab/GameplayContent/SkipSection/SkipSelectedChoices
@onready var auto_battle_check = $TabContainer/GameplayTab/GameplayContent/BattleSection/AutoBattleCheck
@onready var auto_battle_speed_option = $TabContainer/GameplayTab/GameplayContent/BattleSection/AutoBattleSpeedOption
@onready var show_damage_check = $TabContainer/GameplayTab/GameplayContent/BattleSection/ShowDamageCheck
@onready var show_effectiveness_check = $TabContainer/GameplayTab/GameplayContent/BattleSection/ShowEffectivenessCheck
@onready var confirm_pull_check = $TabContainer/GameplayTab/GameplayContent/BattleSection/ConfirmPullCheck

# 音频标签
@onready var master_slider = $TabContainer/AudioTab/AudioContent/MasterSection/MasterSlider
@onready var master_value = $TabContainer/AudioTab/AudioContent/MasterSection/MasterValue
@onready var bgm_slider = $TabContainer/AudioTab/AudioContent/BGMSection/BGMSlider
@onready var bgm_value = $TabContainer/AudioTab/AudioContent/BGMSection/BGMValue
@onready var se_slider = $TabContainer/AudioTab/AudioContent/SESection/SESlider
@onready var se_value = $TabContainer/AudioTab/AudioContent/SESection/SEValue
@onready var voice_slider = $TabContainer/AudioTab/AudioContent/VoiceSection/VoiceSlider
@onready var voice_value = $TabContainer/AudioTab/AudioContent/VoiceSection/VoiceValue
@onready var mute_bg_check = $TabContainer/AudioTab/AudioContent/MuteBackgroundCheck

# 画面标签
@onready var vsync_check = $TabContainer/GraphicsTab/GraphicsContent/VSyncCheck
@onready var frame_rate_option = $TabContainer/GraphicsTab/GraphicsContent/FrameRateSection/FrameRateOption
@onready var render_scale_option = $TabContainer/GraphicsTab/GraphicsContent/RenderScaleSection/RenderScaleOption
@onready var bloom_check = $TabContainer/GraphicsTab/GraphicsContent/BloomCheck

# LLM 标签
@onready var llm_endpoint_input = $TabContainer/LLMTab/LLMContent/LLMEndpointSection/LLMEndpointInput
@onready var llm_model_input = $TabContainer/LLMTab/LLMContent/LLMModelSection/LLMModelInput
@onready var use_local_llm_check = $TabContainer/LLMTab/LLMContent/UseLocalLLMCheck
@onready var openai_key_input = $TabContainer/LLMTab/LLMContent/OpenAIKeySection/OpenAIKeyInput
@onready var openai_base_input = $TabContainer/LLMTab/LLMContent/OpenAIBaseSection/OpenAIBaseInput
@onready var llm_temp_slider = $TabContainer/LLMTab/LLMContent/LLMTempSection/LLMTempSlider
@onready var llm_temp_value = $TabContainer/LLMTab/LLMContent/LLMTempSection/LLMTempValue
@onready var llm_max_tokens_slider = $TabContainer/LLMTab/LLMContent/LLMMaxTokensSection/LLMMaxTokensSlider
@onready var llm_max_tokens_value = $TabContainer/LLMTab/LLMContent/LLMMaxTokensSection/LLMMaxTokensValue
@onready var test_llm_btn = $TabContainer/LLMTab/LLMContent/TestLLMBtn

# 数据标签
@onready var encryption_check = $TabContainer/DataTab/DataContent/EncryptionCheck
@onready var clear_cache_btn = $TabContainer/DataTab/DataContent/ClearCacheBtn
@onready var export_save_btn = $TabContainer/DataTab/DataContent/ExportSaveBtn
@onready var import_save_btn = $TabContainer/DataTab/DataContent/ImportSaveBtn
@onready var reset_data_btn = $TabContainer/DataTab/DataContent/ResetDataBtn

func _ready():
    Game.Instance.connect("GameStateChanged", Callable(self, "_on_game_state_changed"))
    close_btn.pressed.connect(_on_close_pressed)
    
    # 连接信号
    language_option.item_selected.connect(_on_language_changed)
    text_speed_slider.value_changed.connect(_on_text_speed_changed)
    auto_play_slider.value_changed.connect(_on_auto_play_changed)
    skip_read_check.toggled.connect(_on_skip_read_toggled)
    skip_choices_check.toggled.connect(_on_skip_choices_toggled)
    auto_battle_check.toggled.connect(_on_auto_battle_toggled)
    auto_battle_speed_option.item_selected.connect(_on_auto_battle_speed_changed)
    show_damage_check.toggled.connect(_on_show_damage_toggled)
    show_effectiveness_check.toggled.connect(_on_show_effectiveness_toggled)
    confirm_pull_check.toggled.connect(_on_confirm_pull_toggled)
    
    master_slider.value_changed.connect(_on_master_volume_changed)
    bgm_slider.value_changed.connect(_on_bgm_volume_changed)
    se_slider.value_changed.connect(_on_se_volume_changed)
    voice_slider.value_changed.connect(_on_voice_volume_changed)
    mute_bg_check.toggled.connect(_on_mute_bg_toggled)
    
    vsync_check.toggled.connect(_on_vsync_toggled)
    frame_rate_option.item_selected.connect(_on_frame_rate_changed)
    render_scale_option.item_selected.connect(_on_render_scale_changed)
    bloom_check.toggled.connect(_on_bloom_toggled)
    
    llm_endpoint_input.text_changed.connect(_on_llm_endpoint_changed)
    llm_model_input.text_changed.connect(_on_llm_model_changed)
    use_local_llm_check.toggled.connect(_on_use_local_llm_toggled)
    openai_key_input.text_changed.connect(_on_openai_key_changed)
    openai_base_input.text_changed.connect(_on_openai_base_changed)
    llm_temp_slider.value_changed.connect(_on_llm_temp_changed)
    llm_max_tokens_slider.value_changed.connect(_on_llm_max_tokens_changed)
    test_llm_btn.pressed.connect(_on_test_llm_pressed)
    
    encryption_check.toggled.connect(_on_encryption_toggled)
    clear_cache_btn.pressed.connect(_on_clear_cache_pressed)
    export_save_btn.pressed.connect(_on_export_save_pressed)
    import_save_btn.pressed.connect(_on_import_save_pressed)
    reset_data_btn.pressed.connect(_on_reset_data_pressed)
    
    # 初始化选项
    _init_options()
    load_settings()

func _init_options():
    # 语言
    language_option.clear()
    language_option.add_item("简体中文", 0)
    language_option.add_item("繁體中文", 1)
    language_option.add_item("English", 2)
    language_option.add_item("日本語", 3)
    
    # 自动战斗速度
    auto_battle_speed_option.clear()
    auto_battle_speed_option.add_item("1x", 0)
    auto_battle_speed_option.add_item("2x", 1)
    auto_battle_speed_option.add_item("4x", 2)
    
    # 帧率限制
    frame_rate_option.clear()
    frame_rate_option.add_item("无限制", 0)
    frame_rate_option.add_item("60 FPS", 1)
    frame_rate_option.add_item("30 FPS", 2)
    
    # 渲染分辨率
    render_scale_option.clear()
    render_scale_option.add_item("100%", 0)
    render_scale_option.add_item("75%", 1)
    render_scale_option.add_item("50%", 2)

func load_settings():
    var config = Config.Instance
    
    var lang_idx = 3
    if config.Language == "zh_CN":
        lang_idx = 0
    elif config.Language == "zh_TW":
        lang_idx = 1
    elif config.Language == "en":
        lang_idx = 2
    language_option.select(lang_idx)
    text_speed_slider.value = config.TextSpeed
    text_speed_value.text = "%.2f 秒/字" % config.TextSpeed
    auto_play_slider.value = config.AutoPlayDelay
    auto_play_value.text = "%.1f 秒" % config.AutoPlayDelay
    skip_read_check.button_pressed = config.SkipReadText
    skip_choices_check.button_pressed = config.SkipSelectedChoices
    auto_battle_check.button_pressed = config.DefaultAutoBattle
    auto_battle_speed_option.select(config.AutoBattleSpeed)
    show_damage_check.button_pressed = config.ShowDamageNumbers
    show_effectiveness_check.button_pressed = config.ShowEffectiveness
    confirm_pull_check.button_pressed = config.ConfirmBeforePull
    
    master_slider.value = config.MasterVolume
    master_value.text = "%d%%" % (config.MasterVolume * 100)
    bgm_slider.value = config.BGMVolume
    bgm_value.text = "%d%%" % (config.BGMVolume * 100)
    se_slider.value = config.SEVolume
    se_value.text = "%d%%" % (config.SEVolume * 100)
    voice_slider.value = config.VoiceVolume
    voice_value.text = "%d%%" % (config.VoiceVolume * 100)
    mute_bg_check.button_pressed = config.MuteInBackground
    
    vsync_check.button_pressed = config.VSyncEnabled
    frame_rate_option.select(config.FrameRateLimit)
    render_scale_option.select(config.RenderScale)
    bloom_check.button_pressed = config.BloomEnabled
    
    llm_endpoint_input.text = config.LLMEndpoint
    llm_model_input.text = config.LLMModel
    use_local_llm_check.button_pressed = config.UseLocalLLM
    openai_key_input.text = config.OpenAIApiKey
    openai_base_input.text = config.OpenAIBaseUrl
    llm_temp_slider.value = config.LLMTemperature
    llm_temp_value.text = "%.1f" % config.LLMTemperature
    llm_max_tokens_slider.value = config.LLMMaxTokens
    llm_max_tokens_value.text = "%d" % config.LLMMaxTokens
    
    encryption_check.button_pressed = config.EnableEncryption

func save_settings():
    var config = Config.Instance
    
    config.Language = "zh_CN"
    if language_option.get_selected_id() == 1:
        config.Language = "zh_TW"
    elif language_option.get_selected_id() == 2:
        config.Language = "en"
    else:
        config.Language = "ja"
    if language_option.get_selected_id() == 0:
        Language = = "zh_CN"
    config.TextSpeed = text_speed_slider.value
    config.AutoPlayDelay = auto_play_slider.value
    config.SkipReadText = skip_read_check.button_pressed
    config.SkipSelectedChoices = skip_choices_check.button_pressed
    config.DefaultAutoBattle = auto_battle_check.button_pressed
    config.AutoBattleSpeed = auto_battle_speed_option.get_selected_id()
    config.ShowDamageNumbers = show_damage_check.button_pressed
    config.ShowEffectiveness = show_effectiveness_check.button_pressed
    config.ConfirmBeforePull = confirm_pull_check.button_pressed
    
    config.MasterVolume = master_slider.value
    config.BGMVolume = bgm_slider.value
    config.SEVolume = se_slider.value
    config.VoiceVolume = voice_slider.value
    config.MuteInBackground = mute_bg_check.button_pressed
    
    config.VSyncEnabled = vsync_check.button_pressed
    config.FrameRateLimit = frame_rate_option.get_selected_id()
    config.RenderScale = render_scale_option.get_selected_id()
    config.BloomEnabled = bloom_check.button_pressed
    
    config.LLMEndpoint = llm_endpoint_input.text
    config.LLMModel = llm_model_input.text
    config.UseLocalLLM = use_local_llm_check.button_pressed
    config.OpenAIApiKey = openai_key_input.text
    config.OpenAIBaseUrl = openai_base_input.text
    config.LLMTemperature = llm_temp_slider.value
    config.LLMMaxTokens = llm_max_tokens_slider.value
    
    config.EnableEncryption = encryption_check.button_pressed
    
    config.Save()
    config.ApplyVolumes()
    show_notification("设置已保存")

# 信号处理
func _on_language_changed(idx):
    text_speed_slider.value = Config.Instance.TextSpeed  # 触发保存

func _on_text_speed_changed(value):
    text_speed_value.text = "%.2f 秒/字" % value
    Config.Instance.TextSpeed = value
    Config.Instance.Save()

func _on_auto_play_changed(value):
    auto_play_value.text = "%.1f 秒" % value
    Config.Instance.AutoPlayDelay = value
    Config.Instance.Save()

func _on_skip_read_toggled(pressed):
    Config.Instance.SkipReadText = pressed
    Config.Instance.Save()

func _on_skip_choices_toggled(pressed):
    Config.Instance.SkipSelectedChoices = pressed
    Config.Instance.Save()

func _on_auto_battle_toggled(pressed):
    Config.Instance.DefaultAutoBattle = pressed
    Config.Instance.Save()

func _on_auto_battle_speed_changed(idx):
    Config.Instance.AutoBattleSpeed = idx
    Config.Instance.Save()

func _on_show_damage_toggled(pressed):
    Config.Instance.ShowDamageNumbers = pressed
    Config.Instance.Save()

func _on_show_effectiveness_toggled(pressed):
    Config.Instance.ShowEffectiveness = pressed
    Config.Instance.Save()

func _on_confirm_pull_toggled(pressed):
    Config.Instance.ConfirmBeforePull = pressed
    Config.Instance.Save()

func _on_master_volume_changed(value):
    master_value.text = "%d%%" % (value * 100)
    Config.Instance.MasterVolume = value
    var db = -80
    if value > 0:
        db = 20 * (log(value) / log(10))
    AudioServer.set_bus_volume_db(AudioServer.get_bus_index("Master"), db)

func _on_bgm_volume_changed(value):
    bgm_value.text = "%d%%" % (value * 100)
    Config.Instance.BGMVolume = value
    var db = -80
    if value > 0:
        db = 20 * (log(value) / log(10))
    AudioServer.set_bus_volume_db(AudioServer.get_bus_index("BGM"), db)

func _on_se_volume_changed(value):
    se_value.text = "%d%%" % (value * 100)
    Config.Instance.SEVolume = value
    var db = -80
    if value > 0:
        db = 20 * (log(value) / log(10))
    AudioServer.set_bus_volume_db(AudioServer.get_bus_index("SE"), db)

func _on_voice_volume_changed(value):
    voice_value.text = "%d%%" % (value * 100)
    Config.Instance.VoiceVolume = value
    var db = -80
    if value > 0:
        db = 20 * (log(value) / log(10))
    AudioServer.set_bus_volume_db(AudioServer.get_bus_index("Voice"), db)

func _on_mute_bg_toggled(pressed):
    Config.Instance.MuteInBackground = pressed
    Config.Instance.Save()

func _on_vsync_toggled(pressed):
    Config.Instance.VSyncEnabled = pressed
    if pressed:
        DisplayServer.set_vsync_mode(DisplayServer.VSYNC_MODE_ENABLED)
    else:
        DisplayServer.set_vsync_mode(DisplayServer.VSYNC_MODE_DISABLED)
    Config.Instance.Save()

func _on_frame_rate_changed(idx):
    Config.Instance.FrameRateLimit = idx
    match idx:
        0: Engine.max_fps = 0
        1: Engine.max_fps = 60
        2: Engine.max_fps = 30
    Config.Instance.Save()

func _on_render_scale_changed(idx):
    Config.Instance.RenderScale = idx
    match idx:
        0: RenderingServer.target_size_multiplier = 1.0
        1: RenderingServer.target_size_multiplier = 0.75
        2: RenderingServer.target_size_multiplier = 0.5
    Config.Instance.Save()

func _on_bloom_toggled(pressed):
    Config.Instance.BloomEnabled = pressed
    # 应用到 WorldEnvironment
    var world_env = get_tree().get_first_node_in_group("world_environment")
    if world_env:
        var env = world_env.environment
        if env:
            env.bloom_enabled = pressed
    Config.Instance.Save()

func _on_llm_endpoint_changed(text):
    Config.Instance.LLMEndpoint = text
    Config.Instance.Save()

func _on_llm_model_changed(text):
    Config.Instance.LLMModel = text
    Config.Instance.Save()

func _on_use_local_llm_toggled(pressed):
    Config.Instance.UseLocalLLM = pressed
    openai_key_input.editable = not pressed
    openai_base_input.editable = not pressed
    llm_endpoint_input.editable = pressed
    llm_model_input.editable = pressed
    Config.Instance.Save()

func _on_openai_key_changed(text):
    Config.Instance.OpenAIApiKey = text
    Config.Instance.Save()

func _on_openai_base_changed(text):
    Config.Instance.OpenAIBaseUrl = text
    Config.Instance.Save()

func _on_llm_temp_changed(value):
    llm_temp_value.text = "%.1f" % value
    Config.Instance.LLMTemperature = value
    Config.Instance.Save()

func _on_llm_max_tokens_changed(value):
    llm_max_tokens_value.text = "%d" % value
    Config.Instance.LLMMaxTokens = value
    Config.Instance.Save()

func _on_test_llm_pressed():
    show_notification("正在测试连接...")
    LLMManager.Instance.llm_response_received.connect(_on_llm_test_response, CONNECT_ONE_SHOT)
    LLMManager.Instance.request_chat_async("madoka", "测试连接，请回复'连接成功'")

func _on_encryption_toggled(pressed):
    Config.Instance.EnableEncryption = pressed
    Config.Instance.Save()
    show_notification("重启生效")

func _on_clear_cache_pressed():
    # 清理 user://cache/
    var dir = DirAccess.open("user://cache/")
    if dir:
        dir.list_dir_begin()
        var file = dir.get_next()
        while file != "":
            if not dir.current_is_dir():
                dir.remove(file)
            file = dir.get_next()
        dir.list_dir_end()
    show_notification("缓存已清理")

func _on_export_save_pressed():
    var save = SaveManager.Instance.CurrentSave
    if not save:
        show_notification("无当前存档")
        return
    
    var json = JSON.stringify(save)
    var file = FileAccess.open("user://save_export.json", FileAccess.WRITE)
    file.store_string(json)
    file.close()
    show_notification("存档已导出到 user://save_export.json")

func _on_import_save_pressed():
    var file = FileAccess.open("user://save_export.json", FileAccess.READ)
    if not file:
        show_notification("找不到导入文件")
        return
    
    var json = file.get_as_text()
    file.close()
    
    var save = JSON.parse_string(json)
    if save:
        SaveManager.Instance.CurrentSave = save
        SaveManager.Instance.SaveSlot(SaveManager.Instance.CurrentSave.Slot)
        show_notification("存档已导入")
    else:
        show_notification("导入失败：格式错误")

func _on_reset_data_pressed():
    # 显示确认对话框
    var dialog = ConfirmationDialog.new()
    dialog.dialog_text = "确定要重置所有数据吗？此操作不可恢复！"
    dialog.ok_button_text = "确定重置"
    dialog.cancel_button_text = "取消"
    dialog.confirmed.connect(_do_reset_data)
    add_child(dialog)
    dialog.popup_centered()

func _do_reset_data():
    var dir = DirAccess.open("user://")
    if dir:
        dir.list_dir_begin()
        var file = dir.get_next()
        while file != "":
            if not dir.current_is_dir() or file.begins_with("saves"):
                dir.remove(file)
            file = dir.get_next()
        dir.list_dir_end()
    show_notification("所有数据已重置，请重启游戏")

func _on_close_pressed():
    save_settings()
    Game.Instance.ChangeState(Game.GameState.Map)

func _on_game_state_changed(new_state):
    if new_state == Game.GameState.Settings:
        load_settings()

func show_notification(message: String):
    var toast = Label.new()
    toast.text = message
    toast.add_theme_constant_override("outline_size", 2)
    toast.add_theme_color_override("font_outline_color", Color(0, 0, 0, 1))
    toast.add_theme_color_override("font_color", Color(1, 1, 1, 1))
    toast.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
    toast.vertical_alignment = VERTICAL_ALIGNMENT_CENTER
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

func _on_llm_test_response(response: String):
    show_notification("连接测试完成: " + response)