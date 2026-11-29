#!/usr/bin/env python3
"""
生成 Android 签名密钥库
用法: python3 create_keystore.py [--debug] [--release] [--alias ALIAS] [--storepass PASS] [--keypass PASS]
"""

import argparse
import os
import subprocess
import sys
from pathlib import Path

def run_cmd(cmd):
    print(f"$ {' '.join(cmd)}")
    result = subprocess.run(cmd, capture_output=True, text=True)
    if result.stdout:
        print(result.stdout)
    if result.stderr:
        print(result.stderr, file=sys.stderr)
    return result

def create_keystore(path, alias, storepass, keypass, validity=10000, dname=None):
    """创建密钥库"""
    if not dname:
        dname = "CN=MadokaMagica, OU=Game, O=SoloDev, L=City, ST=State, C=CN"
    
    cmd = [
        "keytool", "-genkeypair", "-v",
        "-keystore", str(path),
        "-alias", alias,
        "-keyalg", "RSA", "-keysize", "2048",
        "-validity", str(validity),
        "-storepass", storepass,
        "-keypass", keypass,
        "-dname", dname
    ]
    
    result = run_cmd(cmd)
    return result.returncode == 0

def verify_keystore(path, storepass):
    """验证密钥库"""
    cmd = ["keytool", "-list", "-v", "-keystore", str(path), "-storepass", storepass]
    result = run_cmd(cmd)
    return result.returncode == 0

def main():
    parser = argparse.ArgumentParser(description='生成 Android 签名密钥库')
    parser.add_argument('--debug', action='store_true', help='生成调试密钥库')
    parser.add_argument('--release', action='store_true', help='生成发布密钥库')
    parser.add_argument('--alias', type=str, default='godot', help='密钥别名')
    parser.add_argument('--storepass', type=str, default='godot123', help='密钥库密码')
    parser.add_argument('--keypass', type=str, default='godot123', help='密钥密码')
    parser.add_argument('--output-dir', type=str, default='.', help='输出目录')
    
    args = parser.parse_args()
    
    if not args.debug and not args.release:
        args.debug = True
        args.release = True
    
    output_dir = Path(args.output_dir)
    output_dir.mkdir(parents=True, exist_ok=True)
    
    success = True
    
    if args.debug:
        debug_path = output_dir / "debug.keystore"
        print(f"\n=== 生成调试密钥库: {debug_path} ===")
        if not debug_path.exists():
            if create_keystore(debug_path, args.alias, args.storepass, args.keypass):
                print("调试密钥库生成成功")
                verify_keystore(debug_path, args.storepass)
            else:
                print("调试密钥库生成失败")
                success = False
        else:
            print("调试密钥库已存在，跳过生成")
            verify_keystore(debug_path, args.storepass)
    
    if args.release:
        release_path = output_dir / "release.keystore"
        print(f"\n=== 生成发布密钥库: {release_path} ===")
        if not release_path.exists():
            # 发布密钥建议使用不同的密码
            release_storepass = input("请输入发布密钥库密码 (留空使用默认): ").strip() or args.storepass
            release_keypass = input("请输入发布密钥密码 (留空使用默认): ").strip() or args.keypass
            
            if create_keystore(release_path, args.alias, release_storepass, release_keypass):
                print("发布密钥库生成成功")
                verify_keystore(release_path, release_storepass)
                print("\n⚠️  请妥善保管发布密钥库和密码！丢失将无法更新应用。")
            else:
                print("发布密钥库生成失败")
                success = False
        else:
            print("发布密钥库已存在，跳过生成")
    
    return 0 if success else 1

if __name__ == "__main__":
    sys.exit(main())