#!/usr/bin/env python3
"""
生成 Android 发布版密钥库
运行: python3 scripts/create_release_keystore.py
"""
import subprocess
import os
import getpass

def main():
    print("=" * 50)
    print("Android 发布密钥库生成器")
    print("=" * 50)
    
    # 获取用户输入
    alias = input("密钥别名 [release_key]: ").strip() or "release_key"
    store_pass = getpass.getpass("密钥库密码 (不显示): ").strip()
    if not store_pass:
        print("❌ 密码不能为空")
        return
    key_pass = getpass.getpass("密钥密码 (可留空，默认同密钥库): ").strip() or store_pass
    
    # 证书信息
    print("\n证书信息 (可留空使用默认):")
    dname_parts = {
        "CN": input("  CN (姓名/组织) [Madoka Magica]: ").strip() or "Madoka Magica",
        "OU": input("  OU (组织单位) [Game]: ").strip() or "Game",
        "O": input("  O (组织) [SoloDev]: ").strip() or "SoloDev",
        "L": input("  L (城市) []: ").strip() or "Unknown",
        "ST": input("  ST (省/州) []: ").strip() or "Unknown",
        "C": input("  C (国家代码) [CN]: ").strip() or "CN",
    }
    dname = ", ".join(f"{k}={v}" for k, v in dname_parts.items())
    
    validity = input("有效期 (年) [25]: ").strip() or "25"
    keysize = input("密钥长度 (2048/3072/4096) [2048]: ").strip() or "2048"
    
    keystore_path = "release.keystore"
    
    # 检查是否已存在
    if os.path.exists(keystore_path):
        overwrite = input(f"\n{keystore_path} 已存在，覆盖? (y/N): ").strip().lower()
        if overwrite != 'y':
            print("取消")
            return
    
    # 构建 keytool 命令
    cmd = [
        "keytool", "-genkeypair",
        "-alias", alias,
        "-keystore", keystore_path,
        "-storepass", store_pass,
        "-keypass", key_pass,
        "-dname", dname,
        "-validity", str(int(validity) * 365),
        "-keysize", keysize,
        "-keyalg", "RSA",
        "-sigalg", "SHA256withRSA",
        "-storetype", "PKCS12",
    ]
    
    print(f"\n正在生成 {keystore_path} ...")
    try:
        result = subprocess.run(cmd, check=True, capture_output=True, text=True)
        print("✅ 密钥库生成成功!")
    except subprocess.CalledProcessError as e:
        print(f"❌ 生成失败: {e.stderr}")
        return
    except FileNotFoundError:
        print("❌ 未找到 keytool，请安装 JDK 并配置 PATH")
        return
    
    # 验证
    print("\n验证密钥库:")
    verify_cmd = ["keytool", "-list", "-v", "-keystore", keystore_path, "-storepass", store_pass]
    subprocess.run(verify_cmd)
    
    # 输出 Base64 (用于 GitHub Secrets)
    import base64
    with open(keystore_path, "rb") as f:
        b64 = base64.b64encode(f.read()).decode()
    
    print("\n" + "=" * 50)
    print("📋 复制以下内容到 GitHub Secrets:")
    print("=" * 50)
    print(f"KEYSTORE_BASE64={b64}")
    print(f"KEYSTORE_PASSWORD={store_pass}")
    print(f"KEY_ALIAS={alias}")
    print(f"KEY_PASSWORD={key_pass}")
    print("=" * 50)
    
    # 保存到文件 (仅本地参考，不要提交!)
    with open("keystore_info.txt", "w") as f:
        f.write(f"KEYSTORE_BASE64={b64}\n")
        f.write(f"KEYSTORE_PASSWORD={store_pass}\n")
        f.write(f"KEY_ALIAS={alias}\n")
        f.write(f"KEY_PASSWORD={key_pass}\n")
    print("\n💾 已保存到 keystore_info.txt (请妥善保管，不要提交到 Git!)")

if __name__ == "__main__":
    main()