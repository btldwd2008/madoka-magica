extends Button

class_name SkillCard

@onready var skill_icon: TextureRect = %Icon
@onready var name_label: Label = %NameLabel
@onready var cost_label: Label = %CostLabel
@onready var type_label: Label = %TypeLabel
@onready var target_label: Label = %TargetLabel
@onready var level_label: Label = %LevelLabel

var skill_data: Dictionary
var skill_inst: Dictionary

func setup(skill_inst_data: Dictionary, skill_def: Dictionary):
	skill_inst = skill_inst_data
	skill_data = skill_def
	
	if skill_data.IconPath:
		skill_icon.texture = load(skill_data.IconPath)
	
	name_label.text = skill_data.Name
	cost_label.text = "SP %d" % skill_data.Cost
	
	var type_names = ["主动", "被动", "奥义", "普攻"]
	var type_label_text = "未知"
	if skill_data.Type < type_names.size():
		type_label_text = type_names[skill_data.Type]
	type_label.text = type_label_text
	
	var target_names = ["单体敌人", "全体敌人", "指定数量敌人", "单体我方", "全体我方", "自身", "随机"]
	var target_label_text = "未知"
	if skill_data.TargetType < target_names.size():
		target_label_text = target_names[skill_data.TargetType]
	target_label.text = target_label_text
	
	level_label.text = "Lv. %d" % skill_inst.Level
	
	# 根据稀有度/类型设置边框颜色
	if skill_data.Type == 2: # 奥义
		get_theme_stylebox("normal").border_color = Color(1, 0.7, 0.2, 1)
		get_theme_stylebox("hover").border_color = Color(1, 0.9, 0.4, 1)

func set_affordable(can_afford: bool):
	disabled = not can_afford
	var modulate_color = Color(0.5, 0.5, 0.5, 0.7)
	if can_afford:
		modulate_color = Color(1, 1, 1, 1)
	modulate = modulate_color