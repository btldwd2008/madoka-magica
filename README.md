# Madoka Magica Solo - Godot 4 单机重制版

基于《魔法少女小圆》IP 的离线 2D 卡牌战斗 RPG，使用 Godot 4.3 (C#/.NET 8) 开发。

## 项目结构

```
MadokaMagica/
├── src/
│   ├── Core/                 # 核心单例系统
│   │   ├── Game.cs           # 游戏状态机
│   │   ├── Config.cs         # 配置管理
│   │   ├── EventBus.cs       # 全局事件总线
│   │   ├── AudioManager.cs   # 音频管理 (BGM/SE/Voice)
│   │   ├── SaveManager.cs    # 存档系统 (JSON + AES-GCM)
│   │   ├── LLMManager.cs     # LLM 对话管理 (Ollama/OpenAI)
│   │   └── AssetManager.cs   # AI 资产管线
│   ├── Data/
│   │   └── GameData.cs       # 游戏数据中心 (CSV/JSON 加载)
│   ├── Battle/
│   │   ├── BattleSystem.cs   # 卡牌战斗核心
│   │   └── BattleScene.gd    # 战斗场景 UI
│   ├── Map/
│   │   ├── MapSystem.cs      # 节点式地图系统
│   │   └── MapScene.gd       # 地图场景
│   ├── Story/
│   │   ├── StorySystem.cs    # 剧情/对话系统 (Ink-like + LLM)
│   │   └── StoryScene.gd     # 剧情场景
│   ├── Growth/
│   │   └── GrowthSystem.cs   # 养成系统 (等级/技能/突破/羁绊)
│   ├── Gacha/
│   │   └── GachaSystem.cs    # 抽卡系统 (保底/UP/十连)
│   └── Main.gd               # 主入口
├── scenes/                   # Godot 场景文件
├── data_tables/              # CSV/JSON 数据表
├── prompts/                  # AI 生成提示词
├── assets/                   # 游戏资源 (需自行生成/导入)
├── scripts/                  # 构建/资产管线脚本
└── project.godot             # Godot 项目配置
```

## 核心系统

### 1. 战斗系统 (BattleSystem.cs)
- 回合制卡牌战斗，SP/能量双资源
- 属性克制 (光/暗/火/水/风/圣/咒)
- 技能/奥义/普攻/防御四种行动
- Spine 骨骼动画驱动
- 自动战斗 AI

### 2. 地图系统 (MapSystem.cs)
- 节点式地图 (见泷原市、魔女结界等)
- 随机遇敌 (加权概率)
- 事件/商店/休息/剧情节点
- 行动力 (AP) 限制探索

### 3. 剧情系统 (StorySystem.cs)
- Ink-like JSON 格式剧本
- 打字机效果、分支选择
- **LLM 自由对话模式**：玩家自由输入，角色动态回应
- 表情/动作标记解析
- 剧情标记/好感度变量系统

### 4. 养成系统 (GrowthSystem.cs)
- 经验/等级 (三种成长曲线)
- 技能升级 (消耗材料/金币)
- 突破/觉醒 (6 阶，解锁新形态)
- 羁绊/好感度 (10 级，奖励语音/立绘/记忆槽)
- 记忆装备系统 (属性加成)

### 5. 抽卡系统 (GachaSystem.cs)
- 多卡池 (常驻/UP/活动)
- 硬保底 (90 抽) + 软保底 (75 抽递增)
- 十连保底 (至少 1 个 4 星)
- 重复角色转化碎片/羁绊经验
- 历史记录/概率公示

### 6. LLM 对话 (LLMManager.cs)
- 支持 Ollama 本地部署 (qwen2.5:7b 等)
- 支持 OpenAI 兼容 API
- 流式输出、角色人设注入
- 对话历史记忆 (每角色 20 轮)
- 上下文构建 (剧情进度/队伍/好感度/标记)

### 7. AI 资产管线 (AssetManager.cs)
- 从数据表自动生成提示词
- 立绘/Spine/Live2D/语音/场景全覆盖
- 导入校验 (命名/尺寸/格式)
- 自动图集生成

## 数据表 (data_tables/)

| 文件 | 说明 | 行数估计 |
|------|------|----------|
| characters.csv | 6 位主角基础数据 | 6 |
| character_forms.csv | 角色形态 (含神/魔形态) | 10 |
| skills.csv | 技能/奥义/被动 | 35 |
| enemies.csv | 使魔/魔女/精英 | 14 |
| enemy_groups.csv | 编组配置 | 9 |
| maps.csv | 9 张地图 | 9 |
| map_nodes.csv | 90+ 个节点 | 90 |
| map_encounters.csv | 遇敌表 | 60 |
| items.csv | 物品/材料/礼物/记忆 | 50 |
| gacha_pools.csv | 7 个卡池 | 7 |
| story/prologue.json | 序章剧本 | - |

## 资产生成流程

```bash
# 1. 生成 AI 提示词
cd scripts && python3 gen_prompts.py

# 2. 使用 AI 工具 (Midjourney/Stable Diffusion/ComfyUI) 生成图片
# 3. 将生成的文件放入 assets/raw/
# 4. 校验并整理
python3 import_assets.py --source assets/raw --target assets

# 5. 生成语音 (需安装 edge-tts)
python3 gen_voice.py --engine edge --input prompts/ --output assets/audio/voice/

# 6. 构建 APK
python3 build_apk.py --release --keystore release.keystore
```

## 运行要求

- Godot 4.3 (.NET 版本)
- .NET SDK 8.0
- Android SDK (API 36, NDK r25+)
- 可选: Ollama (本地 LLM)

## 导出配置

- 包名: `com.madoka.solo`
- 最低 SDK: 21
- 目标 SDK: 36 (Android 16)
- 架构: arm64-v8a, armeabi-v7a
- 方向: 竖屏
- 图形: OpenGL ES 3.0

## 🚀 GitHub Actions 自动构建 APK (推荐)

**无需本地环境**，推送代码自动产出 APK：

```bash
# 1. 推送到 GitHub
git init
git add .
git commit -m "Initial commit"
git branch -M main
git remote add origin https://github.com/你的用户名/你的仓库.git
git push -u origin main
```

2. 进 GitHub 仓库 → **Actions** → 等待构建完成 (5-8 分钟)
3. 点击成功的 workflow → **Artifacts** 下载 `MadokaMagica-release-apk.zip`
4. 解压得到 `MadokaMagica-release.apk`，发手机安装

### 正式签名 (上架应用商店需配置)
在 GitHub 仓库 **Settings → Secrets and variables → Actions** 添加：
- `KEYSTORE_BASE64` = `base64 -w0 release.keystore`
- `KEYSTORE_PASSWORD` = 密钥库密码
- `KEY_ALIAS` = 密钥别名
- `KEY_PASSWORD` = 密钥密码

生成密钥库：
```bash
python3 scripts/create_release_keystore.py
```

## 本地开发构建
```bash
# 编译 C#
COMPlus_GCHeapHardLimit=536870912 dotnet build -c Release

# 导出 APK (需本地 Godot + Android SDK)
godot --headless --export-release "Android" build/MadokaMagica-release.apk
```

## 许可证

原作为 Magia Record / Magia Exedra (Aniplex/f4samurai)
本项目为非商业单机重制版，**不包含任何原版资源**，所有美术/音频/文本需自行生成或替换。

## 开发路线图

- [x] 核心系统框架
- [x] 数据表定义
- [x] 战斗/地图/剧情/养成/抽卡系统
- [x] LLM 自由对话集成
- [x] AI 资产管线脚本
- [ ] UI 场景完善 (Party/Gacha/Bag/Settings)
- [ ] Spine 动画集成测试
- [ ] 首个可玩 Demo (序章+1张地图)
- [ ] 热更包生成
- [ ] 发布版构建与测试