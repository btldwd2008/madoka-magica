extends Button

class_name ItemButton

var item_id: String
var item_data: Dictionary
var count: int

@onready var icon = TextureRect.new()
@onready var count_label = Label.new()

func _init():
    add_child(icon)
    add_child(count_label)
    
    icon.custom_minimum_size = Vector2(80, 80)
    icon.stretch_mode = TextureRect.StretchMode.KEEP_ASPECT_CENTERED
    icon.anchors_preset = Control.PRESET_CENTER
    icon.anchor_bottom = 0.6
    
    count_label.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
    count_label.vertical_alignment = VERTICAL_ALIGNMENT_BOTTOM
    count_label.anchors_preset = Control.PRESET_FULL_RECT
    count_label.offset_right = -5
    count_label.offset_bottom = -5
    count_label.add_theme_font_size_override("font_size", 16)
    count_label.add_theme_color_override("font_color", Color(1, 1, 1, 1))
    count_label.add_theme_constant_override("outline_size", 2)
    count_label.add_theme_color_override("font_outline_color", Color(0, 0, 0, 1))

func setup(id: String, data: Dictionary, cnt: int):
    item_id = id
    item_data = data
    count = cnt
    
    if data.IconPath != "":
        icon.texture = load(data.IconPath)
    
    if count > 1:
        count_label.text = "x%d" % count
    else:
        count_label.text = ""
    
    # 稀有度边框
    var rarity_colors = {
        1: Color(0.7, 0.7, 0.7, 1),
        2: Color(0.3, 0.8, 0.3, 1),
        3: Color(0.3, 0.6, 1, 1),
        4: Color(0.8, 0.3, 1, 1),
        5: Color(1, 0.7, 0.2, 1)
    }
    var border_color = rarity_colors.get(data.Rarity, Color(1, 1, 1, 1))
    add_theme_constant_override("border_width", 2)
    add_theme_color_override("border_color", border_color)

func get_item_id() -> String:
    return item_id

func get_count() -> int:
    return count