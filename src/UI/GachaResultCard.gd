extends Panel

class_name GachaResultCard

@onready var rarity_glow: ColorRect = %RarityGlow
@onready var portrait: TextureRect = %Portrait
@onready var name_label: Label = %NameLabel
@onready var stars_container: HBoxContainer = %StarsContainer
@onready var new_tag: Label = %NewTag

var result_data: Dictionary

func setup(result: Dictionary):
	result_data = result
	
	# 稀有度边框和光效
	var rarity_colors = {
		3: Color(0.5, 0.5, 0.6, 1),   # 3★
		4: Color(0.6, 0.4, 1, 1),     # 4★
		5: Color(1, 0.7, 0.2, 1),     # 5★
	}
	var border_color = rarity_colors.get(result.Rarity, Color(1, 1, 1, 1))
	
	var sb = get_theme_stylebox("panel")
	sb.border_color = border_color
	sb.border_width_left = 3
	sb.border_width_top = 3
	sb.border_width_right = 3
	sb.border_width_bottom = 3
	
	# 光效颜色
	rarity_glow.color = Color(border_color.r, border_color.g, border_color.b, 0.3)
	
	# 立绘/图标
	if result.PortraitPath:
		portrait.texture = load(result.PortraitPath)
	
	name_label.text = result.DisplayName
	
	# 星星
	for child in stars_container.get_children():
		child.queue_free()
	
	for i in range(result.Rarity):
		var star = TextureRect.new()
		star.custom_minimum_size = Vector2(16, 16)
		# 这里应该加载星星图标资源
		stars_container.add_child(star)
	
	new_tag.visible = result.IsNew

func play_entrance_animation():
	modulate = Color(1, 1, 1, 0)
	scale = Vector2(0.5, 0.5)
	
	var tween = create_tween()
	tween.tween_property(self, "modulate", Color(1, 1, 1, 1), 0.2)
	tween.tween_property(self, "scale", Vector2(1, 1), 0.2).set_trans(Tween.TRANS_BACK).set_ease(Tween.EASE_OUT)
	
	# 稀有度 >= 4 触发特效
	if result_data.Rarity >= 4:
		play_rarity_effect()

func play_rarity_effect():
	var original_mod = modulate
	var tween = create_tween()
	for i in range(3):
		tween.tween_property(self, "modulate", Color(1, 1, 0.5, 1), 0.1)
		tween.tween_property(self, "modulate", original_mod, 0.1)