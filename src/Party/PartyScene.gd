extends Control

class_name PartyScene

@onready var Game = get_node("/root/Game")
@onready var GrowthSystem = get_node("/root/GrowthSystem")
@onready var GameData = get_node("/root/GameData")
@onready var AudioManager = get_node("/root/AudioManager")

@onready var party_slots: GridContainer = %PartySlots
@onready var support_slot: Panel = %SupportSlot
@onready var detail_content: VBoxContainer = %DetailContent
@onready var tabs: TabContainer = %Tabs
@onready var btn_back: Button = %BtnBack

var selected_unit
var slot_instances: Array = []

func _ready():
	btn_back.pressed.connect(_on_back_pressed)
	tabs.tab_changed.connect(_on_tab_changed)
	
	# 初始化 6 个编队位
	for i in range(6):
		var slot_panel = party_slots.get_child(i)
		slot_panel.gui_input.connect(_on_slot_gui_input.bind(i))
		slot_instances.append(slot_panel)
	
	_refresh_party()
	_select_slot(0) # 默认选中第一个

func _refresh_party():
	var party = GrowthSystem.GetCurrentParty() # 返回 6 个角色 ID 或 null
	
	for i in range(6):
		var slot = slot_instances[i]
		var char_id = null
		if i < party.size():
			char_id = party[i]
		
		_clear_slot(slot)
		
		if char_id:
			var char = GameData.GetCharacter(char_id)
			if char:
				_setup_slot(slot, char, i)

func _setup_slot(slot: Panel, char: Dictionary, index: int):
	# 清空并重建
	var vbox = VBoxContainer.new()
	slot.add_child(vbox)
	
	# 立绘
	var portrait = TextureRect.new()
	portrait.custom_minimum_size = Vector2(120, 180)
	portrait.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
	if char.PortraitBase:
		portrait.texture = load(char.PortraitBase)
	vbox.add_child(portrait)
	
	# 名称 + 等级
	var name_label = Label.new()
	name_label.text = "%s Lv.%d" % [char.Name, GrowthSystem.GetCharacterLevel(char.Id)]
	name_label.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	name_label.theme_override_font_sizes["font_size"] = 14
	vbox.add_child(name_label)
	
	# 突破/形态
	var form_label = Label.new()
	var form = GrowthSystem.GetCharacterForm(char.Id)
	form_label.text = "★%d %s" % [form.BreakthroughLevel, form.FormName]
	form_label.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	form_label.theme_override_font_sizes["font_size"] = 12
	form_label.theme_override_colors["font_color"] = Color(1, 0.8, 0.3, 1)
	vbox.add_child(form_label)
	
	# HP/ATK 简略
	var stats_label = Label.new()
	stats_label.text = "HP:%d  ATK:%d" % [form.BaseHP, form.BaseATK]
	stats_label.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	stats_label.theme_override_font_sizes["font_size"] = 11
	stats_label.theme_override_colors["font_color"] = Color(0.8, 0.8, 0.9, 1)
	vbox.add_child(stats_label)
	
	# 存储引用
	slot.meta = {"char_id": char.Id, "index": index}

func _clear_slot(slot: Panel):
	for child in slot.get_children():
		child.queue_free()
	
	var add_label = Label.new()
	add_label.text = "+"
	add_label.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	add_label.vertical_alignment = VERTICAL_ALIGNMENT_CENTER
	add_label.theme_override_font_sizes["font_size"] = 48
	add_label.theme_override_colors["font_color"] = Color(0.5, 0.4, 0.5, 1)
	slot.add_child(add_label)
	slot.meta = {"char_id": "", "index": slot_instances.find(slot)}

func _on_slot_gui_input(slot_index: int, event: InputEvent):
	if event is InputEventMouseButton and event.pressed and event.button_index == MOUSE_BUTTON_LEFT:
		_select_slot(slot_index)

func _select_slot(slot_index: int):
	var slot = slot_instances[slot_index]
	var char_id = slot.meta["char_id"]
	
	# 高亮选中
	for i in range(slot_instances.size()):
		var s = slot_instances[i]
		var slot_color = Color(0.8, 0.8, 0.8, 1)
		if i == slot_index:
			slot_color = Color(1, 1, 1, 1)
		s.modulate = slot_color
	
	if char_id:
		selected_unit = GameData.GetCharacter(char_id)
		_show_unit_detail(selected_unit)
	else:
		selected_unit = null
		_show_empty_detail(slot_index)

func _show_unit_detail(char: Dictionary):
	for child in detail_content.get_children():
		child.queue_free()
	
	var form = GrowthSystem.GetCharacterForm(char.Id)
	var level = GrowthSystem.GetCharacterLevel(char.Id)
	var bond = GrowthSystem.GetBondLevel(char.Id)
	
	# 立绘大图
	var portrait = TextureRect.new()
	portrait.custom_minimum_size = Vector2(300, 450)
	portrait.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
	if char.PortraitBase:
		portrait.texture = load(char.PortraitBase)
	detail_content.add_child(portrait)
	
	# 基础信息
	_add_detail_section("基本信息", [
		"姓名: %s" % char.Name,
		"阵营: %s" % _get_element_name(char.Element),
		"武器: %s" % char.WeaponType,
		"定位: %s" % _get_role_name(char.Role),
		"等级: %d / %d" % [level, GrowthSystem.GetMaxLevel(char.Id)],
		"突破: ★%d / 6" % form.BreakthroughLevel,
		"形态: %s" % form.FormName,
		"羁绊: Lv.%d / 10" % bond,
	])
	
	# 属性面板
	var stats = GrowthSystem.CalculateTotalStats(char.Id, form)
	_add_detail_section("属性面板", [
		"HP:     %d" % stats.HP,
		"SP:     %d" % stats.SP,
		"攻击:   %d" % stats.ATK,
		"防御:   %d" % stats.DEF,
		"魔力:   %d" % stats.MAG,
		"魔防:   %d" % stats.MDF,
		"速度:   %d" % stats.SPD,
		"暴击:   %.1f%%" % (stats.CRT * 100),
		"爆伤:   %.1f%%" % (stats.CDMG * 100),
	])
	
	# 技能列表
	_add_skill_list(char.Id)
	
	# 操作按钮
	var btn_container = HBoxContainer.new()
	btn_container.theme_override_constants["separation"] = 10
	detail_content.add_child(btn_container)
	
	var btn_level = Button.new()
	btn_level.text = "升级"
	btn_level.custom_minimum_size = Vector2(100, 40)
	btn_level.pressed.connect(_on_level_up_pressed.bind(char.Id))
	btn_container.add_child(btn_level)
	
	var btn_breakthrough = Button.new()
	btn_breakthrough.text = "突破"
	btn_breakthrough.custom_minimum_size = Vector2(100, 40)
	btn_breakthrough.disabled = (form.BreakthroughLevel >= 6)
	btn_breakthrough.pressed.connect(_on_breakthrough_pressed.bind(char.Id))
	btn_container.add_child(btn_breakthrough)
	
	var btn_change_form = Button.new()
	btn_change_form.text = "切换形态"
	btn_change_form.custom_minimum_size = Vector2(120, 40)
	btn_change_form.pressed.connect(_on_change_form_pressed.bind(char.Id))
	btn_container.add_child(btn_change_form)
	
	var btn_skills = Button.new()
	btn_skills.text = "技能升级"
	btn_skills.custom_minimum_size = Vector2(120, 40)
	btn_skills.pressed.connect(_on_skills_pressed.bind(char.Id))
	btn_container.add_child(btn_skills)

func _show_empty_detail(slot_index: int):
	for child in detail_content.get_children():
		child.queue_free()
	
	var label = Label.new()
	label.text = "点击添加角色到第 %d 位" % (slot_index + 1)
	label.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	label.vertical_alignment = VERTICAL_ALIGNMENT_CENTER
	label.theme_override_font_sizes["font_size"] = 20
	label.theme_override_colors["font_color"] = Color(0.6, 0.5, 0.7, 1)
	detail_content.add_child(label)

func _add_detail_section(title: String, lines: Array):
	var section_label = Label.new()
	section_label.text = title
	section_label.theme_override_font_sizes["font_size"] = 18
	section_label.theme_override_colors["font_color"] = Color(1, 0.7, 0.3, 1)
	section_label.theme_override_colors["font_outline_color"] = Color(0.3, 0.2, 0.1, 1)
	section_label.theme_override_constants["outline_size"] = 2
	detail_content.add_child(section_label)
	
	for line in lines:
		var l = Label.new()
		l.text = line
		l.theme_override_font_sizes["font_size"] = 14
		l.theme_override_colors["font_color"] = Color(0.9, 0.9, 1, 1)
		detail_content.add_child(l)

func _add_skill_list(char_id: String):
	var section_label = Label.new()
	section_label.text = "技能"
	section_label.theme_override_font_sizes["font_size"] = 18
	section_label.theme_override_colors["font_color"] = Color(1, 0.7, 0.3, 1)
	detail_content.add_child(section_label)
	
	var unit_data = GrowthSystem.GetUnitRuntimeData(char_id)
	if unit_data and unit_data.Skills:
		for skill_inst in unit_data.Skills:
			var skill_data = GameData.GetSkill(skill_inst.SkillId)
			if skill_data:
				var hbox = HBoxContainer.new()
				hbox.theme_override_constants["separation"] = 10
				detail_content.add_child(hbox)
				
				var icon = TextureRect.new()
				icon.custom_minimum_size = Vector2(32, 32)
				if skill_data.IconPath:
					icon.texture = load(skill_data.IconPath)
				hbox.add_child(icon)
				
				var name_l = Label.new()
				name_l.text = "%s Lv.%d" % [skill_data.Name, skill_inst.Level]
				name_l.custom_minimum_size = Vector2(150, 0)
				name_l.theme_override_font_sizes["font_size"] = 14
				hbox.add_child(name_l)
				
				var cost_l = Label.new()
				cost_l.text = "SP %d" % skill_data.Cost
				cost_l.theme_override_font_sizes["font_size"] = 12
				cost_l.theme_override_colors["font_color"] = Color(1, 0.8, 0.3, 1)
				hbox.add_child(cost_l)
				
				var type_l = Label.new()
				type_l.text = _get_skill_type_name(skill_data.Type)
				type_l.theme_override_font_sizes["font_size"] = 12
				type_l.theme_override_colors["font_color"] = Color(0.7, 0.8, 1, 1)
				hbox.add_child(type_l)

func _on_tab_changed(tab_index: int):
	# 切换标签页逻辑
	pass

func _on_back_pressed():
	Game.ChangeState(Game.GameState.Map)

func _on_level_up_pressed(char_id: String):
	# 打开升级界面
	pass

func _on_breakthrough_pressed(char_id: String):
	# 打开突破界面
	pass

func _on_change_form_pressed(char_id: String):
	# 打开形态切换界面
	pass

func _on_skills_pressed(char_id: String):
	# 打开技能升级界面
	pass

func _get_element_name(element: String) -> String:
	match element:
		"light": return "光"
		"dark": return "暗"
		"fire": return "火"
		"water": return "水"
		"wind": return "风"
		"holy": return "圣"
		"curse": return "咒"
		_: return element

func _get_role_name(role: String) -> String:
	match role:
		"dps": return "输出"
		"support": return "辅助"
		"tank": return "坦克"
		"healer": return "治疗"
		"control": return "控制"
		_: return role

func _get_skill_type_name(skill_type: int) -> String:
	match skill_type:
		0: return "主动"
		1: return "被动"
		2: return "奥义"
		3: return "普攻"
		_: return "未知"