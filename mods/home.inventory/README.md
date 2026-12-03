# 奇波 / 家园数据导出（home.inventory）

适用于 AzurLua 的**纯只读**数据导出模组。进入大世界后自动将你的背包道具、耕作小屋种子仓、家园建筑库存以及全部奇波/牧场信息导出为本地 JSON 文件，不修改任何游戏内存或数值。

---

## 一、安装与导入

1. 打开 **AzurLua 管理器**（`AzurLuaModManager.exe`）。
2. 点击 **导入**，选择 `home.inventory.zip`。
3. 导入成功后，在模组列表中找到 **「奇波/家园数据导出」**，勾选启用。

> 如果此前已安装过同 ID（`home.inventory`）模组，请先在 `mods\` 目录中删除旧文件夹后再重新导入。

---

## 二、使用方法

1. 通过 AzurLua 正常启动游戏并**进入大世界**。
2. 模组会自动完成一次完整导出（**默认仅导出一次，不开启后台定时刷新**）。
3. 导出完成后，可在以下路径找到数据文件（**自动按玩家 UID 分目录保存，支持国服/日服/台服多账号互不覆盖**）：
   - `<AzurLua 安装目录>\state\home.inventory\<玩家UID>\inventory.json`
   - `<AzurLua 安装目录>\state\home.inventory\<玩家UID>\pets.json`
   - （同时会在 `state\home.inventory\` 根目录保留一份最新账号的兼容副本）
4. **再次导出 / 开启自动刷新**：
   - 手动重新导出：在管理器中点击 **重新加载**（或游戏内按重载热键），即可立即刷新一次。
   - 定时自动刷新：在管理器中点开本模组的 **设置**，勾选 **「开启定时自动刷新」** 并设置间隔（5 ~ 300 秒，仅在数据变化时写入磁盘）。

---

## 三、导出内容说明

### 1. `inventory.json`
- **普通背包道具** + **耕作小屋种子仓**（自动合并总量，同时保留 `bag_count` 与 `seed_warehouse_count` 拆分数量）
- **家园建筑库存**（总数 / 已摆放 / 可用）

### 2. `pets.json`
- **奇波个体信息**：等级、总评与总评评级（`grade` / `grade_rank`）、综合天资皇冠（`pet_talent_id`）、好感度（`favor_lv` / `favor_val`）、绑定角色（`hero_id`）、捕获等级与星结卡（`catch_lv` / `catch_item`）、基因异变记录（`mutation_times` / `mutation_info`）、异色/闪光/特殊/锁定标记、所在小屋与格位
- **战斗与培养数据**：六维面板（`panel_attrs`）、六维资质（`comprehension` / `six_dim_level`）、技能（`skills`）、基因词条（`genes`）、特性（`feature_id`）、家园天赋（`talent_ids`）
- **骑乘与状态**：个体面板骑乘速度（`mount_speed`）、速度系数（`speed`）、坐骑轮盘位置（`mount_roulette_pos`）、饱食度（`satiety`）
- **家园与牧场状态**：建筑驻扎（`work_build_id`）、劳作状态（`work_status` / `work_pause`）、家园中心自由劳作（`in_home_hub`、`home_stationed_count` / `home_stationed_limit`、`home_hub_pet_guids`）、展示台驻扎（`show_build_guid`）、牧场区块与产出/采集角色（`ranch_block_id` / `ranch_role` / `ranch_slot`、`ranchs`）
- **已开奇波图鉴**：`pet_catalog_count` 与 `pet_catalog`（全部已解锁图鉴的奇波，含解锁状态、研究等级/经验、历史累计获取次数、已解锁星彩款式 `star_colors` 与图鉴任务进度）
- **内置中文字典**：顶层已附带 `six_dim_names`、`labor_names`、`home_talents`、`skill_info`、`gene_names`、`gene_desc`、`feature_names`、`talent_grade_names`、`comprehension_rank_names`、`build_names`、`catch_item_names`、`hero_names`，可直接用于前端或工具解析。

---

## 四、注意事项

- 本模组为纯只读脚本，不修改游戏数值、不包含自动化/作弊功能。
- 使用任何第三方加载器均有潜在风险，仅供个人本地数据统计与研究使用，请自行评估并承担相应风险。
