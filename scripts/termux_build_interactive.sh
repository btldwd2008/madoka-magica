#!/data/data/com.termux/files/usr/bin/bash
# Termux 交互式一键构建（不用改脚本，运行时输入用户名/仓库名）

set -e

echo "============================================"
echo "  Madoka Magica - Termux 一键触发构建"
echo "============================================"
echo ""

# 输入 GitHub 信息
read -p "GitHub 用户名: " GITHUB_USER
read -p "仓库名: " REPO_NAME
read -p "分支 [main]: " BRANCH
BRANCH="${BRANCH:-main}"

REPO_URL="https://github.com/${GITHUB_USER}/${REPO_NAME}.git"
WORKDIR="${REPO_NAME}"

echo ""
echo "即将操作："
echo "  仓库: ${REPO_URL}"
echo "  分支: ${BRANCH}"
echo "  目录: ~/${WORKDIR}"
read -p "确认? (y/N): " CONFIRM
[[ "$CONFIRM" =~ ^[Yy]$ ]] || { echo "取消"; exit 1; }

# 1. 安装 git
echo ""
echo "[1/5] 安装 git..."
pkg update -y && pkg install -y git openssh

# 2. 克隆/更新仓库
if [ -d "${WORKDIR}/.git" ]; then
    echo "[2/5] 仓库已存在，拉取最新..."
    cd "${WORKDIR}"
    git fetch origin
    git reset --hard "origin/${BRANCH}"
else
    echo "[2/5] 克隆仓库..."
    git clone -b "${BRANCH}" "${REPO_URL}" "${WORKDIR}"
    cd "${WORKDIR}"
fi

# 3. 配置 git 用户（ Actions 需要）
git config user.email "termux@build" 2>/dev/null
git config user.name "Termux Builder" 2>/dev/null

# 4. 触发构建
echo "[3/5] 触发 GitHub Actions 构建..."
git commit --allow-empty -m "📱 Termux 触发构建 $(date '+%Y-%m-%d %H:%M')"
git push origin "${BRANCH}"

# 5. 完成
ACTIONS_URL="https://github.com/${GITHUB_USER}/${REPO_NAME}/actions"
echo ""
echo "[4/5] ✅ 推送完成！"
echo "去这里看构建进度："
echo "  ${ACTIONS_URL}"
echo ""

# 6. 可选打开浏览器
if command -v termux-open-url >/dev/null 2>&1; then
    read -p "自动打开浏览器看进度? (y/N): " yn
    [[ "$yn" =~ ^[Yy]$ ]] && termux-open-url "${ACTIONS_URL}"
else
    echo "提示：安装 termux-api 可自动打开浏览器"
    echo "  pkg install termux-api"
fi

echo ""
echo "[5/5] 完成！等 5-8 分钟去 Actions 下载 APK"
echo "下载路径：Actions -> 成功的 run -> Artifacts -> MadokaMagica-release-apk.zip"