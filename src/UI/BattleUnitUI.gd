extends Panel

class_name BattleUnitUI

@onready var portrait: TextureRect = %Portrait
@onready var name_label: Label = %NameLabel
@onready var hp_bar: ProgressBar = %HPBar
@onready var hp_label: Label = %HPLabel
@onready var sp_bar: ProgressBar = %SPBar
@onready var buff_container: HBoxContainer = %BuffContainer

var unit_data: Dictionary = null
var is_player: bool = true

func setup(unit: Dictionary, player: bool):
	unit_data = unit
	is_player = player
	
	name_label.text = unit.DisplayName
	
	if unit.PortraitPath:
		portrait.texture = load(unit.PortraitPath)
	
	hp_bar.max_value = unit.MaxHP
	hp_bar.value = unit.CurrentHP
	hp_label.text = "%d/%d" % [unit.CurrentHP, unit.MaxHP]
	
	if is_player and unit.MaxSP > 0:
		sp_bar.visible = true
		sp_bar.max_value = unit.MaxSP
		sp_bar.value = unit.CurrentSP
	else:
		sp_bar.visible = false
	
	_update_buffs()

func update_hp(current: int, max: int):
	hp_bar.max_value = max
	hp_bar.value = current
	hp_label.text = "%d/%d" % [current, max]
	
	if current <= 0:
		modulate = Color(0.5, 0.5, 0.5, 0.7)
		portrait.modulate = Color(0.5, 0.5, 0.5, 0.7)

func update_sp(current: int, max: int):
	if sp_bar.visible:
		sp_bar.max_value = max
		sp_bar.value = current

func add_buff(buff_id: String, icon_path: String, duration: int):
	var icon = TextureRect.new()
	icon.custom_minimum_size = Vector2(24, 24)
	icon.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
	if icon_path:
		icon.texture = load(icon_path)
	icon.tooltip_text = "%s (%d回合)" % [buff_id, duration]
	buff_container.add_child(icon)

func remove_buff(buff_id: String):
	for child in buff_container.get_children():
		if child.tooltip_text.begins_with(buff_id):
			child.queue_free()
			break

func _update_buffs():
	for child in buff_container.get_children():
		child.queue_free()
	
	if unit_data and unit_data.Buffs:
		for buff in unit_data.Buffs:
			add_buff(buff.Id, buff.IconPath, buff.RemainingTurns)

func play_hit_animation():
	var tween = create_tween()
	tween.tween_property(portrait, "modulate", Color(1, 0.5, 0.5, 1), 0.1)
	tween.tween_property(portrait, "modulate", Color(1, 1, 1, 1), 0.1)

func play_death_animation():
	var tween = create_tween()
	tween.tween_property(self, "modulate:a", 0, 1.0)
	tween.tween_callback(queue_free)