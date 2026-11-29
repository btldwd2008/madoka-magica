# GitHub Actions 自动构建 Android APK

## 使用方法

### 1. 推送到 GitHub 触发自动构建
```bash
cd /root/MadokaMagica
git init
git add .
git commit -m "Initial commit: Madoka Magica offline RPG"
git branch -M main
git remote add origin https://github.com/你的用户名/你的仓库名.git
git push -u origin main
```

### 2. 手动触发构建（GitHub 网页端）
1. 进入仓库 → **Actions** 标签
2. 选择 **Build Android APK** workflow
3. 点击 **Run workflow** → 选择 `release` 或 `debug` → 点击 **Run workflow**
4. 等待 5-10 分钟，在 **Artifacts** 下载 APK

### 3. 发布版本（自动创建 Release）
```bash
git tag v1.0.0
git push origin v1.0.0
```
这会自动创建 GitHub Release 并附带签名的 APK。

---

## 构建产物

| 触发方式 | 产物名称 | 保留天数 |
|---------|---------|---------|
| Push/PR | `MadokaMagica-release-apk` / `MadokaMagica-debug-apk` | 30 天 |
| 手动 dispatch (release) | `MadokaMagica-release-apk-latest` | 90 天 |
| Tag 推送 (v*) | GitHub Release 附件 | 永久 |

---

## 环境变量配置（如需自定义）

在 GitHub 仓库 **Settings → Secrets and variables → Actions** 中添加：

| 变量名 | 说明 | 示例 |
|--------|------|------|
| `KEYSTORE_BASE64` | 发布密钥库 (Base64) | `base64 -w0 release.keystore` |
| `KEYSTORE_PASSWORD` | 密钥库密码 | `your_password` |
| `KEY_ALIAS` | 密钥别名 | `release_key` |
| `KEY_PASSWORD` | 密钥密码 | `your_password` |

如配置了以上密钥，workflow 会自动用正式密钥签名（当前使用 debug.keystore）。

---

## 常见问题

### Q: 构建失败 "export template not found"
A: 确保 Godot 版本与 export_templates 版本一致（workflow 固定 4.3 stable）。

### Q: APK 安装后闪退
A: 检查 `export_presets.cfg` 中的 `target_sdk_version=36`、`min_sdk_version=24`，且 `extract_native_libs=false`。

### Q: C# 热重载不工作
A: 导出 release 包时不包含热重载功能；调试用 `debug` 构建或 Godot 编辑器 F5 运行。

### Q: 构建超时
A: 默认 30 分钟，大项目可在 workflow 中增加 `timeout-minutes: 60`。

---

## 本地验证 workflow 语法

```bash
# 安装 act (本地跑 GitHub Actions)
# macOS: brew install act
# Linux: curl https://raw.githubusercontent.com/nektos/act/master/install.sh | sudo bash

# 本地跑 build job (需要 Docker)
act -j build --secret GITHUB_TOKEN=dummy
```