#!/usr/bin/env python3
"""
Godot Android APK 构建脚本
用法: python3 build_apk.py [--release] [--keystore PATH] [--output DIR]
"""

import argparse
import os
import shutil
import subprocess
import sys
from pathlib import Path

# 配置
PROJECT_ROOT = Path(__file__).parent.parent
GODOT_BIN = "godot"  # 或完整路径: /usr/local/bin/godot
EXPORT_PRESET = "Android"
KEYSTORE_DEBUG = PROJECT_ROOT / "debug.keystore"
KEYSTORE_RELEASE = PROJECT_ROOT / "release.keystore"

def run_cmd(cmd, cwd=None, env=None):
    """运行命令并返回结果"""
    print(f"$ {' '.join(cmd)}")
    result = subprocess.run(cmd, cwd=cwd or PROJECT_ROOT, env=env, capture_output=True, text=True)
    if result.stdout:
        print(result.stdout)
    if result.stderr:
        print(result.stderr, file=sys.stderr)
    return result

def ensure_godot():
    """检查 Godot 是否可用"""
    result = run_cmd([GODOT_BIN, "--version"])
    if result.returncode != 0:
        print("错误: 找不到 Godot，请确保 godot 在 PATH 中或设置 GODOT_BIN")
        return False
    print(f"Godot 版本: {result.stdout.strip()}")
    return True

def ensure_keystore(keystore_path, alias="godot", storepass="godot123", keypass="godot123"):
    """确保密钥库存在"""
    if keystore_path.exists():
        print(f"密钥库已存在: {keystore_path}")
        return True
    
    print(f"生成调试密钥库: {keystore_path}")
    cmd = [
        "keytool", "-genkeypair", "-v",
        "-keystore", str(keystore_path),
        "-alias", alias,
        "-keyalg", "RSA", "-keysize", "2048",
        "-validity", "10000",
        "-storepass", storepass,
        "-keypass", keypass,
        "-dname", "CN=MadokaMagica, OU=Game, O=SoloDev, L=City, ST=State, C=CN"
    ]
    result = run_cmd(cmd)
    return result.returncode == 0

def build_apk(release=False, keystore_path=None, output_dir=None):
    """构建 APK"""
    # 确定输出路径
    if output_dir:
        output_path = Path(output_dir)
    else:
        output_path = PROJECT_ROOT / "build"
    output_path.mkdir(parents=True, exist_ok=True)
    
    apk_name = "MadokaMagica"
    if release:
        apk_name += "-release"
    else:
        apk_name += "-debug"
    apk_name += ".apk"
    
    apk_path = output_path / apk_name
    
    # 确定密钥库
    if keystore_path:
        ks = Path(keystore_path)
    else:
        ks = KEYSTORE_RELEASE if release else KEYSTORE_DEBUG
    
    if release and not ks.exists():
        print("错误: 发布版需要发布密钥库，请使用 --keystore 指定")
        return False
    
    # 确保调试密钥库存在
    if not release:
        ensure_keystore(KEYSTORE_DEBUG)
    
    # 构建导出命令
    cmd = [
        GODOT_BIN,
        "--headless",
        "--export-release" if release else "--export-debug",
        EXPORT_PRESET,
        str(apk_path)
    ]
    
    # 设置环境变量（用于密钥库）
    env = os.environ.copy()
    if release:
        env["GODOT_ANDROID_KEYSTORE"] = str(ks)
        env["GODOT_ANDROID_KEYSTORE_PASS"] = "godot123"
        env["GODOT_ANDROID_KEY_ALIAS"] = "godot"
        env["GODOT_ANDROID_KEY_PASS"] = "godot123"
    else:
        env["GODOT_ANDROID_KEYSTORE"] = str(KEYSTORE_DEBUG)
        env["GODOT_ANDROID_KEYSTORE_PASS"] = "godot123"
        env["GODOT_ANDROID_KEY_ALIAS"] = "godot"
        env["GODOT_ANDROID_KEY_PASS"] = "godot123"
    
    print(f"=== {'发布版' if release else '调试版'}构建开始 ===")
    print(f"输出: {apk_path}")
    
    result = run_cmd(cmd, env=env)
    
    if result.returncode == 0 and apk_path.exists():
        print(f"\n=== 构建成功 ===")
        print(f"APK: {apk_path}")
        print(f"大小: {apk_path.stat().st_size / 1024 / 1024:.1f} MB")
        
        # 验证 APK
        verify_apk(apk_path)
        return True
    else:
        print(f"\n=== 构建失败 ===")
        return False

def verify_apk(apk_path):
    """验证 APK 签名和结构"""
    print("\n验证 APK...")
    
    # apksigner verify
    result = run_cmd(["apksigner", "verify", "--print-certs", str(apk_path)])
    if result.returncode == 0:
        print("签名验证通过")
    else:
        print("签名验证失败")
    
    # aapt dump badging (检查包名、权限等)
    result = run_cmd(["aapt", "dump", "badging", str(apk_path)])
    if result.returncode == 0:
        for line in result.stdout.split('\n'):
            if any(kw in line for kw in ['package:', 'application:', 'launchable-activity:', 'uses-permission:']):
                print(f"  {line.strip()}")

def create_export_preset():
    """创建导出预设配置 (export_presets.cfg)"""
    preset_file = PROJECT_ROOT / "export_presets.cfg"
    
    if preset_file.exists():
        print("导出预设已存在")
        return
    
    config = """[preset.0]

name="Android"
platform="Android"
runnable=true
dedicated_server=false
custom_features=""
export_filter="all_resources"
export_path=""

# Android 配置
android/sdk_path=""
android/debug_keystore="debug.keystore"
android/debug_keystore_pass="godot123"
android/debug_key_alias="godot"
android/debug_key_pass="godot123"
android/release_keystore="release.keystore"
android/release_keystore_pass="godot123"
android/release_key_alias="godot"
android/release_key_pass="godot123"
android/package="com.madoka.solo"
android/min_sdk=21
android/target_sdk=36
android/max_sdk=0
android/version_code=1
android/version_name="1.0.0"
android/archs=["arm64-v8a", "armeabi-v7a"]
android/use_embedded_keystore=false
android/keystore_alias=""
android/keystore_pass=""
android/key_pass=""
android/permission_internet=false
android/permission_access_network_state=true
android/permission_access_wifi_state=false
android/permission_vibrate=false
android/permission_wake_lock=false
android/permission_write_external_storage=false
android/permission_read_external_storage=false
android/permission_foreground_service=false
android/permission_post_notifications=false
android/features=""
android/opengles3=true
android/opengles2=false
android/supported_orientations="portrait"
android/screen_orientation="portrait"
android/icon_foreground="res://assets/icons/icon_foreground.png"
android/icon_background="res://assets/icons/icon_background.png"
android/icon_monochrome="res://assets/icons/icon_monochrome.png"
android/adaptive_icon=true
android/ndk_version="25.1.8937393"
android/cmake_version="3.22.1"
android/gradle_version="8.1"
android/build_tools_version="34.0.0"
android/use_custom_build=false
android/custom_gradle_build=""
android/custom_gradle_release=""
android/export_format="apk"
android/bundle_enabled=false
android/bundle_artifact_name="bundle.aab"
"""
    
    with open(preset_file, 'w') as f:
        f.write(config)
    
    print(f"已创建导出预设: {preset_file}")

def main():
    parser = argparse.ArgumentParser(description='Godot Android APK 构建')
    parser.add_argument('--release', action='store_true', help='构建发布版')
    parser.add_argument('--debug', action='store_true', help='构建调试版 (默认)')
    parser.add_argument('--keystore', type=str, help='发布密钥库路径')
    parser.add_argument('--output', type=str, help='输出目录')
    parser.add_argument('--init', action='store_true', help='初始化导出预设和密钥库')
    parser.add_argument('--verify', type=str, help='验证现有 APK')
    args = parser.parse_args()
    
    if args.init:
        print("=== 初始化构建环境 ===")
        create_export_preset()
        ensure_keystore(KEYSTORE_DEBUG)
        print("完成! 请编辑 export_presets.cfg 填入 Android SDK 路径")
        return 0
    
    if args.verify:
        verify_apk(Path(args.verify))
        return 0
    
    if not ensure_godot():
        return 1
    
    release = args.release
    success = build_apk(release=release, keystore_path=args.keystore, output_dir=args.output)
    
    return 0 if success else 1

if __name__ == "__main__":
    sys.exit(main())