extends Node2D

class_name StoryScene

@onready var Game = get_node("/root/Game")
@onready var StorySystem = get_node("/root/StorySystem")
@onready var AudioManager = get_node("/root/AudioManager")
@onready var EventBus = get_node("/root/EventBus")

@onready var background: TextureRect = %Background
@onready var dialogue_box: Panel = %DialogueBox
@onready var speaker_name: Label = %SpeakerName
@onready var dialogue_text: RichTextLabel = %DialogueText
@onready var click_hint: Label = %ClickHint
@onready var choice_container: VBoxContainer = %ChoiceContainer
@onready var choices_list: VBoxContainer = %ChoicesList
@onready var llm_chat_panel: Panel = %LLMChatPanel
@onready var llm_character_name: Label = %LLMCharacterName
@onready var llm_chat_history: RichTextLabel = %LLMChatHistory
@onready var llm_input: LineEdit = %LLMInput
@onready var llm_send_btn: Button = %LLMSendBtn
@onready var llm_end_btn: Button = %LLMEndBtn
@onready var chapter_title: Label = %ChapterTitle
@onready var btn_skip: Button = %BtnSkip
@onready var btn_auto: Button = %BtnAuto
@onready var btn_log: Button = %BtnLog

var typing_timer: Timer
var is_typing: bool = false
var current_text: String = ""
var typing_speed: float = 0.03 # 秒/字符
var auto_mode: bool = false
var dialogue_log: Array = []

func _ready():
	StorySystem.OnDialogue.callable(_on_dialogue).connect()
	StorySystem.OnChoices.callable(_on_choices).connect()
	StorySystem.OnSceneChange.callable(_on_scene_change).connect()
	StorySystem.OnChapterComplete.callable(_on_chapter_complete).connect()
	StorySystem.OnLLMChunk.callable(_on_llm_chunk).connect()
	StorySystem.OnLLMComplete.callable(_on_llm_complete).connect()
	
	btn_skip.pressed.connect(_on_skip_pressed)
	btn_auto.toggled.connect(_on_auto_toggled)
	btn_log.pressed.connect(_on_log_pressed)
	llm_send_btn.pressed.connect(_on_llm_send)
	llm_end_btn.pressed.connect(_on_llm_end)
	llm_input.text_submitted.connect(_on_llm_send)
	
	# 打字机定时器
	typing_timer = Timer.new()
	typing_timer.wait_time = typing_speed
	typing_timer.one_shot = false
	typing_timer.timeout.connect(_on_typing_tick)
	add_child(typing_timer)
	
	choice_container.visible = false
	llm_chat_panel.visible = false
	dialogue_box.visible = true

func _on_scene_change(scene_id: String):
	var scene = StorySystem.CurrentScene
	if scene:
		chapter_title.text = "%s - %s" % [StorySystem.CurrentChapter.Title, scene.Id]
	
	if scene.Background:
		background.texture = load(scene.Background)

func _on_dialogue(dialogue: Dictionary):
	# 隐藏选择界面
	choice_container.visible = false
	
	# 设置说话者
	var speaker_id = dialogue.SpeakerId
	if speaker_id == "narrator":
		speaker_name.text = ""
		speaker_name.visible = false
	elif speaker_id == "player":
		speaker_name.text = "我"
		speaker_name.visible = true
		speaker_name.theme_override_colors["font_color"] = Color(0.7, 0.8, 1, 1)
	else:
		var char_data = GameData.GetCharacter(speaker_id)
		var char_name = speaker_id
		if char_data:
			char_name = char_data.Name
		speaker_name.text = char_name
		speaker_name.visible = true
		speaker_name.theme_override_colors["font_color"] = _get_character_color(speaker_id)
	
	# 显示立绘
	_show_character_portrait(speaker_id, dialogue.Expression)
	
	# 播放语音
	if dialogue.VoiceLine:
		AudioManager.PlayVoice("res://assets/audio/voice/%s.ogg" % dialogue.VoiceLine)
	
	# 开始打字机效果
	_start_typing(dialogue.Text)
	
	# 记录日志
	dialogue_log.append({"speaker": speaker_name.text, "text": dialogue.Text})

func _start_typing(text: String):
	current_text = text
	dialogue_text.clear()
	dialogue_text.bbcode_enabled = true
	is_typing = true
	click_hint.visible = false
	typing_timer.start()

func _on_typing_tick():
	if current_text.length() == 0:
		_finish_typing()
		return
	
	# 处理 BBCode 标签
	var char = current_text[0]
	current_text = current_text.substr(1, current_text.length() - 1)
	dialogue_text.append_text(char)
	
	# 如果是标签，继续读取直到闭合
	if char == "[":
		var end_idx = current_text.find("]")
		if end_idx >= 0:
			var tag = current_text.substr(0, end_idx + 1)
			dialogue_text.append_text(tag)
			current_text = current_text.substr(end_idx + 1)

func _finish_typing():
	is_typing = false
	typing_timer.stop()
	click_hint.visible = true
	
	# 自动模式下自动继续
	if auto_mode:
		await get_tree().create_timer(1.5).timeout
		StorySystem.PlayNextDialogue()

func _on_choices(choices: Array):
	choice_container.visible = true
	dialogue_box.visible = false
	
	for child in choices_list.get_children():
		child.queue_free()
	
	for choice in choices:
		var btn = Button.new()
		btn.text = choice.Text
		btn.custom_minimum_size = Vector2(0, 50)
		btn.theme_override_font_sizes["font_size"] = 20
		btn.pressed.connect(_on_choice_selected.bind(choice.Id))
		choices_list.add_child(btn)

func _on_choice_selected(choice_id: String):
	StorySystem.MakeChoice(choice_id)
	choice_container.visible = false
	dialogue_box.visible = true

func _on_chapter_complete():
	_show_chapter_complete()

func _show_chapter_complete():
	# 显示章节完成界面
	var panel = Panel.new()
	panel.anchors_preset = Control.PRESET_CENTER
	panel.offset_left = -300
	panel.offset_right = 300
	panel.offset_top = -150
	panel.offset_bottom = 150
	panel.theme_override_styles["panel"] = StyleBoxFlat.new()
	
	var vbox = VBoxContainer.new()
	vbox.alignment = BoxContainer.ALIGNMENT_CENTER
	vbox.theme_override_constants["separation"] = 20
	panel.add_child(vbox)
	
	var title = Label.new()
	title.text = "章节完成"
	title.theme_override_font_sizes["font_size"] = 32
	title.theme_override_colors["font_color"] = Color(1, 0.9, 0.3, 1)
	vbox.add_child(title)
	
	var btn = Button.new()
	btn.text = "返回地图"
	btn.custom_minimum_size = Vector2(200, 60)
	btn.theme_override_font_sizes["font_size"] = 24
	btn.pressed.connect(_on_chapter_complete_confirm)
	vbox.add_child(btn)
	
	add_child(panel)

func _on_chapter_complete_confirm():
	Game.ChangeState(Game.GameState.Map)

# ===== LLM 自由对话 =====

func _on_llm_chunk(character_id: String, chunk: String):
	llm_chat_history.append_text(chunk)
	llm_chat_history.scroll_to_bottom()

func _on_llm_complete(character_id: String, full_text: String):
	# 解析表情/动作标记
	_parse_expression_tags(full_text)
	llm_input.editable = true

func _on_llm_send():
	var text = llm_input.text.strip_edges()
	if text == "":
		return
	
	llm_input.text = ""
	llm_input.editable = false
	
	# 显示玩家输入
	llm_chat_history.append_text("[color=#88ffff]你:[/color] %s\n" % text)
	llm_chat_history.scroll_to_bottom()
	
	# 发送给 LLM
	StorySystem.SendLLMMessage(text)

func _on_llm_end():
	StorySystem.EndLLMChat()
	llm_chat_panel.visible = false
	dialogue_box.visible = true

func _parse_expression_tags(text: String):
	var expr_regex = RegEx.new()
	expr_regex.compile("\\[表情:([^\\]]+)\\]")
	var matches = expr_regex.find_all(text)
	for m in matches:
		EventBus.emit("story_expression", StorySystem.LLMChatCharacterId, m[0])
	
	var action_regex = RegEx.new()
	action_regex.compile("\\[动作:([^\\]]+)\\]")
	matches = action_regex.find_all(text)
	for m in matches:
		EventBus.emit("story_action", StorySystem.LLMChatCharacterId, m[0])

# ===== UI 事件 =====

func _on_skip_pressed():
	if is_typing:
		_finish_typing()
	else:
		StorySystem.PlayNextDialogue()

func _on_auto_toggled(pressed: bool):
	auto_mode = pressed

func _on_log_pressed():
	_show_dialogue_log()

func _show_dialogue_log():
	var panel = Panel.new()
	panel.anchors_preset = Control.PRESET_CENTER
	panel.offset_left = -400
	panel.offset_right = 400
	panel.offset_top = -300
	panel.offset_bottom = 300
	panel.theme_override_styles["panel"] = StyleBoxFlat.new()
	
	var vbox = VBoxContainer.new()
	vbox.theme_override_constants["separation"] = 10
	panel.add_child(vbox)
	
	var title = Label.new()
	title.text = "对话回顾"
	title.theme_override_font_sizes["font_size"] = 24
	title.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	vbox.add_child(title)
	
	var log_text = RichTextLabel.new()
	log_text.bbcode_enabled = true
	log_text.custom_minimum_size = Vector2(0, 400)
	vbox.add_child(log_text)
	
	for entry in dialogue_log:
		var color = "#ffffff"
		if entry.speaker == "我":
			color = "#88ffff"
		elif entry.speaker != "":
			color = "#ff88ff"
		log_text.append_text("[color=%s]%s:[/color] %s\n" % [color, entry.speaker, entry.text])
	
	var btn_close = Button.new()
	btn_close.text = "关闭"
	btn_close.custom_minimum_size = Vector2(150, 50)
	btn_close.pressed.connect(panel.queue_free)
	vbox.add_child(btn_close)
	
	add_child(panel)

# ===== 辅助 =====

func _get_character_color(character_id: String) -> Color:
	match character_id:
		"madoka": return Color(1, 0.6, 0.7, 1)
		"homura": return Color(0.7, 0.4, 1, 1)
		"mami": return Color(1, 0.8, 0.3, 1)
		"sayaka": return Color(0.3, 0.6, 1, 1)
		"kyoko": return Color(1, 0.4, 0.2, 1)
		"nagisa": return Color(1, 0.7, 0.8, 1)
		"kyubey": return Color(0.8, 0.8, 0.9, 1)
		_: return Color(1, 1, 1, 1)

func _show_character_portrait(character_id: String, expression: String):
	# 这里应该实例化/更新角色立绘
	# 简化版：打印日志
	print("显示立绘: %s 表情: %s" % [character_id, expression])