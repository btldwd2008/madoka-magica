#!/usr/bin/env python3
"""
语音批量生成脚本
支持 Edge-TTS (免费, 在线) 和 CosyVoice (本地, 需部署)
用法: python3 gen_voice.py --engine edge --input prompts/char_madoka.json --output assets/audio/voice/
"""

import argparse
import asyncio
import json
import os
import re
import sys
from pathlib import Path

try:
    import edge_tts
    EDGE_TTS_AVAILABLE = True
except ImportError:
    EDGE_TTS_AVAILABLE = False
    print("提示: 未安装 edge-tts，请运行: pip install edge-tts")

try:
    import requests
    REQUESTS_AVAILABLE = True
except ImportError:
    REQUESTS_AVAILABLE = False

# 默认配置
DEFAULT_VOICE_MAP = {
    "zh-CN-XiaoxiaoNeural": "zh-CN-XiaoxiaoNeural",  # 温柔女声 - 小圆、渚
    "zh-CN-YunjianNeural": "zh-CN-YunjianNeural",    # 成熟男声 - 焰(用女声代替)
    "zh-CN-XiaoyiNeural": "zh-CN-XiaoyiNeural",      # 知性女声 - 麻美
    "zh-CN-YunyangNeural": "zh-CN-YunyangNeural",    # 阳光男声 - 沙耶香(用女声代替)
    "zh-CN-YunxiNeural": "zh-CN-YunxiNeural",        # 磁性男声 - 杏子(用女声代替)
    "zh-CN-YunxiaNeural": "zh-CN-YunxiaNeural",      # 甜美女声 - 丘比
}

# 角色默认音色映射
CHARACTER_VOICES = {
    "madoka": "zh-CN-XiaoxiaoNeural",
    "homura": "zh-CN-YunjianNeural",
    "mami": "zh-CN-XiaoyiNeural",
    "sayaka": "zh-CN-YunyangNeural",
    "kyoko": "zh-CN-YunxiNeural",
    "nagisa": "zh-CN-XiaoxiaoNeural",
    "kyubey": "zh-CN-YunxiaNeural",
}

def parse_voice_lines(text):
    """解析语音台词文本"""
    lines = {}
    current_section = ""
    
    for line in text.split('\n'):
        line = line.strip()
        if not line or line.startswith('#'):
            continue
        
        if line.startswith('##'):
            current_section = line[2:].strip()
            continue
        
        if ':' in line:
            key, value = line.split(':', 1)
            key = key.strip()
            value = value.strip()
            if key and value:
                lines[key] = value
    
    return lines

async def generate_edge_tts(text, voice, output_path, rate="+0%", pitch="+0Hz", volume="+0%"):
    """使用 Edge-TTS 生成语音"""
    communicate = edge_tts.Communicate(text, voice, rate=rate, pitch=pitch, volume=volume)
    await communicate.save(output_path)

def generate_cosyvoice(text, voice, output_path, api_url="http://localhost:5000"):
    """使用 CosyVoice API 生成语音"""
    if not REQUESTS_AVAILABLE:
        raise RuntimeError("需要安装 requests: pip install requests")
    
    payload = {
        "text": text,
        "voice": voice,
        "stream": False
    }
    
    response = requests.post(f"{api_url}/tts", json=payload, timeout=60)
    response.raise_for_status()
    
    with open(output_path, 'wb') as f:
        f.write(response.content)

def sanitize_filename(name):
    """清理文件名"""
    return re.sub(r'[<>:"/\\|?*]', '_', name)

def main():
    parser = argparse.ArgumentParser(description='批量生成语音文件')
    parser.add_argument('--engine', choices=['edge', 'cosyvoice'], default='edge', help='TTS 引擎')
    parser.add_argument('--input', type=str, required=True, help='输入提示词文件或目录')
    parser.add_argument('--output', type=str, default='assets/audio/voice', help='输出目录')
    parser.add_argument('--voice', type=str, help='指定音色 (覆盖提示词中的设置)')
    parser.add_argument('--rate', type=str, default='+0%', help='语速 (Edge-TTS)')
    parser.add_argument('--pitch', type=str, default='+0Hz', help='音调 (Edge-TTS)')
    parser.add_argument('--volume', type=str, default='+0%', help='音量 (Edge-TTS)')
    parser.add_argument('--cosyvoice-url', type=str, default='http://localhost:5000', help='CosyVoice API 地址')
    parser.add_argument('--dry-run', action='store_true', help='预演模式，不实际生成')
    args = parser.parse_args()
    
    input_path = Path(args.input)
    output_dir = Path(args.output)
    output_dir.mkdir(parents=True, exist_ok=True)
    
    if args.engine == 'edge' and not EDGE_TTS_AVAILABLE:
        print("错误: 未安装 edge-tts，请运行: pip install edge-tts")
        return 1
    
    # 收集输入文件
    input_files = []
    if input_path.is_file():
        input_files.append(input_path)
    elif input_path.is_dir():
        input_files.extend(input_path.glob("*.json"))
    else:
        print(f"错误: 输入路径不存在: {input_path}")
        return 1
    
    total_generated = 0
    total_failed = 0
    
    for json_file in input_files:
        print(f"\n处理: {json_file.name}")
        
        with open(json_file, 'r', encoding='utf-8') as f:
            data = json.load(f)
        
        # 获取角色 ID 和音色
        char_id = data.get('character_id', '')
        voice_id = args.voice or data.get('prompts', {}).get('voice_lines', '').split('音色: ')[-1].split('\n')[0].strip()
        
        if not voice_id or voice_id == 'voice_lines':
            voice_id = CHARACTER_VOICES.get(char_id, "zh-CN-XiaoxiaoNeural")
        
        print(f"  角色: {char_id}, 音色: {voice_id}")
        
        # 解析台词
        voice_lines_text = data.get('prompts', {}).get('voice_lines', '')
        lines = parse_voice_lines(voice_lines_text)
        
        print(f"  台词数: {len(lines)}")
        
        for key, text in lines.items():
            # 生成文件名
            safe_key = sanitize_filename(key)
            safe_char = sanitize_filename(char_id)
            filename = f"{safe_char}_{safe_key}.ogg"
            output_path = output_dir / filename
            
            if args.dry_run:
                print(f"    [预演] {filename}: {text[:50]}...")
                continue
            
            try:
                if args.engine == 'edge':
                    asyncio.run(generate_edge_tts(text, voice_id, str(output_path), args.rate, args.pitch, args.volume))
                else:
                    generate_cosyvoice(text, voice_id, str(output_path), args.cosyvoice_url)
                
                print(f"    ✓ {filename}")
                total_generated += 1
                
            except Exception as e:
                print(f"    ✗ {filename}: {e}")
                total_failed += 1
    
    print(f"\n=== 完成 ===")
    print(f"成功: {total_generated}")
    print(f"失败: {total_failed}")
    print(f"输出目录: {output_dir}")
    
    return 0 if total_failed == 0 else 1

if __name__ == "__main__":
    sys.exit(main())