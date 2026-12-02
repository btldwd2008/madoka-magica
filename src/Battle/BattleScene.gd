extends Node2D

class_name BattleScene

# 单例引用
@onready var Game = get_node("/root/Game")
@onready var BattleSystem = get_node("/root/BattleSystem")
@onready var AudioManager = get_node("/root/AudioManager")
@onready var EventBus = get_node("/root/EventBus")

# UI 节点
@onready var background: Sprite2D = %Background
@onready var player_units_container: HBoxContainer = %PlayerUnits
@onready var enemy_units_container: HBoxContainer = %EnemyUnits
@onready var turn_info: Label = %TurnInfo
@onready var sp_label: Label = %SPValue
@onready var sp_bar: ProgressBar = %SPBar
@onready var action_log: RichTextLabel = %ActionLog
@onready var skill_cards_container: HBoxContainer = %SkillCards
@onready var btn_skill: Button = %BtnSkill
@onready var btn_ultimate: Button = %BtnUltimate
@onready var ultimate_gauge: ProgressBar = %UltimateGauge
@onready var btn_guard: Button = %BtnGuard
@onready var btn_auto: Button = %BtnAuto
@onready var target_selector: Control = %TargetSelector
@onready var battle_result: Panel = %BattleResult
@onready var result_title: Label = %ResultTitle
@onready var rewards_list: VBoxContainer = %RewardsList
@onready var btn_continue: Button = %BtnContinue

# 状态
var current_battle: Dictionary = {}
var selected_skill
var selecting_target: bool = false
var selected_targets: Array = []
var skill_card_instances: Array = []
var unit_ui_instances: Dictionary = {}

func _ready():
	# 连接信号
	BattleSystem.OnBattleStart.callable(_on_battle_start).connect()
	BattleSystem.OnBattleEnd.callable(_on_battle_end).connect()
	BattleSystem.OnTurnChanged.callable(_on_turn_changed).connect()
	BattleSystem.OnSkillUsed.callable(_on_skill_used).connect()
	BattleSystem.OnDamageDealt.callable(_on_damage_dealt).connect()
	BattleSystem.OnUnitDied.callable(_on_unit_died).connect()
	
	btn_skill.pressed.connect(_on_skill_pressed)
	btn_ultimate.pressed.connect(_on_ultimate_pressed)
	btn_guard.pressed.connect(_on_guard_pressed)
	btn_auto.toggled.connect(_on_auto_toggled)
	btn_continue.pressed.connect(_on_continue_pressed)
	
	# 隐藏战斗结果面板
	battle_result.visible = false
	target_selector.visible = false
	
	# 如果已经有战斗数据，初始化 UI
	if BattleSystem.CurrentBattle:
		_on_battle_start()

func _on_battle_start():
	current_battle = BattleSystem.CurrentBattle
	_setup_background()
	_setup_units()
	_update_ui()
	_clear_log()
	_add_log("[color=#ffff88]战斗开始！[/color]")

func _setup_background():
	var bg_path = current_battle.get("enemy_group_id", "")
	var group = GameData.GetEnemyGroup(bg_path)
	if group and group.BattleBackground:
		background.texture = load(group.BattleBackground)
		# 播放 BGM
		if group.BackgroundMusic:
			AudioManager.PlayBGM(group.BackgroundMusic)

func _setup_units():
	# 清理旧单位
	for child in player_units_container.get_children():
		child.queue_free()
	for child in enemy_units_container.get_children():
		child.queue_free()
	skill_card_instances.clear()
	unit_ui_instances.clear()
	
	# 创建我方单位 UI
	for unit in current_battle.PlayerUnits:
		var ui = _create_unit_ui(unit, true)
		player_units_container.add_child(ui)
		unit_ui_instances[unit.UnitId] = ui
	
	# 创建敌方单位 UI
	for unit in current_battle.EnemyUnits:
		var ui = _create_unit_ui(unit, false)
		enemy_units_container.add_child(ui)
		unit_ui_instances[unit.UnitId] = ui
	
	# 创建技能卡牌（当前行动单位）
	_update_skill_cards()

func _create_unit_ui(unit: Dictionary, is_player: bool) -> Control:
	# 这里简化：实际应该实例化 BattleUnitUI.tscn
	var panel = Panel.new()
	panel.custom_minimum_size = Vector2(120, 160)
	
	var vbox = VBoxContainer.new()
	panel.add_child(vbox)
	
	# 立绘
	var portrait = TextureRect.new()
	portrait.custom_minimum_size = Vector2(100, 140)
	portrait.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
	if unit.PortraitPath:
		portrait.texture = load(unit.PortraitPath)
	vbox.add_child(portrait)
	
	# 名称
	var name_label = Label.new()
	name_label.text = unit.DisplayName
	name_label.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	name_label.theme_override_font_sizes["font_size"] = 14
	vbox.add_child(name_label)
	
	# HP 条
	var hp_bar = ProgressBar.new()
	hp_bar.min_value = 0
	hp_bar.max_value = unit.MaxHP
	hp_bar.value = unit.CurrentHP
	hp_bar.custom_minimum_size = Vector2(100, 12)
	vbox.add_child(hp_bar)
	
	var hp_label = Label.new()
	hp_label.text = "%d/%d" % [unit.CurrentHP, unit.MaxHP]
	hp_label.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	hp_label.theme_override_font_sizes["font_size"] = 12
	vbox.add_child(hp_label)
	
	# 存储引用
	unit_ui_instances[unit.UnitId] = {
		"panel": panel,
		"portrait": portrait,
		"hp_bar": hp_bar,
		"hp_label": hp_label,
		"unit": unit
	}
	
	return panel

func _update_skill_cards():
	# 清理旧卡牌
	for child in skill_cards_container.get_children():
		child.queue_free()
	skill_card_instances.clear()
	
	# 获取当前行动单位
	if BattleSystem.CurrentActionIndex >= current_battle.ActionOrder.size():
		return
	
	var acting_unit = current_battle.ActionOrder[BattleSystem.CurrentActionIndex]
	if not acting_unit.IsPlayer:
		return # 敌人回合不显示卡牌
	
	# 创建技能卡牌
	for skill_inst in acting_unit.Skills:
		var skill_data = GameData.GetSkill(skill_inst.SkillId)
		if not skill_data:
			continue
		
		var btn = Button.new()
		btn.text = "%s (SP%d)" % [skill_data.Name, skill_data.Cost]
		btn.custom_minimum_size = Vector2(140, 50)
		btn.theme_override_font_sizes["font_size"] = 16
		btn.disabled = (current_battle.PlayerSP < skill_data.Cost)
		
		# 绑定技能数据
		btn.meta = {"skill": skill_inst, "skill_data": skill_data}
		btn.pressed.connect(_on_skill_card_pressed.bind(skill_inst, skill_data))
		
		skill_cards_container.add_child(btn)
		skill_card_instances.append(btn)
	
	# 更新奥义按钮
	if acting_unit.Ultimate:
		var ult_data = GameData.GetSkill(acting_unit.Ultimate.SkillId)
		btn_ultimate.disabled = (current_battle.PlayerEnergy[acting_unit.UnitId] < 100)
		ultimate_gauge.value = current_battle.PlayerEnergy[acting_unit.UnitId]
		btn_ultimate.text = "奥义"
		if ult_data:
			btn_ultimate.text = "奥义: %s" % ult_data.Name
		else:
			btn_ultimate.disabled = true
			btn_ultimate.text = "无奥义"

func _update_ui():
	if not current_battle:
		return
	
	var turn_owner_text = "敌方行动"
	if current_battle.CurrentTurnOwner == 0:
		turn_owner_text = "我方行动"
	turn_info.text = "第 %d 回合 - %s" % [current_battle.Turn, turn_owner_text]
	
	sp_label.text = "%d/%d" % [current_battle.PlayerSP, current_battle.MaxSP]
	sp_bar.max_value = current_battle.MaxSP
	sp_bar.value = current_battle.PlayerSP
	
	_update_skill_cards()
	_update_unit_hp()

func _update_unit_hp():
	for unit_id in unit_ui_instances:
		var ui_data = unit_ui_instances[unit_id]
		var unit = _find_unit_by_id(unit_id)
		if unit:
			ui_data["hp_bar"].max_value = unit.MaxHP
			ui_data["hp_bar"].value = unit.CurrentHP
			ui_data["hp_label"].text = "%d/%d" % [unit.CurrentHP, unit.MaxHP]
			
			# 死亡变灰
			if not unit.IsAlive:
				ui_data["panel"].modulate = Color(0.5, 0.5, 0.5, 0.7)
				ui_data["portrait"].modulate = Color(0.5, 0.5, 0.5, 0.7)

func _find_unit_by_id(unit_id: String) -> Dictionary:
	for unit in current_battle.PlayerUnits + current_battle.EnemyUnits:
		if unit.UnitId == unit_id:
			return unit
	return {}

func _on_turn_changed(turn: int):
	_update_ui()
	_add_log("[color=#88ffff]第 %d 回合开始[/color]" % turn)

func _on_skill_used(caster: Dictionary, skill_data: Dictionary):
	if skill_data:
		_add_log("%s 使用了 [color=#ff88ff]%s[/color]" % [caster.DisplayName, skill_data.Name])
		
		# 播放动画触发器
		if skill_data.AnimationTrigger:
			_play_spine_animation(caster.UnitId, skill_data.AnimationTrigger)
		
		# 播放音效
		if skill_data.SfxPath:
			AudioManager.PlaySE(skill_data.SfxPath)

func _on_damage_dealt(target: Dictionary, result: Dictionary):
	var color = "#44ff44"
    if result.Damage > 0:
        color = "#ff4444"
	var crit_text = ""
    if result.IsCritical:
        crit_text = "[color=#ffff00] 暴击！[/color]"
	var eff_text = ""
	if result.Effectiveness > 1.0:
		eff_text = " [color=#00ff00]弱点！[/color]"
	elif result.Effectiveness < 1.0:
		eff_text = " [color=#ff8800]抵抗[/color]"
	
	_add_log("%s 受到 [color=%s]%d[/color] 点伤害%s%s" % [
		target.DisplayName, color, abs(result.Damage), crit_text, eff_text
	])
	
	# 受击动画
	_play_spine_animation(target.UnitId, "hit")

func _on_unit_died(unit: Dictionary):
	_add_log("[color=#ff4444]%s 倒下了[/color]" % unit.DisplayName)
	_play_spine_animation(unit.UnitId, "death")

func _on_battle_end(result: int):
	var rewards = BattleSystem.CalculateRewards(current_battle) # 需要暴露或重新计算
	
	battle_result.visible = true
	if result == 1: # Victory
		result_title.text = "胜利！"
		result_title.theme_override_colors["font_color"] = Color(1, 0.9, 0.3, 1)
		_add_log("[color=#88ff88]战斗胜利！[/color]")
		_show_rewards(rewards)
	else:
		result_title.text = "失败..."
		result_title.theme_override_colors["font_color"] = Color(1, 0.4, 0.4, 1)
		_add_log("[color=#ff4444]战斗失败...[/color]")
	
	# 禁用操作按钮
	btn_skill.disabled = true
	btn_ultimate.disabled = true
	btn_guard.disabled = true
	btn_auto.disabled = true

func _show_rewards(rewards: Dictionary):
	for child in rewards_list.get_children():
		child.queue_free()
	
	if rewards.Exp > 0:
		_add_reward_item("经验: %d" % rewards.Exp)
	if rewards.Gold > 0:
		_add_reward_item("金币: %d" % rewards.Gold)
	for item_pair in rewards.Items:
		var item_id = item_pair[0]
		var count = item_pair[1]
		var item = GameData.GetItem(item_id)
		var item_name = item_id
		if item:
			item_name = item.Name
		_add_reward_item("%s x%d" % [item_name, count])

func _add_reward_item(text: String):
	var label = Label.new()
	label.text = text
	label.theme_override_font_sizes["font_size"] = 18
	label.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	rewards_list.add_child(label)

func _on_continue_pressed():
	battle_result.visible = false
	Game.ChangeState(Game.GameState.Map)

# ===== UI 交互 =====

func _on_skill_pressed():
	# 技能模式：等待选择技能卡牌
	_add_log("选择要使用的技能...")

func _on_skill_card_pressed(skill_inst: Dictionary, skill_data: Dictionary):
	selected_skill = {"inst": skill_inst, "data": skill_data}
	_start_target_selection(skill_data)

func _on_ultimate_pressed():
	var acting_unit = current_battle.ActionOrder[BattleSystem.CurrentActionIndex]
	if acting_unit.Ultimate and current_battle.PlayerEnergy[acting_unit.UnitId] >= 100:
		var ult_data = GameData.GetSkill(acting_unit.Ultimate.SkillId)
		selected_skill = {"inst": acting_unit.Ultimate, "data": ult_data}
		_start_target_selection(ult_data)

func _on_guard_pressed():
	var acting_unit = current_battle.ActionOrder[BattleSystem.CurrentActionIndex]
	BattleSystem.Guard(acting_unit)
	selected_skill = null

func _on_auto_toggled(pressed: bool):
	current_battle.IsAuto = pressed
	_add_log("自动战斗: %s" % ["关闭", "开启"][int(pressed)])

func _start_target_selection(skill_data: Dictionary):
	selecting_target = true
	selected_targets.clear()
	target_selector.visible = true
	
	# 高亮可选目标
	var candidates = _get_target_candidates(skill_data)
	for unit_id in candidates:
		if unit_id in unit_ui_instances:
			unit_ui_instances[unit_id]["panel"].modulate = Color(1, 1, 0.5, 1)
	
	# 绑定点击事件
	target_selector.gui_input.connect(_on_target_gui_input.bind(skill_data))

func _get_target_candidates(skill_data: Dictionary) -> Array:
	var candidates = []
	var is_player = BattleSystem.CurrentTurnOwner == 0
	
	if skill_data.TargetType == 0: # SingleEnemy
		for unit in current_battle.EnemyUnits:
			if unit.IsAlive:
				candidates.append(unit.UnitId)
	elif skill_data.TargetType == 1: # AllEnemies
		for unit in current_battle.EnemyUnits:
			if unit.IsAlive:
				candidates.append(unit.UnitId)
	elif skill_data.TargetType == 3: # SingleAlly
		for unit in current_battle.PlayerUnits:
			if unit.IsAlive:
				candidates.append(unit.UnitId)
	elif skill_data.TargetType == 4: # AllAllies
		for unit in current_battle.PlayerUnits:
			if unit.IsAlive:
				candidates.append(unit.UnitId)
	elif skill_data.TargetType == 5: # Self
		var acting = current_battle.ActionOrder[BattleSystem.CurrentActionIndex]
		candidates.append(acting.UnitId)
	
	return candidates

func _on_target_gui_input(event: InputEvent, skill_data: Dictionary):
	if not selecting_target or not event is InputEventMouseButton:
		return
	
	if not event.pressed:
		return
	
	# 检查点击了哪个单位
	var mouse_pos = target_selector.get_global_mouse_position()
	for unit_id in unit_ui_instances:
		var ui_data = unit_ui_instances[unit_id]
		var panel = ui_data["panel"]
		if panel.get_global_rect().has_point(mouse_pos):
			_select_target(unit_id, skill_data)
			break

func _select_target(unit_id: String, skill_data: Dictionary):
	selected_targets.append(unit_id)
	
	# 检查是否选够了目标
	var required = 1
    if skill_data.TargetType == 2:
        required = skill_data.TargetCount
	if skill_data.TargetType in [1, 4]: # 全体
		required = 999
	
	if selected_targets.size() >= required or skill_data.TargetType in [1, 4, 5]:
		_confirm_targets(skill_data)

func _confirm_targets(skill_data: Dictionary):
	selecting_target = false
	target_selector.visible = false
	target_selector.gui_input.disconnect(_on_target_gui_input)
	
	# 恢复高亮
	for unit_id in unit_ui_instances:
		var ui_data = unit_ui_instances[unit_id]
		var unit = _find_unit_by_id(unit_id)
		ui_data["panel"].modulate = Color(0.5, 0.5, 0.5, 0.7)
    if unit.IsAlive:
        modulate = Color(1, 1, 1, 1)
	
	# 执行技能
	var acting_unit = current_battle.ActionOrder[BattleSystem.CurrentActionIndex]
	var targets = []
	for tid in selected_targets:
		var unit = _find_unit_by_id(tid)
		if unit:
			targets.append(unit)
	
	if selected_skill:
		if selected_skill["data"].CostType == 2: # Energy (奥义)
			BattleSystem.UseUltimate(acting_unit)
		else:
			BattleSystem.UseSkill(acting_unit, selected_skill["inst"], targets)
	
	selected_skill = null
	selected_targets.clear()

# ===== 辅助 =====

func _play_spine_animation(unit_id: String, anim: String):
	if unit_id in unit_ui_instances:
		# 这里应该控制 SpineSprite 播放动画
		# unit_ui_instances[unit_id]["spine"].animation = anim
		pass

func _add_log(text: String):
	var time = Time.get_datetime_dict_from_system()
	action_log.append_text("[%s] %s\n" % [str(time["hour"]), text])
	action_log.scroll_to_bottom()

func _clear_log():
	action_log.clear()