#!/usr/bin/env python3
"""
AI 资产导入校验与整理脚本
用法: python3 import_assets.py [--check] [--atlas] [--source DIR]
"""

import argparse
import json
import os
import shutil
import sys
from pathlib import Path
from PIL import Image

# 路径配置
PROJECT_ROOT = Path(__file__).parent.parent
PROMPTS_DIR = PROJECT_ROOT / "prompts"
ASSETS_DIR = PROJECT_ROOT / "assets"
SPECS_FILE = PROJECT_ROOT / "data_tables" / "asset_specs.json"

# 资产规范
DEFAULT_SPECS = {
    "char_portrait": {"type": "texture", "ext": [".png"], "max_size": 10*1024*1024, "width": 1024, "height": 1536, "pow2": True},
    "char_spine": {"type": "spine", "ext": [".spine", ".json", ".skel"], "max_size": 50*1024*1024},
    "enemy_portrait": {"type": "texture", "ext": [".png"], "max_size": 5*1024*1024, "width": 1024, "height": 1024, "pow2": True},
    "enemy_spine": {"type": "spine", "ext": [".spine", ".json", ".skel"], "max_size": 50*1024*1024},
    "map_bg": {"type": "texture", "ext": [".png", ".jpg"], "max_size": 20*1024*1024, "width": 1920, "height": 1080, "pow2": False},
    "map_minimap": {"type": "texture", "ext": [".png"], "max_size": 2*1024*1024, "width": 256, "height": 256, "pow2": True},
    "vfx": {"type": "texture", "ext": [".png"], "max_size": 5*1024*1024, "pow2": True},
    "audio": {"type": "audio", "ext": [".ogg", ".wav"], "max_size": 10*1024*1024},
    "icon": {"type": "texture", "ext": [".png"], "max_size": 1*1024*1024, "width": 128, "height": 128, "pow2": True},
}

# 命名规范
NAMING_RULES = {
    "char_portrait": r"^(madoka|homura|mami|sayaka|kyoko|nagisa)_(base|goddess|devil|charlotte|mermaid|ophelia)_(base|broken|skill1|skill2|ult|bond)\.png$",
    "char_spine": r"^(madoka|homura|mami|sayaka|kyoko|nagisa)_(base|goddess|devil|charlotte|mermaid|ophelia)\.(spine|json|skel)$",
    "enemy_portrait": r"^(familiar_|witch_)[a-z_]+_(base|broken)\.png$",
    "enemy_spine": r"^(familiar_|witch_)[a-z_]+\.(spine|json|skel)$",
    "map_bg": r"^map_[a-z_]+\.png$",
    "map_minimap": r"^map_[a-z_]+_mini\.png$",
    "vfx": r"^vfx_[a-z_]+\.png$",
    "audio_voice": r"^(madoka|homura|mami|sayaka|kyoko|nagisa)_(atk|skill|ult|hurt|down|win|home|gift|bond)_[0-9]+\.ogg$",
    "audio_bgm": r"^bgm_[a-z_]+\.ogg$",
    "audio_sfx": r"^sfx_[a-z_]+\.ogg$",
    "icon": r"^icon_[a-z_]+\.png$",
}

def load_specs():
    if SPECS_FILE.exists():
        with open(SPECS_FILE, 'r', encoding='utf-8') as f:
            return json.load(f)
    return DEFAULT_SPECS

def validate_image(filepath, spec):
    """校验图片文件"""
    errors = []
    warnings = []
    metadata = {}
    
    try:
        with Image.open(filepath) as img:
            metadata['width'] = img.width
            metadata['height'] = img.height
            metadata['mode'] = img.mode
            metadata['format'] = img.format
            
            if spec.get('width') and img.width != spec['width']:
                warnings.append(f"宽度不符: {img.width} != {spec['width']}")
            if spec.get('height') and img.height != spec['height']:
                warnings.append(f"高度不符: {img.height} != {spec['height']}")
            if spec.get('pow2') and ((img.width & (img.width - 1)) != 0 or (img.height & (img.height - 1)) != 0):
                warnings.append(f"非 2 的幂尺寸: {img.width}x{img.height}")
                
    except Exception as e:
        errors.append(f"图片读取失败: {e}")
    
    return errors, warnings, metadata

def validate_audio(filepath, spec):
    """校验音频文件（简单检查）"""
    errors = []
    warnings = []
    metadata = {}
    
    # 这里可以用 mutagen 或 pydub 做更详细检查
    metadata['size'] = os.path.getsize(filepath)
    
    return errors, warnings, metadata

def validate_spine(filepath, spec):
    """校验 Spine 文件"""
    errors = []
    warnings = []
    metadata = {}
    
    if filepath.suffix == '.json':
        try:
            with open(filepath, 'r') as f:
                data = json.load(f)
                if 'skeleton' in data:
                    metadata['spine_version'] = data['skeleton'].get('spine', 'unknown')
                else:
                    warnings.append("JSON 不是标准 Spine 格式")
        except Exception as e:
            errors.append(f"Spine JSON 解析失败: {e}")
    
    metadata['size'] = os.path.getsize(filepath)
    return errors, warnings, metadata

def get_asset_category(filename):
    """根据文件名判断资产类别"""
    name = filename.lower()
    
    if name.startswith(('madoka_', 'homura_', 'mami_', 'sayaka_', 'kyoko_', 'nagisa_')):
        if name.endswith('.png'):
            return 'char_portrait'
        elif name.endswith(('.spine', '.json', '.skel')):
            return 'char_spine'
    elif name.startswith(('familiar_', 'witch_')):
        if name.endswith('.png'):
            return 'enemy_portrait'
        elif name.endswith(('.spine', '.json', '.skel')):
            return 'enemy_spine'
    elif name.startswith('map_') and name.endswith('_mini.png'):
        return 'map_minimap'
    elif name.startswith('map_') and name.endswith('.png'):
        return 'map_bg'
    elif name.startswith('vfx_') and name.endswith('.png'):
        return 'vfx'
    elif name.startswith(('madoka_', 'homura_', 'mami_', 'sayaka_', 'kyoko_', 'nagisa_')) and name.endswith('.ogg'):
        return 'audio_voice'
    elif name.startswith('bgm_') and name.endswith('.ogg'):
        return 'audio_bgm'
    elif name.startswith('sfx_') and name.endswith('.ogg'):
        return 'audio_sfx'
    elif name.startswith('icon_') and name.endswith('.png'):
        return 'icon'
    
    return 'unknown'

def validate_file(filepath, specs, check_only=False):
    """校验单个文件"""
    category = get_asset_category(filepath.name)
    spec = specs.get(category, DEFAULT_SPECS.get('char_portrait'))
    
    result = {
        'file': str(filepath),
        'category': category,
        'valid': True,
        'errors': [],
        'warnings': [],
        'metadata': {}
    }
    
    # 检查扩展名
    ext = filepath.suffix.lower()
    if ext not in spec.get('ext', []):
        result['errors'].append(f"扩展名不匹配: {ext}，允许: {spec.get('ext')}")
    
    # 检查文件大小
    size = filepath.stat().st_size
    if size > spec.get('max_size', 50*1024*1024):
        result['warnings'].append(f"文件过大: {size} bytes > {spec.get('max_size')} bytes")
    
    # 类型特定校验
    if spec['type'] == 'texture':
        errors, warnings, meta = validate_image(filepath, spec)
    elif spec['type'] == 'audio':
        errors, warnings, meta = validate_audio(filepath, spec)
    elif spec['type'] == 'spine':
        errors, warnings, meta = validate_spine(filepath, spec)
    else:
        errors, warnings, meta = [], [], {}
    
    result['errors'].extend(errors)
    result['warnings'].extend(warnings)
    result['metadata'].update(meta)
    result['valid'] = len(result['errors']) == 0
    
    return result

def organize_assets(source_dir, assets_dir, dry_run=False):
    """整理资产到标准目录结构"""
    target_dirs = {
        'char_portrait': 'characters/portraits',
        'char_spine': 'characters/spine',
        'enemy_portrait': 'enemies/portraits',
        'enemy_spine': 'enemies/spine',
        'map_bg': 'maps/backgrounds',
        'map_minimap': 'maps/minimaps',
        'vfx': 'vfx',
        'audio_voice': 'audio/voice',
        'audio_bgm': 'audio/bgm',
        'audio_sfx': 'audio/sfx',
        'icon': 'ui/icons',
    }
    
    moves = []
    for filepath in source_dir.rglob('*'):
        if not filepath.is_file():
            continue
        
        category = get_asset_category(filepath.name)
        if category == 'unknown':
            print(f"  跳过 (无法识别类别): {filepath.name}")
            continue
        
        target_subdir = target_dirs.get(category, 'misc')
        target_path = assets_dir / target_subdir / filepath.name
        
        if not dry_run:
            target_path.parent.mkdir(parents=True, exist_ok=True)
            if filepath != target_path:
                shutil.move(str(filepath), str(target_path))
                print(f"  移动: {filepath.name} -> {target_subdir}/")
        else:
            print(f"  [预演] 移动: {filepath.name} -> {target_subdir}/")
        
        moves.append((str(filepath), str(target_path)))
    
    return moves

def generate_atlas(assets_dir):
    """生成图集配置（供 Godot 使用）"""
    atlas_config = {
        "characters": {},
        "enemies": {},
        "ui": {}
    }
    
    # 角色立绘图集
    char_portrait_dir = assets_dir / "characters" / "portraits"
    if char_portrait_dir.exists():
        for char in ['madoka', 'homura', 'mami', 'sayaka', 'kyoko', 'nagisa']:
            char_files = list(char_portrait_dir.glob(f"{char}_*.png"))
            if char_files:
                atlas_config["characters"][char] = {
                    "base": f"characters/portraits/{char}_base_base.png",
                    "broken": f"characters/portraits/{char}_base_broken.png",
                    "skill1": f"characters/portraits/{char}_base_skill1.png",
                    "skill2": f"characters/portraits/{char}_base_skill2.png",
                    "ult": f"characters/portraits/{char}_base_ult.png",
                    "bond": f"characters/portraits/{char}_base_bond.png",
                }
    
    # UI 图标图集
    icon_dir = assets_dir / "ui" / "icons"
    if icon_dir.exists():
        icons = list(icon_dir.glob("icon_*.png"))
        for icon in icons:
            name = icon.stem.replace('icon_', '')
            atlas_config["ui"][name] = f"ui/icons/{icon.name}"
    
    atlas_path = assets_dir / "atlas_config.json"
    with open(atlas_path, 'w', encoding='utf-8') as f:
        json.dump(atlas_config, f, ensure_ascii=False, indent=2)
    
    print(f"图集配置已生成: {atlas_path}")
    return atlas_config

def main():
    parser = argparse.ArgumentParser(description='AI 资产导入校验与整理')
    parser.add_argument('--check', action='store_true', help='仅校验，不移动文件')
    parser.add_argument('--atlas', action='store_true', help='生成图集配置')
    parser.add_argument('--source', type=str, default=str(ASSETS_DIR / "raw"), help='源文件目录')
    parser.add_argument('--target', type=str, default=str(ASSETS_DIR), help='目标资产目录')
    parser.add_argument('--fix-names', action='store_true', help='尝试自动修正文件名')
    args = parser.parse_args()
    
    source_dir = Path(args.source)
    assets_dir = Path(args.target)
    
    if not source_dir.exists():
        print(f"源目录不存在: {source_dir}")
        print("请将 AI 生成的原始文件放入该目录，或使用 --source 指定")
        return 1
    
    specs = load_specs()
    
    print(f"=== 资产导入 {'校验' if args.check else '整理'} ===")
    print(f"源目录: {source_dir}")
    print(f"目标目录: {assets_dir}")
    print()
    
    # 收集所有文件
    all_files = list(source_dir.rglob('*'))
    files = [f for f in all_files if f.is_file()]
    print(f"发现文件: {len(files)} 个")
    
    # 校验
    results = []
    for filepath in files:
        result = validate_file(filepath, specs, check_only=args.check)
        results.append(result)
        
        status = "✓" if result['valid'] else "✗"
        print(f"  {status} {filepath.name} [{result['category']}]")
        for w in result['warnings']:
            print(f"    ⚠ {w}")
        for e in result['errors']:
            print(f"    ✗ {e}")
    
    # 统计
    valid_count = sum(1 for r in results if r['valid'])
    error_count = sum(1 for r in results if not r['valid'])
    print(f"\n校验结果: {valid_count} 通过, {error_count} 失败")
    
    # 整理（非校验模式）
    if not args.check and error_count == 0:
        print("\n整理资产...")
        organize_assets(source_dir, assets_dir)
        
        if args.atlas:
            print("\n生成图集配置...")
            generate_atlas(assets_dir)
    
    # 生成报告
    report = {
        "summary": {"total": len(results), "valid": valid_count, "errors": error_count},
        "details": results
    }
    
    report_path = assets_dir / "import_report.json"
    with open(report_path, 'w', encoding='utf-8') as f:
        json.dump(report, f, ensure_ascii=False, indent=2)
    print(f"\n报告已保存: {report_path}")
    
    return 0 if error_count == 0 else 1

if __name__ == "__main__":
    sys.exit(main())