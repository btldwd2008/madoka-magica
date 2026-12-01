#!/usr/bin/env godot
# Main.gd - 游戏主入口场景脚本

extends Node

# 自动加载单例引用
@onready var Game = get_node("/root/Game")
@onready var Config = get_node("/root/Config")
@onready var EventBus = get_node("/root/EventBus")
@onready var AudioManager = get_node("/root/AudioManager")
@onready var SaveManager = get_node("/root/SaveManager")
@onready var LLMManager = get_node("/root/LLMManager")
@onready var AssetManager = get_node("/root/AssetManager")
@onready var GameData = get_node("/root/GameData")
@onready var BattleSystem = get_node("/root/BattleSystem")
@onready var MapSystem = get_node("/root/MapSystem")
@onready var StorySystem = get_node("/root/StorySystem")
@onready var GrowthSystem = get_node("/root/GrowthSystem")
@onready var GachaSystem = get_node("/root/GachaSystem")

# 场景实例引用
@onready var main_menu = %MainMenu
@onready var map_scene = %MapScene
@onready var battle_scene = %BattleScene
@onready var story_scene = %StoryScene
@onready var party_scene = %PartyScene
@onready var gacha_scene = %GachaScene
@onready var bag_scene = %BagScene
@onready var album_scene = %AlbumScene
@onready var settings_scene = %SettingsScene
@onready var ngplus_confirm = %NewGamePlusConfirm

func _ready():
	print("=== Madoka Magica Solo - 初始化开始 ===")
	
	# 隐藏所有场景
	_hide_all_scenes()
	
	# 初始化核心系统
	Config.Load()
	AudioManager.Initialize()
	AssetManager.Initialize()
	GachaSystem.Initialize()
	
	# 异步初始化数据和存档
	await initialize_async()
	
	# 进入主菜单
	Game.ChangeState(Game.GameState.MainMenu)
	
	print("=== Madoka Magica Solo - 初始化完成 ===")

func initialize_async():
	# 加载游戏数据
	await GameData.LoadAllAsync()
	
	# 初始化存档管理器
	await SaveManager.InitializeAsync()
	
	# 初始化 LLM
	await LLMManager.InitializeAsync()
	
	# 检查是否有存档，决定进入主菜单还是继续游戏
	var save = SaveManager.CurrentSave
	if save and save.Characters.size() > 0:
		print("发现现有存档")
	else:
		print("新游戏，创建初始存档")
		SaveManager.NewGame(false)
		await SaveManager.SaveSlotAsync(0)

func _on_game_state_changed(new_state: int):
	# 处理游戏状态变更
	_hide_all_scenes()
	
	match new_state:
		Game.GameState.MainMenu:
			main_menu.visible = true
			if main_menu.get_script():
				main_menu.call("_on_game_state_changed", new_state)
		
		Game.GameState.Map:
			map_scene.visible = true
			if map_scene.get_script():
				map_scene.call("_on_game_state_changed", new_state)
		
		Game.GameState.Battle:
			battle_scene.visible = true
			if battle_scene.get_script():
				battle_scene.call("_on_game_state_changed", new_state)
		
		Game.GameState.Story:
			story_scene.visible = true
			if story_scene.get_script():
				story_scene.call("_on_game_state_changed", new_state)
		
		Game.GameState.Party:
			party_scene.visible = true
			if party_scene.get_script():
				party_scene.call("_on_game_state_changed", new_state)
		
		Game.GameState.Gacha:
			gacha_scene.visible = true
			if gacha_scene.get_script():
				gacha_scene.call("_on_game_state_changed", new_state)
		
		Game.GameState.Bag:
			bag_scene.visible = true
			if bag_scene.get_script():
				bag_scene.call("_on_game_state_changed", new_state)
		
		Game.GameState.Album:
			album_scene.visible = true
			if album_scene.get_script():
				album_scene.call("_on_game_state_changed", new_state)
		
		Game.GameState.Settings:
			settings_scene.visible = true
			if settings_scene.get_script():
				settings_scene.call("_on_game_state_changed", new_state)

func _hide_all_scenes():
	main_menu.visible = false
	map_scene.visible = false
	battle_scene.visible = false
	story_scene.visible = false
	party_scene.visible = false
	gacha_scene.visible = false
	bag_scene.visible = false
	album_scene.visible = false
	settings_scene.visible = false
	ngplus_confirm.visible = false

func _notification(what):
	if what == 1020: # MainLoop.NOTIFICATION_WM_QUIT_REQUEST
		# 退出前保存
		if SaveManager.CurrentSave:
			await SaveManager.SaveSlotAsync(0)
		await SaveManager.SaveGlobalAsync()
		get_tree().quit()