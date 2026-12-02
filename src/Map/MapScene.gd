extends Node2D

class_name MapScene

@onready var Game = get_node("/root/Game")
@onready var MapSystem = get_node("/root/MapSystem")
@onready var AudioManager = get_node("/root/AudioManager")
@onready var EventBus = get_node("/root/EventBus")

@onready var background: TextureRect = %Background
@onready var node_paths: Node2D = %NodePaths
@onready var nodes_container: Node2D = %Nodes
@onready var player_marker: Node2D = %PlayerMarker
@onready var player_sprite: AnimatedSprite2D = %PlayerSprite
@onready var map_name: Label = %MapName
@onready var ap_value: Label = %APValue
@onready var ap_bar: ProgressBar = %APBar
@onready var btn_party: Button = %BtnParty
@onready var btn_bag: Button = %BtnBag
@onready var btn_gacha: Button = %BtnGacha
@onready var btn_menu: Button = %BtnMenu
@onready var node_info_panel: Panel = %NodeInfoPanel
@onready var node_name_label: Label = %NodeName
@onready var node_type_label: Label = %NodeType
@onready var node_desc_label: Label = %NodeDesc
@onready var btn_move: Button = %BtnMove
@onready var minimap_btn: Button = %MinimapBtn

var current_map_id: String = ""
var node_instances: Dictionary = {}
var connection_lines: Array = []
var hovered_node: String = ""

func _ready():
	MapSystem.OnNodeReached.callable(_on_node_reached).connect()
	MapSystem.OnEncounter.callable(_on_encounter).connect()
	MapSystem.OnReward.callable(_on_reward).connect()
	MapSystem.OnMapComplete.callable(_on_map_complete).connect()
	MapSystem.OnAPChanged.callable(_update_ap_display).connect()
	
	btn_party.pressed.connect(_on_party_pressed)
	btn_bag.pressed.connect(_on_bag_pressed)
	btn_gacha.pressed.connect(_on_gacha_pressed)
	btn_menu.pressed.connect(_on_menu_pressed)
	btn_move.pressed.connect(_on_move_pressed)
	minimap_btn.pressed.connect(_on_minimap_pressed)
	
	node_info_panel.visible = false
	
	# 如果已经有地图数据，初始化
	if MapSystem.CurrentMap:
		_on_map_entered(MapSystem.CurrentMap)

func _on_map_entered(map_data: Dictionary):
	current_map_id = map_data.Id
	map_name.text = map_data.DisplayName
	
	if map_data.BackgroundPath:
		background.texture = load(map_data.BackgroundPath)
	
	if map_data.BgmPath:
		AudioManager.PlayBGM(map_data.BgmPath)
	
	_build_map_nodes()
	_update_player_position()
	_update_ap_display()

func _build_map_nodes():
	# 清理旧节点
	for child in nodes_container.get_children():
		child.queue_free()
	node_instances.clear()
	connection_lines.clear()
	
	var map_nodes = GameData.GetMapNodes(current_map_id)
	
	for node_data in map_nodes:
		var ui = _create_node_ui(node_data)
		ui.position = Vector2(node_data.PositionX * 2 - 540, node_data.PositionY * 2 - 960) # 调整坐标系
		nodes_container.add_child(ui)
		node_instances[node_data.Id] = {"ui": ui, "data": node_data}
	
	# 绘制连线（在 _draw 中处理）
	# update() 调用移除 - Node2D.update() 不影响 _draw

func _create_node_ui(node_data: Dictionary) -> Control:
	var panel = Panel.new()
	panel.custom_minimum_size = Vector2(80, 80)
	panel.theme_override_styles["panel"] = StyleBoxFlat.new()
	
	var vbox = VBoxContainer.new()
	panel.add_child(vbox)
	
	# 图标
	var icon = TextureRect.new()
	icon.custom_minimum_size = Vector2(50, 50)
	icon.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
	if node_data.IconPath:
		icon.texture = load(node_data.IconPath)
	else:
		# 默认图标根据类型
		icon.texture = _get_default_icon(node_data.NodeType)
	vbox.add_child(icon)
	
	# 名称
	var name_label = Label.new()
	name_label.text = node_data.NodeName
	name_label.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	name_label.theme_override_font_sizes["font_size"] = 12
	name_label.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	vbox.add_child(name_label)
	
	# 事件
	panel.gui_input.connect(_on_node_gui_input.bind(node_data.Id))
	
	return panel

func _get_default_icon(node_type: int):
	# 返回默认图标，实际应该加载资源
	return Texture2D.new()

func _on_node_gui_input(node_id: String, event: InputEvent):
	if event is InputEventMouseButton and event.pressed and event.button_index == MOUSE_BUTTON_LEFT:
		_on_node_clicked(node_id)
	elif event is InputEventMouseMotion:
		_on_node_hovered(node_id)

func _on_node_clicked(node_id: String):
	if not MapSystem.GetAvailableNodes().has(node_id):
		return
	
	var node_data = node_instances[node_id]["data"]
	_show_node_info(node_data)

func _on_node_hovered(node_id: String):
	hovered_node = node_id
	# 高亮显示
	if node_id in node_instances:
		node_instances[node_id]["ui"].modulate = Color(1.2, 1.2, 1, 1)

func _show_node_info(node_data: Dictionary):
	node_info_panel.visible = true
	node_name_label.text = node_data.NodeName
	node_type_label.text = "类型: %s" % _get_node_type_name(node_data.NodeType)
	node_desc_label.text = "普通节点"
    if node_data.EventId:
        text = = node_data.EventId
	
	btn_move.disabled = MapSystem.CurrentActionPoints <= 0
	btn_move.text = "前往 (消耗 1 AP, 剩余 %d)" % MapSystem.CurrentActionPoints

func _get_node_type_name(node_type: int) -> String:
	match node_type:
		0: return "普通"
		1: return "战斗"
		2: return "精英"
		3: return "Boss"
		4: return "事件"
		5: return "商店"
		6: return "休息"
		7: return "剧情"
		_: return "未知"

func _on_move_pressed():
	var node_data = _get_selected_node()
	if not node_data:
		return
	
	if MapSystem.MoveToNode(node_data.Id):
		node_info_panel.visible = false

func _get_selected_node(): # Dictionary (nullable, no return type annotation)
	# 这里简化：实际应该记录当前选中的节点
	for node_id in node_instances:
		var info = node_instances[node_id]
		if info["ui"].modulate.r > 1.0:
			return info["data"]
	return {}

func _update_player_position():
	var current = MapSystem.CurrentNode
	if current and current.Id in node_instances:
		var target_pos = node_instances[current.Id]["ui"].position
		# 平滑移动
		var tween = create_tween()
		tween.tween_property(player_marker, "position", target_pos, 0.5)
		tween.set_trans(Tween.TRANS_QUAD)
		tween.set_ease(Tween.EASE_OUT)

func _update_node_visuals():
	var available = MapSystem.GetAvailableNodes()
	var visited = MapSystem.GetVisitedNodes()
	
	for node_id in node_instances:
		var info = node_instances[node_id]
		var ui = info["ui"]
		var data = info["data"]
		
		if visited.has(data.Id):
			ui.modulate = Color(0.6, 0.6, 0.6, 0.8) # 已访问变灰
		elif available.has(data.Id):
			ui.modulate = Color(1, 1, 1, 1) # 可前往正常
		else:
			ui.modulate = Color(0.4, 0.4, 0.4, 0.5) # 不可达变暗
		
		# 当前位置高亮
		if MapSystem.CurrentNode and data.Id == MapSystem.CurrentNode.Id:
			ui.modulate = Color(1, 1, 0.5, 1)

func _update_ap_display():
	ap_value.text = "%d/%d" % [MapSystem.CurrentActionPoints, MapSystem.MaxActionPoints]
	ap_bar.max_value = MapSystem.MaxActionPoints
	ap_bar.value = MapSystem.CurrentActionPoints

func _on_encounter(encounter_result: Dictionary):
	# 显示遭遇提示，然后进入战斗
	var msg = "Boss 战！"
    if not encounter_result.IsBoss:
        msg = = "遭遇敌人！"
	_add_log("[color=#ff8844]%s[/color]" % msg)
	
	# 延迟进入战斗场景
	var tween = create_tween()
	tween.tween_callback(_enter_battle.bind(encounter_result)).set_delay(1.0)

func _enter_battle(encounter_result: Dictionary):
	Game.ChangeState(Game.GameState.Battle, {"enemy_group": encounter_result.EnemyGroupId, "enemy_level": encounter_result.EnemyLevel})

func _on_reward(reward_data: Dictionary):
	# 显示奖励弹窗
	_show_reward_popup(reward_data)

func _show_reward_popup(reward_data: Dictionary):
	# 简化：打印到日志
	var texts = []
	if reward_data.Exp > 0: texts.append("经验 +%d" % reward_data.Exp)
	if reward_data.Gold > 0: texts.append("金币 +%d" % reward_data.Gold)
	for item_pair in reward_data.Items:
		var item_id = item_pair[0]
		var count = item_pair[1]
		var item = GameData.GetItem(item_id)
		var item_name = item_id
		if item:
			item_name = item.Name
		texts.append("%s x%d" % [item_name, count])
	
	if texts.size() > 0:
		_add_log("[color=#88ff88]获得: %s[/color]" % ", ".join(texts))

func _on_map_complete(map_id: String):
	_add_log("[color=#ffff88]地图探索完成: %s[/color]" % map_id)
	_show_map_complete_popup(map_id)

func _on_node_reached(node_data: Dictionary):
	# 节点到达回调
	_update_node_visuals()

func _show_map_complete_popup(map_id: String):
	# 可以弹出完成界面
	pass

func _on_party_pressed():
	Game.ChangeState(Game.GameState.Party)

func _on_bag_pressed():
	Game.ChangeState(Game.GameState.Bag)

func _on_gacha_pressed():
	Game.ChangeState(Game.GameState.Gacha)

func _on_menu_pressed():
	Game.ChangeState(Game.GameState.MainMenu)

func _on_minimap_pressed():
	# 显示小地图
	pass

func _add_log(text: String):
	print("[Map] %s" % text)

func _draw():
	# 绘制节点连线
	draw_connection_lines()

func draw_connection_lines():
	for node_id in node_instances:
		var info = node_instances[node_id]
		var data = info["data"]
		var start_pos = info["ui"].position
		
		for connected_id in data.ConnectedNodes:
			if connected_id in node_instances:
				var end_pos = node_instances[connected_id]["ui"].position
				
				# 判断连线颜色
				var color = Color(0.5, 0.3, 0.4, 0.5)
				if MapSystem.CurrentNode and (data.Id == MapSystem.CurrentNode.Id or connected_id == MapSystem.CurrentNode.Id):
					color = Color(1, 0.6, 0.3, 0.8)
				
				draw_line(start_pos, end_pos, color, 2)