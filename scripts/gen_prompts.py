#!/usr/bin/env python3
"""
AI 资产提示词生成脚本
从 CSV 数据表生成角色/敌人/地图的 AI 生成提示词
用法: python3 gen_prompts.py
"""

import csv
import json
import os
from pathlib import Path

# 路径配置
DATA_DIR = Path(__file__).parent.parent / "data_tables"
PROMPTS_DIR = Path(__file__).parent.parent / "prompts"
ASSETS_DIR = Path(__file__).parent.parent / "assets"

PROMPTS_DIR.mkdir(parents=True, exist_ok=True)
ASSETS_DIR.mkdir(parents=True, exist_ok=True)

def read_csv(filepath):
    """读取 CSV 文件"""
    with open(filepath, 'r', encoding='utf-8') as f:
        reader = csv.DictReader(f)
        return list(reader)

def build_base_desc(row):
    """构建基础外观描述"""
    return (f"{row['name']}, {row['age']} years old, {row['height']}cm, {row['body_type']}, "
            f"{row['hair_desc']}, {row['eye_desc']}, {row['outfit_desc']}, "
            f"magical girl, {row['element']} element, {row['weapon_desc']}, "
            f"{row['personality']}, {row['origin_series']}")

def generate_character_prompts(row):
    """生成角色提示词"""
    base_desc = build_base_desc(row)
    char_id = row['id']
    prompts = {}
    
    # 立绘系列
    prompts["portrait_base"] = f"{base_desc}, masterpiece, best quality, anime key visual, detailed face, beautiful eyes, {row['outfit_desc']}, standing pose, white background, high resolution"
    prompts["portrait_broken"] = f"{base_desc}, battle damaged, torn clothes, dirt, scratches, determined expression, fighting spirit, white background"
    
    skill_names = row['skills'].split('|')
    skill1 = skill_names[0] if len(skill_names) > 0 else "skill"
    skill2 = skill_names[1] if len(skill_names) > 1 else "skill"
    
    prompts["portrait_skill1"] = f"{base_desc}, using {skill1}, magical effect, dynamic pose, glowing {row['element_color']}, white background"
    prompts["portrait_skill2"] = f"{base_desc}, using {skill2}, magical effect, dynamic pose, glowing {row['element_color']}, white background"
    prompts["portrait_ult"] = f"{base_desc}, ultimate skill activation, overwhelming magical power, {row['element_color']} aura, dramatic lighting, white background"
    prompts["portrait_bond"] = f"{base_desc}, casual clothes, gentle smile, warm lighting, slice of life atmosphere, white background"
    
    # Spine 参考图
    prompts["spine_ref_front"] = f"{base_desc}, character design sheet, front view, T-pose, flat colors, separate layers for head/body/arms/legs, white background"
    prompts["spine_ref_side"] = f"{base_desc}, character design sheet, side view, T-pose, flat colors, white background"
    prompts["spine_ref_back"] = f"{base_desc}, character design sheet, back view, T-pose, flat colors, white background"
    
    # Live2D 图层分离
    prompts["live2d_layers"] = f"{base_desc}, Live2D ready layer separation: head, face parts (eyes, eyebrows, mouth), hair front/back, body, arms, legs, outfit parts, transparent background"
    
    # 语音台词
    battle_quotes = row['battle_quotes'].split('|')
    home_quotes = row['home_quotes'].split('|')
    
    voice_lines = f"""# {row['name']} 语音台词
# 音色: {row['voice_id']}
# 语速: {row['voice_speed']}, 音调: {row['voice_pitch']}

## 战斗通用
atk_1: {battle_quotes[0] if len(battle_quotes) > 0 else '...'}
atk_2: {battle_quotes[1] if len(battle_quotes) > 1 else '...'}
skill: {row['skill_quote']}
ult: {row['ult_quote']}
hurt: {row['hurt_quote']}
down: {row['down_quote']}
win: {row['win_quote']}

## 日常/羁绊
home_1: {home_quotes[0] if len(home_quotes) > 0 else '...'}
home_2: {home_quotes[1] if len(home_quotes) > 1 else '...'}
home_3: {home_quotes[2] if len(home_quotes) > 2 else '...'}
gift_like: {row['gift_like_quote']}
gift_dislike: {row['gift_dislike_quote']}
bond_max: {row['bond_max_quote']}

## 剧情专用（按章节生成）
"""
    prompts["voice_lines"] = voice_lines
    
    return {
        "id": f"char_{char_id}",
        "type": "character",
        "character_id": char_id,
        "character_name": row['name'],
        "version": 1,
        "prompts": prompts,
        "created_at": "2024-01-01T00:00:00Z"
    }

def generate_enemy_prompts(row):
    """生成敌人提示词"""
    base_desc = (f"{row['name']}, {row['type']}, {row['size']}, {row['body_desc']}, "
                 f"{row['element']} element, {row['weapon_desc']}, "
                 f"witch familiar / magical beast, dark fantasy, grotesque, {row['origin_series']}")
    
    enemy_id = row['id']
    prompts = {
        "portrait_base": f"{base_desc}, bestiary illustration, white background, detailed texture",
        "portrait_broken": f"{base_desc}, defeated, crumbling, magical energy leaking, white background",
        "spine_ref_front": f"{base_desc}, front view, T-pose, separate parts for animation, white background",
        "spine_ref_side": f"{base_desc}, side view, T-pose, white background"
    }
    
    return {
        "id": f"enemy_{enemy_id}",
        "type": "enemy",
        "character_id": enemy_id,
        "character_name": row['name'],
        "version": 1,
        "prompts": prompts,
        "created_at": "2024-01-01T00:00:00Z"
    }

def generate_map_prompts(row):
    """生成地图提示词"""
    base_desc = (f"{row['display_name']}, {row['description']}, "
                 f"Mitakihara city, magical girl anime background, detailed architecture, atmospheric lighting")
    
    map_id = row['id']
    prompts = {
        "bg_main": f"{base_desc}, game background, 16:9, high resolution, suitable for 2D game",
        "bg_node": f"{base_desc}, zoomed in area, node location marker, clean composition",
        "minimap": f"{row['display_name']}, minimap icon, top-down view, simplified, symbolic, transparent background"
    }
    
    return {
        "id": f"map_{map_id}",
        "type": "map",
        "character_id": map_id,
        "character_name": row['display_name'],
        "version": 1,
        "prompts": prompts,
        "created_at": "2024-01-01T00:00:00Z"
    }

def main():
    print("=== 生成 AI 资产提示词 ===")
    
    all_prompts = {}
    
    # 角色
    print("读取角色数据...")
    characters = read_csv(DATA_DIR / "characters.csv")
    for row in characters:
        prompt = generate_character_prompts(row)
        all_prompts[prompt['id']] = prompt
        print(f"  生成: {prompt['id']} ({len(prompt['prompts'])} 个提示词)")
    
    # 敌人
    print("读取敌人数据...")
    enemies = read_csv(DATA_DIR / "enemies.csv")
    for row in enemies:
        prompt = generate_enemy_prompts(row)
        all_prompts[prompt['id']] = prompt
        print(f"  生成: {prompt['id']} ({len(prompt['prompts'])} 个提示词)")
    
    # 地图
    print("读取地图数据...")
    maps = read_csv(DATA_DIR / "maps.csv")
    for row in maps:
        prompt = generate_map_prompts(row)
        all_prompts[prompt['id']] = prompt
        print(f"  生成: {prompt['id']} ({len(prompt['prompts'])} 个提示词)")
    
    # 保存单个文件
    print("\n保存提示词文件...")
    for pid, prompt in all_prompts.items():
        filepath = PROMPTS_DIR / f"{pid}.json"
        with open(filepath, 'w', encoding='utf-8') as f:
            json.dump(prompt, f, ensure_ascii=False, indent=2)
    
    # 生成汇总 README
    readme = ["# AI 生成提示词库", "", f"生成时间: 2024-01-01", f"总计: {len(all_prompts)} 组", ""]
    
    for pid, prompt in sorted(all_prompts.items()):
        readme.append(f"## {pid} ({prompt['type']})")
        readme.append(f"- 角色/对象: {prompt['character_name']}")
        readme.append(f"- 提示词数: {len(prompt['prompts'])}")
        for pk in sorted(prompt['prompts'].keys()):
            readme.append(f"  - `{pk}`")
        readme.append("")
    
    with open(PROMPTS_DIR / "README.md", 'w', encoding='utf-8') as f:
        f.write('\n'.join(readme))
    
    print(f"\n完成! 共生成 {len(all_prompts)} 组提示词")
    print(f"输出目录: {PROMPTS_DIR}")
    print(f"汇总文件: {PROMPTS_DIR / 'README.md'}")

if __name__ == "__main__":
    main()