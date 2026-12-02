extends Control

class_name GachaScene

@onready var Game = get_node("/root/Game")
@onready var GachaSystem = get_node("/root/GachaSystem")
@onready var GameData = get_node("/root/GameData")
@onready var AudioManager = get_node("/root/AudioManager")

@onready var gem_count: Label = %GemCount
@onready var ticket_count: Label = %TicketCount
@onready var pool_tabs: TabContainer = %PoolTabs
@onready var banner_image: TextureRect = %BannerImage
@onready var rateup_info: Label = %RateUpInfo
@onready var btn_single: Button = %BtnSingle
@onready var btn_ten: Button = %BtnTen
@onready var pity_label: Label = %PityLabel
@onready var soft_pity_label: Label = %SoftPityLabel
@onready var btn_history: Button = %BtnHistory
@onready var btn_rates: Button = %BtnRates
@onready var btn_back: Button = %BtnBack
@onready var result_overlay: ColorRect = %ResultOverlay
@onready var result_grid: GridContainer = %ResultGrid
@onready var btn_skip_animation: Button = %BtnSkipAnimation
@onready var btn_confirm: Button = %BtnConfirm
@onready var history_panel: Panel = %HistoryPanel
@onready var history_list: RichTextLabel = %HistoryList
@onready var btn_history_close: Button = %BtnHistoryClose
@onready var rates_panel: Panel = %RatesPanel
@onready var rates_list: RichTextLabel = %RatesList
@onready var btn_rates_close: Button = %BtnRatesClose

var current_pool_id: String = "permanent"
var current_pity: int = 0
var current_soft_pity: int = 0
var is_animating: bool = false
var last_results: Array = []

func _ready():
	btn_back.pressed.connect(_on_back_pressed)
	btn_single.pressed.connect(_on_single_pull)
	btn_ten.pressed.connect(_on_ten_pull)
	btn_history.pressed.connect(_show_history)
	btn_rates.pressed.connect(_show_rates)
	btn_skip_animation.pressed.connect(_skip_animation)
	btn_confirm.pressed.connect(_close_result)
	btn_history_close.pressed.connect(_hide_history)
	btn_rates_close.pressed.connect(_hide_rates)
	pool_tabs.tab_changed.connect(_on_pool_changed)
	
	_refresh_currency()
	_refresh_pool_info()

func _refresh_currency():
	var save = SaveManager.CurrentSave
	if save:
		gem_count.text = str(save.Currencies.get("magic_gem", 0))
		ticket_count.text = str(save.Items.get("gacha_ticket", 0))

func _refresh_pool_info():
	var pool = GachaSystem.GetPool(current_pool_id)
	if not pool:
		return
	
	if pool.BannerImage:
		banner_image.texture = load(pool.BannerImage)
	
	var rateup_text = "UP: "
	if pool.RateUps:
		var names = []
		for ru in pool.RateUps.split(";"):
			var parts = ru.split(":")
			if parts.size() >= 2:
				var char_data = GameData.GetCharacter(parts[0])
				var form_name = parts[1]
				var char_name = parts[0]
				if char_data:
					char_name = char_data.Name
				names.append("%s (%s)" % [char_name, form_name])
		rateup_text += ", ".join(names)
	else:
		rateup_text += "无"
	rateup_info.text = rateup_text
	
	# 更新保底显示
	var pity = GachaSystem.GetPity(current_pool_id)
	current_pity = pity.Current
	current_soft_pity = pity.SoftPity
	pity_label.text = "保底: %d/%d" % [current_pity, pool.PityCount]
	soft_pity_label.text = "大保底: %d/%d" % [pity.TotalPulls, pool.PityCount * 2]
	
	# 更新按钮状态
	var save = SaveManager.CurrentSave
	btn_single.disabled = save.Currencies.get("magic_gem", 0) < pool.SingleCost
	btn_ten.disabled = save.Currencies.get("magic_gem", 0) < pool.TenCost

func _on_pool_changed(tab_index: int):
	var tab = pool_tabs.get_tab_bar().get_tab_button(tab_index)
	current_pool_id = tab.name
	_refresh_pool_info()

func _on_single_pull():
	_execute_pull(1)

func _on_ten_pull():
	_execute_pull(10)

func _execute_pull(count: int):
	var pool = GachaSystem.GetPool(current_pool_id)
	var cost = pool.SingleCost * count
	
	if count == 10:
		cost = pool.TenCost
	
	var save = SaveManager.CurrentSave
	if save.Currencies.get("magic_gem", 0) < cost:
		_show_toast("魔力宝石不足")
		return
	
	is_animating = true
	result_overlay.visible = true
	btn_skip_animation.visible = true
	btn_confirm.visible = false
	
	# 清空结果网格
	for child in result_grid.get_children():
		child.queue_free()
	
	# 执行抽卡
	last_results = GachaSystem.Pull(current_pool_id, count)
	
	# 播放动画
	_play_pull_animation(last_results)

func _play_pull_animation(results: Array):
	var delay_per_card = 0.3
	
	for i in range(results.size()):
		var result = results[i]
		if not is_animating:
			break
		
		await get_tree().create_timer(delay_per_card).timeout
		
		var card = _create_result_card(result)
		result_grid.add_child(card)
		
		# 入场动画
		card.modulate = Color(1, 1, 1, 0)
		card.scale = Vector2(0.5, 0.5)
		var tween = card.create_tween()
		tween.tween_property(card, "modulate", Color(1, 1, 1, 1), 0.2)
		tween.tween_property(card, "scale", Vector2(1, 1), 0.2).set_trans(Tween.TRANS_BACK).set_ease(Tween.EASE_OUT)
		
		# 稀有度特效
		if result.Rarity >= 4:
			_play_rarity_effect(card, result.Rarity)
			await get_tree().create_timer(0.5).timeout
	
	is_animating = false
	btn_skip_animation.visible = false
	btn_confirm.visible = true
	_refresh_currency()
	_refresh_pool_info()

func _create_result_card(result: Dictionary) -> Control:
	var panel = Panel.new()
	panel.custom_minimum_size = Vector2(140, 200)
	panel.theme_override_styles["panel"] = StyleBoxFlat.new()
	
	var vbox = VBoxContainer.new()
	vbox.theme_override_constants["separation"] = 5
	vbox.alignment = BoxContainer.ALIGNMENT_CENTER
	panel.add_child(vbox)
	
	# 稀有度颜色边框
	var rarity_colors = {
		3: Color(0.5, 0.5, 0.6, 1),
		4: Color(0.6, 0.4, 1, 1),
		5: Color(1, 0.7, 0.2, 1),
	}
	var border_color = rarity_colors.get(result.Rarity, Color(1, 1, 1, 1))
	panel.add_theme_stylebox_override("panel", StyleBoxFlat.new())
	panel.get_theme_stylebox("panel").border_color = border_color
	panel.get_theme_stylebox("panel").border_width = 3
	
	# 立绘/图标
	var icon = TextureRect.new()
	icon.custom_minimum_size = Vector2(100, 150)
	icon.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
	if result.Type == "character" and result.PortraitPath:
		icon.texture = load(result.PortraitPath)
	elif result.Type == "item":
		var item = GameData.GetItem(result.ItemId)
		if item and item.IconPath:
			icon.texture = load(item.IconPath)
	vbox.add_child(icon)
	
	# 名称
	var name_label = Label.new()
	name_label.text = result.DisplayName
	name_label.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	name_label.theme_override_font_sizes["font_size"] = 14
	name_label.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	name_label.custom_minimum_size = Vector2(120, 40)
	vbox.add_child(name_label)
	
	# 稀有度星星
	var stars = HBoxContainer.new()
	stars.alignment = BoxContainer.ALIGNMENT_CENTER
	for s in range(result.Rarity):
		var star = TextureRect.new()
		star.custom_minimum_size = Vector2(16, 16)
		# 这里应该加载星星图标
		stars.add_child(star)
	vbox.add_child(stars)
	
	# 新获得标记
	if result.IsNew:
		var new_label = Label.new()
		new_label.text = "NEW!"
		new_label.theme_override_colors["font_color"] = Color(1, 0.9, 0.2, 1)
		new_label.theme_override_font_sizes["font_size"] = 12
		vbox.add_child(new_label)
	
	return panel

func _play_rarity_effect(card: Control, rarity: int):
	# 简化：闪光效果
	var tween = card.create_tween()
	var original_mod = card.modulate
	for i in range(3):
		tween.tween_property(card, "modulate", Color(1, 1, 0.5, 1), 0.1)
		tween.tween_property(card, "modulate", original_mod, 0.1)

func _skip_animation():
	is_animating = false
	btn_skip_animation.visible = false
	btn_confirm.visible = true
	
	# 直接显示所有结果
	for child in result_grid.get_children():
		child.queue_free()
	
	for result in last_results:
		var card = _create_result_card(result)
		result_grid.add_child(card)

func _close_result():
	result_overlay.visible = false
	last_results.clear()

func _show_history():
	history_panel.visible = true
	_refresh_history()

func _hide_history():
	history_panel.visible = false

func _refresh_history():
	var history = GachaSystem.GetHistory(current_pool_id)
	history_list.clear()
	history_list.bbcode_enabled = true
	
	for entry in history:
		var time_str = Time.get_datetime_string_from_unix_time(entry.Timestamp)
		var color = _get_rarity_color(entry.Rarity)
		history_list.append_text("[color=#888888]%s[/color] [color=%s]%s[/color] %s\n" % [
			time_str, color, entry.Name, "NEW" if entry.IsNew else ""
		])

func _show_rates():
	rates_panel.visible = true
	_refresh_rates()

func _hide_rates():
	rates_panel.visible = false

func _refresh_rates():
	var pool = GachaSystem.GetPool(current_pool_id)
	rates_list.clear()
	rates_list.bbcode_enabled = true
	
	rates_list.append_text("[color=#ffff88]=== %s 概率公示 ===[/color]\n\n" % pool.Name)
	
	# 角色稀有度概率
	rates_list.append_text("[color=#ffffff]角色获取概率:[/color]\n")
	rates_list.append_text("  ★★★★★ (5★): %.3f%%\n" % (pool.Rate5Star * 100))
	rates_list.append_text("  ★★★★  (4★): %.3f%%\n" % (pool.Rate4Star * 100))
	rates_list.append_text("  ★★★   (3★): %.3f%%\n" % (pool.Rate3Star * 100))
	rates_list.append_text("\n")
	
	# UP 角色
	if pool.RateUps:
		rates_list.append_text("[color=#ffaa44]当期 UP 角色:[/color]\n")
		for ru in pool.RateUps.split(";"):
			var parts = ru.split(":")
			if parts.size() >= 3:
				var char = GameData.GetCharacter(parts[0])
				var char_name = parts[0]
				if char:
					char_name = char.Name
				rates_list.append_text("  %s (%s): %.3f%%\n" % [
					char_name,
					parts[1],
					float(parts[2]) * 100
				])
		rates_list.append_text("\n")
	
	# 保底机制
	rates_list.append_text("[color=#ffffff]保底机制:[/color]\n")
	rates_list.append_text("  小保底: %d 抽必出 4★/5★\n" % pool.PityCount)
	rates_list.append_text("  大保底: %d 抽必出 5★ UP 角色\n" % (pool.PityCount * 2))
	rates_list.append_text("  软保底: 第 %d 抽起概率递增\n" % pool.SoftPityStart)
	rates_list.append_text("\n")
	
	# 十连保底
	rates_list.append_text("[color=#ffffff]十连保底:[/color]\n")
	rates_list.append_text("  每 10 抽保底至少 1 个 4★\n")
	
	# 物品掉落
	if pool.Items:
		rates_list.append_text("\n[color=#ffffff]常驻物品掉落:[/color]\n")
		for item_str in pool.Items.split(";"):
			var parts = item_str.split(":")
			if parts.size() >= 4:
				var item = GameData.GetItem(parts[0])
				var item_name = parts[0]
				if item:
					item_name = item.Name
				rates_list.append_text("  %s: %.2f%%\n" % [item_name, float(parts[2]) * 100])

func _get_rarity_color(rarity: int) -> String:
	match rarity:
		5: return "#ffaa44"
		4: return "#aa66ff"
		3: return "#8888aa"
		_: return "#ffffff"

func _show_toast(text: String):
	var label = Label.new()
	label.text = text
	label.theme_override_font_sizes["font_size"] = 18
	label.theme_override_colors["font_color"] = Color(1, 1, 1, 1)
	
	var panel = Panel.new()
	panel.add_child(label)
	panel.position = Vector2(540, 500)
	panel.anchor_right = 0.5
	panel.anchor_bottom = 0.5
	add_child(panel)
	
	var tween = panel.create_tween()
	tween.tween_property(panel, "modulate:a", 0, 1.0).set_delay(2.0)
	tween.tween_callback(panel.queue_free)

func _on_back_pressed():
	Game.ChangeState(Game.GameState.Map)