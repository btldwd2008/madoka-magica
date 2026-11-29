extends Panel

class_name MapNodeUI

@onready var icon: TextureRect = %Icon
@onready var name_label: Label = %NameLabel
@onready var type_indicator: Label = %TypeIndicator
@onready var completion_mark: TextureRect = %CompletionMark

var node_data: Dictionary = null

func setup(node: Dictionary):
	node_data = node
	
	name_label.text = node.NodeName
	
	if node.IconPath:
		icon.texture = load(node.IconPath)
	
	# 类型指示器颜色
	var type_colors = {
		0: Color(0.7, 0.7, 0.8, 1), # 普通
		1: Color(1, 0.4, 0.3, 1),   # 战斗
		2: Color(1, 0.7, 0.2, 1),   # 精英
		3: Color(1, 0.2, 0.2, 1),   # Boss
		4: Color(0.5, 0.8, 1, 1),   # 事件
		5: Color(1, 0.9, 0.3, 1),   # 商店
		6: Color(0.5, 1, 0.5, 1),   # 休息
		7: Color(1, 0.6, 1, 1),     # 剧情
	}
	type_indicator.theme_override_colors["font_color"] = type_colors.get(node.NodeType, Color(1, 1, 1, 1))

func set_state(state: int):
	# 0: 不可达, 1: 可前往, 2: 当前位置, 3: 已完成
	match state:
		0:
			modulate = Color(0.4, 0.4, 0.4, 0.5)
			completion_mark.visible = false
		1:
			modulate = Color(1, 1, 1, 1)
			completion_mark.visible = false
		2:
			modulate = Color(1, 1, 0.5, 1)
			completion_mark.visible = false
		3:
			modulate = Color(0.6, 0.6, 0.6, 0.8)
			completion_mark.visible = true
			# 完成标记图标