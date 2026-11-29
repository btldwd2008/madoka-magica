#!/data/data/com.termux/files/usr/bin/bash
# Termux 一键构建脚本
# 用法：在 Termux 里复制粘贴下面这行：
# bash -c "$(curl -fsSL https://raw.githubusercontent.com/你的用户名/你的仓库/main/scripts/termux_build.sh)"

set -e

# ===== 配置区（改成你的）=====
GITHUB_USER="你的GitHub用户名"
REPO_NAME="你的仓库名"
BRANCH="main"
# ============================

REPO_URL="https://github.com/${GITHUB_USER}/${REPO_NAME}.git"
WORKDIR="${REPO_NAME}"

echo "============================================"
echo "  Madoka Magica - Termux 一键触发构建"
echo "============================================"
echo "仓库: ${REPO_URL}"
echo "分支: ${BRANCH}"
echo ""

# 1. 安装 git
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

# 3. 触发构建（空提交）
echo "[3/5] 触发 GitHub Actions 构建..."
git commit --allow-empty -m "📱 Termux 触发构建 $(date '+%Y-%m-%d %H:%M')"
git push origin "${BRANCH}"

# 4. 给 Actions 链接
ACTIONS_URL="https://github.com/${GITHUB_USER}/${REPO_NAME}/actions"
echo ""
echo "[4/5] ✅ 推送完成！"
echo "去这里看构建进度："
echo "  ${ACTIONS_URL}"
echo ""

# 5. 可选：自动打开浏览器（需安装 termux-api）
if command -v termux-open-url >/dev/null 2>&1; then
    read -p "要自动打开浏览器看进度吗? (y/N): " yn
    if [[ "$yn" =~ ^[Yy]$ ]]; then
        termux-open-url "${ACTIONS_URL}"
    fi
else
    echo "提示：安装 termux-api 可自动打开浏览器"
    echo "  pkg install termux-api"
    echo "  termux-open-url '${ACTIONS_URL}'"
fi

echo ""
echo "[5/5] 完成！等 5-8 分钟去 Actions 下载 APK"
echo "下载路径：Actions -> 成功的 run -> Artifacts -> MadokaMagica-release-apk.zip"