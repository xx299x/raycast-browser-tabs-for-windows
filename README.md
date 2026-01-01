# Raycast Browser Tabs (Windows)

搜索、切换和关闭浏览器标签页的 Raycast 扩展。

## ✨ 功能

- 🔍 **搜索标签页** - 模糊搜索所有打开的标签页
- ➡️ **切换标签页** - 快速切换到选中的标签页 (Enter)
- ❌ **关闭标签页** - 关闭不需要的标签页 (Ctrl+Enter)
- 📋 **复制标题** - 复制标签页标题 (Cmd+C)

## 🌐 支持的浏览器

- Google Chrome
- Microsoft Edge
- Brave
- Vivaldi
- Opera
- Firefox

## 🚀 开箱即用

无需任何配置！与 Flow Launcher Browser Tabs 插件采用相同的技术方案 (Windows UI Automation)。

## 📦 安装

1. 克隆此仓库
2. 安装依赖：
   ```powershell
   npm install
   ```
3. 编译 C# 辅助程序：
   ```powershell
   cd helper
   dotnet build -c Release
   ```
4. 开发模式运行：
   ```powershell
   npm run dev
   ```

## 使用方法

1. 打开 Raycast
2. 搜索 "Search Browser Tabs"
3. 使用以下快捷键：
   - `Enter` - 切换到选中的标签页
   - `Ctrl+Enter` - 关闭选中的标签页
   - `Cmd+R` - 刷新标签页列表

## 技术实现

本扩展使用 Windows UI Automation API 获取浏览器标签页信息，与 [Flow.Launcher.Plugin.BrowserTabs](https://github.com/Flow-Launcher/Flow.Launcher.Plugin.BrowserTabs) 采用相同的技术方案。

### 架构

```
raycast-browser-tabs/
├── helper/                      # C# 辅助程序
│   ├── Program.cs               # UI Automation 实现
│   └── BrowserTabsHelper.csproj # 项目配置
├── src/
│   ├── index.tsx               # Raycast 主入口
│   ├── hooks/
│   │   └── useBrowserTabs.ts   # React Hook
│   ├── components/
│   │   └── action-tab.tsx      # 操作菜单组件
│   └── utils/
│       └── tabs-helper.ts      # 调用 C# 辅助程序
└── assets/                     # 图标资源
```

## 许可证

MIT
