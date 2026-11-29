extends Panel

class_name PartyMemberSlot

@onready var portrait: TextureRect = %Portrait
@onready var name_label: Label = %NameLabel
@onready var level_label: Label = %LevelLabel
@onready var breakthrough_label: Label = %BreakthroughLabel
@onready var element_icon: TextureRect = %ElementIcon
@onready var hp_label: Label = %HPLabel
@onready var atk_label: Label = %ATKLabel

func setup(char_id: String, char_data: Dictionary, form_data: Dictionary, level: int):
	name_label.text = char_data.Name
	level_label.text = "Lv. %d" % level
	breakthrough_label.text = "★%d" % form_data.BreakthroughLevel
	
	if char_data.PortraitBase:
		portrait.texture = load(char_data.PortraitBase)
	
	# 属性图标
	var element_icons = {
		"light": "res://assets/icons/element_light.png",
		"dark": "res://assets/icons/element_dark.png",
		"fire": "res://assets/icons/element_fire.png",
		"water": "res://assets/icons/element_water.png",
		"wind": "res://assets/icons/element_wind.png",
		"holy": "res://assets/icons/element_holy.png",
		"curse": "res://assets/icons/element_curse.png",
	}
	if char_data.Element in element_icons:
		element_icon.texture = load(element_icons[char_data.Element])
	
	hp_label.text = "HP: %d" % form_data.BaseHP
	atk_label.text = "ATK: %d" % form_data.BaseATK