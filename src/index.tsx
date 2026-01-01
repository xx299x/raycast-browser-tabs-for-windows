import { List, Icon, Image, ActionPanel, Action } from "@raycast/api";
import { useMemo, useState } from "react";
import Fuse from "fuse.js";

import { useBrowserTabs } from "./hooks/useBrowserTabs";
import { ActionTab } from "./components/action-tab";
import { Tab } from "./utils/tabs-helper";

export default function Command() {
    const [query, setQuery] = useState("");
    const [selectedBrowser, setSelectedBrowser] = useState("");

    const { data: tabs, isLoading, mutate } = useBrowserTabs();

    // 获取所有浏览器类型
    const browsers = useMemo(() => {
        if (!tabs) return [];
        const browserSet = new Set(tabs.map((tab) => tab.browser));
        return Array.from(browserSet);
    }, [tabs]);

    // 根据选择的浏览器过滤标签页
    const filteredTabs = useMemo(() => {
        if (!tabs) return [];

        if (selectedBrowser === "") {
            return tabs;
        }

        return tabs.filter((tab) => tab.browser === selectedBrowser);
    }, [tabs, selectedBrowser]);

    // 使用 Fuse.js 进行模糊搜索
    const searchResults = useMemo(() => {
        if (query === "") {
            return filteredTabs;
        }

        const fuse = new Fuse(filteredTabs, {
            keys: [
                { name: "title", weight: 3 },
                { name: "browser", weight: 1 },
            ],
            threshold: 0.4,
            includeScore: true,
            ignoreLocation: true,
        });

        return fuse.search(query).map((result) => result.item);
    }, [filteredTabs, query]);

    // 按浏览器分组
    const groupedTabs = useMemo(() => {
        const groups: Record<string, Tab[]> = {};

        for (const tab of searchResults) {
            if (!groups[tab.browser]) {
                groups[tab.browser] = [];
            }
            groups[tab.browser].push(tab);
        }

        return groups;
    }, [searchResults]);

    const handleRefresh = async () => {
        await mutate();
    };

    return (
        <List
            isLoading={isLoading}
            searchBarPlaceholder="搜索标签页..."
            onSearchTextChange={setQuery}
            searchText={query}
            searchBarAccessory={
                <List.Dropdown
                    tooltip="选择浏览器"
                    onChange={setSelectedBrowser}
                >
                    <List.Dropdown.Item icon={Icon.Globe} title="全部浏览器" value="" />
                    {browsers.map((browser) => (
                        <List.Dropdown.Item
                            key={browser}
                            icon={Icon.Globe}
                            title={browser}
                            value={browser}
                        />
                    ))}
                </List.Dropdown>
            }
        >
            {searchResults.length === 0 ? (
                <List.EmptyView
                    icon={Icon.Globe}
                    title="没有找到标签页"
                    description={
                        tabs && tabs.length === 0
                            ? "请确保浏览器已打开并有标签页"
                            : "尝试其他搜索关键词"
                    }
                    actions={
                        <ActionPanel>
                            <Action
                                icon={Icon.RotateClockwise}
                                title="刷新"
                                shortcut={{ modifiers: ["cmd"], key: "r" }}
                                onAction={handleRefresh}
                            />
                        </ActionPanel>
                    }
                />
            ) : (
                Object.entries(groupedTabs).map(([browser, browserTabs]) => (
                    <List.Section
                        key={browser}
                        title={browser}
                        subtitle={`${browserTabs.length} 个标签页`}
                    >
                        {browserTabs.map((tab) => (
                            <List.Item
                                key={`${tab.browser}-${tab.index}`}
                                title={tab.title}
                                subtitle={tab.isMinimized ? "(最小化)" : undefined}
                                accessories={[
                                    {
                                        icon: Icon.Link,
                                    },
                                ]}
                                icon={tab.browserIcon}
                                actions={
                                    <ActionTab
                                        tab={tab}
                                        onTabClosed={handleRefresh}
                                    />
                                }
                            />
                        ))}
                    </List.Section>
                ))
            )}
        </List>
    );
}
