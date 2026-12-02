extends Control

# 背包场景：材料、消耗品、礼物、记忆、重要道具分标签管理

const ItemButton = preload("res://src/Bag/ItemButton.gd")

@onready var material_grid = $TabContainer/MaterialsTab/MaterialGrid
@onready var consumable_grid = $TabContainer/ConsumablesTab/ConsumableGrid
@onready var gift_grid = $TabContainer/GiftsTab/GiftGrid
@onready var memory_list = $TabContainer/MemoriesTab/MemoryList
@onready var key_item_list = $TabContainer/KeyItemsTab/KeyItemList
@onready var detail_panel = $ItemDetailPanel
@onready var detail_icon = $ItemDetailPanel/DetailContent/DetailIcon
@onready var detail_name = $ItemDetailPanel/DetailContent/DetailName
@onready var detail_rarity = $ItemDetailPanel/DetailContent/DetailRarity
@onready var detail_type = $ItemDetailPanel/DetailContent/DetailType
@onready var detail_desc = $ItemDetailPanel/DetailContent/DetailDesc
@onready var detail_count = $ItemDetailPanel/DetailContent/DetailCount
@onready var use_btn = $ItemDetailPanel/DetailContent/DetailActions/UseBtn
@onready var give_btn = $ItemDetailPanel/DetailContent/DetailActions/GiveBtn
@onready var discard_btn = $ItemDetailPanel/DetailContent/DetailActions/DiscardBtn
@onready var tooltip = $ItemTooltip
@onready var tooltip_name = $ItemTooltip/TooltipContent/TooltipName
@onready var tooltip_desc = $ItemTooltip/TooltipContent/TooltipDesc

@onready var gold_label = $TopBar/CurrencyContainer/GoldLabel
@onready var gem_label = $TopBar/CurrencyContainer/GemLabel
@onready var grief_seed_label = $TopBar/CurrencyContainer/GriefSeedLabel
@onready var close_btn = $TopBar/CloseBtn

var current_item_id: String = ""
var current_item_data: Dictionary = {}
var selected_item_button: Button = null

func _ready():
    Game.Instance.connect("GameStateChanged", Callable(self, "_on_game_state_changed"))
    close_btn.pressed.connect(_on_close_pressed)
    use_btn.pressed.connect(_on_use_pressed)
    give_btn.pressed.connect(_on_give_pressed)
    discard_btn.pressed.connect(_on_discard_pressed)
    
    $TabContainer.tab_changed.connect(_on_tab_changed)
    
    refresh_all()
    update_currency()

func _on_game_state_changed(new_state):
    if new_state == Game.GameState.Bag:
        refresh_all()
        update_currency()

func _on_tab_changed(tab_index):
    refresh_current_tab()

func refresh_all():
    refresh_materials()
    refresh_consumables()
    refresh_gifts()
    refresh_memories()
    refresh_key_items()
    update_currency()

func refresh_current_tab():
    match $TabContainer.current_tab:
        0: refresh_materials()
        1: refresh_consumables()
        2: refresh_gifts()
        3: refresh_memories()
        4: refresh_key_items()

func update_currency():
    var save = SaveManager.Instance.CurrentSave
    if save:
        gold_label.text = str(save.GetItemCount("gold"))
        gem_label.text = str(save.GetItemCount("magic_gem"))
        grief_seed_label.text = str(save.GetItemCount("grief_seed"))

func refresh_materials():
    clear_grid(material_grid)
    var items = get_items_by_type(0) # ItemType.Material
    for item_data in items:
        create_item_button(material_grid, item_data)

func refresh_consumables():
    clear_grid(consumable_grid)
    var items = get_items_by_type(1) # ItemType.Consumable
    for item_data in items:
        create_item_button(consumable_grid, item_data)

func refresh_gifts():
    clear_grid(gift_grid)
    var items = get_items_by_type(4) # ItemType.Gift
    for item_data in items:
        create_item_button(gift_grid, item_data)

func refresh_memories():
    for child in memory_list.get_children():
        child.queue_free()
    
    var save = SaveManager.Instance.CurrentSave
    if not save: return
    
    for mem_id in save.OwnedMemories:
        var mem_data = GameData.Instance.GetMemory(mem_id)
        if not mem_data: continue
        
        var btn = create_memory_button(mem_data, save.GetItemCount(mem_id))
        memory_list.add_child(btn)

func refresh_key_items():
    for child in key_item_list.get_children():
        child.queue_free()
    
    var items = get_items_by_type(6) # ItemType.Key
    for item_data in items:
        var btn = create_key_item_button(item_data)
        key_item_list.add_child(btn)

func get_items_by_type(item_type: int) -> Array:
    var result = []
    var save = SaveManager.Instance.CurrentSave
    if not save: return result
    
    for item_id in save.Inventory:
        var data = GameData.Instance.GetItem(item_id)
        if data and data.Type == item_type:
            result.append({
                "id": item_id,
                "data": data,
                "count": save.GetItemCount(item_id)
            })
    return result

func create_item_button(parent: GridContainer, item_data: Dictionary):
    var btn = ItemButton.new()
    btn.setup(item_data["id"], item_data["data"], item_data["count"])
    btn.gui_input.connect(Callable(self, "_on_item_gui_input").bind(item_data["id"], btn))
    parent.add_child(btn)

func create_memory_button(mem_data, count: int) -> Button:
    var hbox = HBoxContainer.new()
    hbox.add_theme_constant_override("separation", 10)
    
    var icon = TextureRect.new()
    icon.custom_minimum_size = Vector2(50, 50)
    icon.custom_maximum_size = Vector2(50, 50)
    icon.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
    if mem_data.IconPath != "":
        icon.texture = load(mem_data.IconPath)
    hbox.add_child(icon)
    
    var vbox = VBoxContainer.new()
    var name_label = Label.new()
    name_label.text = mem_data.Name
    name_label.add_theme_font_size_override("font_size", 18)
    name_label.add_theme_color_override("font_color", Color(1, 0.95, 0.9))
    vbox.add_child(name_label)
    
    var desc_label = Label.new()
    desc_label.text = mem_data.Description
    desc_label.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
    desc_label.add_theme_font_size_override("font_size", 14)
    desc_label.add_theme_color_override("font_color", Color(0.8, 0.7, 0.9))
    vbox.add_child(desc_label)
    
    var attr_label = Label.new()
    attr_label.text = "效果: " + mem_data.AttributeText
    attr_label.add_theme_font_size_override("font_size", 14)
    attr_label.add_theme_color_override("font_color", Color(0.7, 1, 0.7))
    vbox.add_child(attr_label)
    
    hbox.add_child(vbox)
    
    var count_label = Label.new()
    count_label.text = "x" + str(count)
    count_label.add_theme_font_size_override("font_size", 18)
    count_label.add_theme_color_override("font_color", Color(1, 0.85, 0.3))
    count_label.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
    hbox.add_child(count_label)
    
    return hbox

func create_key_item_button(item_data: Dictionary):
    var btn = ItemButton.new()
    btn.setup(item_data["id"], item_data["data"], item_data["count"])
    btn.gui_input.connect(Callable(self, "_on_item_gui_input").bind(item_data["id"], btn))
    return btn

func clear_grid(grid: GridContainer):
    for child in grid.get_children():
        child.queue_free()

func _on_item_gui_input(event: InputEvent, item_id: String, btn: Button):
    if event is InputEventMouseButton and event.pressed and event.button_index == MOUSE_BUTTON_LEFT:
        show_detail(item_id, btn)
    elif event is InputEventMouseButton and event.pressed and event.button_index == MOUSE_BUTTON_RIGHT:
        hide_detail()

func show_detail(item_id: String, btn: Button):
    current_item_id = item_id
    current_item_data = GameData.Instance.GetItem(item_id)
    if not current_item_data: return
    
    selected_item_button = btn
    
    detail_name.text = current_item_data.Name
    detail_type.text = get_type_name(current_item_data.Type)
    detail_desc.text = current_item_data.Description
    
    var save = SaveManager.Instance.CurrentSave
    var count = 0
    if save:
        count = save.GetItemCount(item_id)
    detail_count.text = "持有: %d" % count
    
    if current_item_data.IconPath != "":
        detail_icon.texture = load(current_item_data.IconPath)
    
    # 稀有度星星
    for child in detail_rarity.get_children():
        child.queue_free()
    for i in range(current_item_data.Rarity):
        var star = TextureRect.new()
        star.custom_minimum_size = Vector2(20, 20)
        star.texture = load("res://assets/ui/icons/star_filled.png")
        detail_rarity.add_child(star)
    
    # 按钮显示逻辑
    use_btn.visible = current_item_data.Type in [1, 0] # ItemType.Consumable, Material
    give_btn.visible = current_item_data.Type == 4 # ItemType.Gift
    discard_btn.visible = count > 0 and not current_item_data.CanCarryOver
    
    detail_panel.visible = true
    detail_panel.global_position = btn.global_position + Vector2(130, 0)
    
    # 限制在屏幕内
    var panel_rect = detail_panel.get_rect()
    var screen_size = get_viewport_rect().size
    if detail_panel.global_position.x + panel_rect.size.x > screen_size.x:
        detail_panel.global_position = Vector2(screen_size.x - panel_rect.size.x - 10, detail_panel.global_position.y)
    if detail_panel.global_position.y + panel_rect.size.y > screen_size.y:
        detail_panel.global_position = Vector2(detail_panel.global_position.x, screen_size.y - panel_rect.size.y - 10)

func hide_detail():
    detail_panel.visible = false
    current_item_id = ""
    selected_item_button = null

func _on_use_pressed():
    if current_item_id == "": return
    var save = SaveManager.Instance.CurrentSave
    if not save or save.GetItemCount(current_item_id) <= 0: return
    
    # 使用物品逻辑
    var item_data = current_item_data
    if item_data.Type == 1: # ItemType.Consumable
        apply_item_effect(item_data)
        save.UseItem(current_item_id, 1)
        refresh_current_tab()
        update_currency()
        hide_detail()
        show_tooltip("使用了 %s" % item_data.Name, 1.5)

func _on_give_pressed():
    if current_item_id == "": return
    # 打开角色选择弹窗赠送礼物
    show_tooltip("请选择赠送对象", 1.5)
    # TODO: 实现角色选择对话框

func _on_discard_pressed():
    if current_item_id == "": return
    var save = SaveManager.Instance.CurrentSave
    if not save: return
    
    save.UseItem(current_item_id, 1)
    refresh_current_tab()
    update_currency()
    hide_detail()
    show_tooltip("丢弃了 1 个物品", 1.5)

func apply_item_effect(item_data):
    # 根据 UseEffect 和 UseParams 解析效果
    var save = SaveManager.Instance.CurrentSave
    var params = item_data.UseParams.split(",")
    match item_data.UseEffect:
        "heal_hp":
            var amount = params[0].to_int()
            # 治疗队伍
            for char_id in save.Party.keys():
                GrowthSystem.Instance.HealParty(amount)
        "heal_sp":
            var amount = params[0].to_int()
            # 恢复SP
        "exp":
            var amount = params[0].to_int()
            # 经验道具
            for char_id in save.Party.keys():
                GrowthSystem.Instance.GainExp(char_id, amount)
        "bond":
            var char_id = params[0]
            var amount = params[1].to_int()
            GrowthSystem.Instance.GainBondExp(char_id, amount, "item")

func _on_close_pressed():
    Game.Instance.ChangeState(Game.GameState.Map)
    hide_detail()

# _on_tab_changed 已在第 50 行定义，此处移除重复定义

func get_type_name(type: int) -> String:
    match type:
        0: return "材料" # ItemType.Material
        1: return "消耗品" # ItemType.Consumable
        2: return "装备" # ItemType.Equipment
        3: return "记忆" # ItemType.Memory
        4: return "礼物" # ItemType.Gift
        5: return "货币" # ItemType.Currency
        6: return "重要道具" # ItemType.Key
    return "未知"

func show_tooltip(text: String, duration: float = 2.0):
    tooltip_name.text = text
    tooltip.visible = true
    tooltip.global_position = get_global_mouse_position() + Vector2(20, 20)
    await get_tree().create_timer(duration).timeout
    tooltip.visible = false