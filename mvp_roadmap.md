# 英语单词拼写练习程序 — 项目文档 v2

---

## 1. 项目概述

一款运行在 Windows 桌面的本地单词拼写记忆工具。采用卡片式练习，用户根据提示（Hint）输入完整单词，程序做严格拼写校验；支持 JSON 批量导入词条，使用 SQLite 本地持久化，并具备极简的按天间隔重复与错题当日重现机制。

---

## 2. 术语与定义

| 术语 | 定义 |
|------|------|
| **词条 (Word)** | 一条学习记录，包含单词原文、提示文本及内部唯一键。 |
| **标准化词 (Normalized)** | 用于判题的字符串：原文转小写，移除所有空白字符（含全角空格 `\u3000`、半角空格、Tab 等）后的结果。 |
| **Session** | 一次练习会话。每自然日最多一个活跃 Session，以 `session_date` 标识归属日。 |
| **Clean 连续正确** | 单词在当天从首次出现起，**从未答错过**的连续正确次数。 |
| **错题重现** | 答错后，该词不立即重现，而是延后 3~5 张再次插入队列。 |
| **完成 (Completed)** | 单词在当天 Session 中达到退出条件，不再强制出现。 |

---

## 3. 功能需求 (FR)

### 3.1 导入
- **FR-IMP-1** 支持通过 `.json` 文件批量导入词条。导入入口位于**设置页面**（通过首页齿轮图标进入）。
- **FR-IMP-2** 导入时以 `normalized_word` 检测冲突，界面列出"新增数 / 冲突数"。
- **FR-IMP-3** 冲突处理提供两个选项：**跳过** 或 **覆盖**。
- **FR-IMP-4** 覆盖更新时，保留该词的长期复习进度（`review_progress` 不变）。

### 3.2 练习核心
- **FR-TRAIN-1** 每日自动拉取 `due_date <= 今天` 的词条组成练习队列。
- **FR-TRAIN-2** 队列按优先级排序（详见 §5.7）：**高优先级错题** > **普通到期词** > **新词**。
- **FR-TRAIN-3** 卡片界面显示：`hint` 文本 + 挖空后的单词模板（附字母数标注） + 输入框。
- **FR-TRAIN-4** 输入框始终自动聚焦，支持纯键盘操作（Enter 提交，Esc 跳过）。
- **FR-TRAIN-5** 提交后严格按 **标准化词** 判题，忽略大小写与所有空白字符（含全角半角空格、Tab），其余字符严格一致。
- **FR-TRAIN-6** 答错后进入错题反馈页：显示用户输入与正确答案，并**高亮差异位置**。高亮颜色跟随日夜间主题变化以保证可读性。
- **FR-TRAIN-7** 答错后，该词重新插入队列，位置为 **当前位置向后 3~5 张**（随机，含两端）。
- **FR-TRAIN-8** 答错后该词在当日无法继续通过 "Clean 连续正确" 升级挖空难度。

### 3.3 挖空与完成规则
- **FR-MASK-1** 挖空分为 3 级，由当天状态决定：
  - **基础（level=0）**：保留约 40% 字母（向下取整，最少保留 2 个；单词长度 ≤4 时保留 1 个）。
  - **保留 2 字母（level=1）**：仅保留 2 个字母（长度 ≤2 时保留 1 个）。
  - **保留 1 字母（level=2）**：仅保留 1 个字母。
- **FR-MASK-2** 同一张卡片的同一次展示，挖空位置固定；重新入队后可重新随机。
- **FR-COMP-1** **首次直接拼对**：该词当天立即算完成，出队。
- **FR-COMP-2** **首次拼错**：后续需再拼对 **2 次** 才算完成。
- **FR-COMP-3** 未达完成条件前，该词持续按 3~5 张间隔循环，直到完成或达到当日最大展示上限（`times_shown_today >= 10`，强制完成，防死循环）。

### 3.4 复习调度
- **FR-SRS-1** 采用极简按天调度，**仅在该词当日完成时更新一次**：
  - 当日无错（`had_wrong_today=0`）：`interval_days = max(1, interval_days × 2)`，上限 30 天。`priority = 0`。
  - 当日有错（`had_wrong_today=1`）：`interval_days = 1`。`priority = 1`。
  - `due_date = 今天 + interval_days`。
- **FR-SRS-2** `priority=1` 的词次日优先出现在队列前部。
- **FR-SRS-3** 新导入词条 `due_date = 今天`，`interval_days = 0`。

### 3.5 界面与主题
- **FR-UI-1** 整体风格极简：空白背景、清晰字体、按钮与输入框即可，不做复杂美化。
- **FR-UI-2** 必须**自动跟随 Windows 系统主题**（日间 / 夜间模式），支持运行时动态切换（不重启）。
- **FR-UI-3** 挖空模板使用等宽字体（Consolas / Cascadia Mono），保留字母正常显示，挖空位用下划线 `_` 表示。模板旁显示字母总数，如 `e _ _ _ r _ _ _ _ _ t (11)`。
- **FR-UI-4** 顶部三色进度条：**绿色**=已完成、**橙色**=错题重练中、**灰色**=未学习。纯图形，不附文字。

---

## 4. 数据模型与 SQLite

### 4.1 实体关系
- `meta`：数据库元信息（Schema 版本号，用于未来迁移）。
- `words`：词条内容主表。
- `review_progress`：长期复习状态（间隔、到期日、优先级）。
- `session_states`：当天 Session 内的临时练习状态（是否错过、连续正确计数、完成状态、当前挖空种子、队列位置）。
- `review_logs`：只追加的练习日志，用于统计与算法调优。

### 4.2 建表 SQL

```sql
-- 数据库元信息
CREATE TABLE IF NOT EXISTS meta (
    key TEXT PRIMARY KEY,
    value TEXT NOT NULL
);
-- 初始化版本号
INSERT OR IGNORE INTO meta (key, value) VALUES ('schema_version', '1');

-- 词条内容
CREATE TABLE IF NOT EXISTS words (
    id TEXT PRIMARY KEY,
    word TEXT NOT NULL,               -- 原始单词（含大小写、空格）
    hint TEXT NOT NULL,
    normalized_word TEXT NOT NULL,     -- 小写+去全部空白，用于判题与导入冲突检测
    created_at TEXT NOT NULL,         -- ISO 8601
    updated_at TEXT NOT NULL
);
CREATE UNIQUE INDEX IF NOT EXISTS idx_words_normalized ON words(normalized_word);

-- 长期复习进度
CREATE TABLE IF NOT EXISTS review_progress (
    word_id TEXT PRIMARY KEY REFERENCES words(id),
    interval_days INTEGER NOT NULL DEFAULT 0,
    due_date TEXT NOT NULL,            -- YYYY-MM-DD
    priority INTEGER NOT NULL DEFAULT 0, -- 0=普通, 1=高优
    last_result TEXT,                  -- 'correct' | 'wrong'
    last_reviewed_at TEXT,
    total_reviews INTEGER NOT NULL DEFAULT 0,
    total_correct INTEGER NOT NULL DEFAULT 0,
    total_wrong INTEGER NOT NULL DEFAULT 0
);

-- 当日 Session 状态（支持程序崩溃恢复）
CREATE TABLE IF NOT EXISTS session_states (
    session_id TEXT NOT NULL,
    session_date TEXT NOT NULL,        -- YYYY-MM-DD，Session 归属日期
    word_id TEXT NOT NULL REFERENCES words(id),
    had_wrong_today INTEGER NOT NULL DEFAULT 0,
    clean_correct_streak_today INTEGER NOT NULL DEFAULT 0,
    post_error_correct_count INTEGER NOT NULL DEFAULT 0,
    times_shown_today INTEGER NOT NULL DEFAULT 0,
    is_completed_today INTEGER NOT NULL DEFAULT 0,
    current_mask_seed INTEGER NOT NULL DEFAULT 0,
    queue_position INTEGER NOT NULL DEFAULT 0,  -- 队列中的位置，用于恢复
    created_at TEXT NOT NULL,          -- ISO 8601
    PRIMARY KEY (session_id, word_id)
);

-- 练习日志（只增不改）
CREATE TABLE IF NOT EXISTS review_logs (
    id INTEGER PRIMARY KEY AUTOINCREMENT,
    word_id TEXT NOT NULL REFERENCES words(id),
    session_id TEXT NOT NULL,
    reviewed_at TEXT NOT NULL,         -- ISO 8601
    shown_mask_level INTEGER NOT NULL, -- 0=基础, 1=保留2, 2=保留1
    result TEXT NOT NULL,              -- 'correct' | 'wrong'
    user_input TEXT,
    normalized_input TEXT
);
```

---

## 5. 核心逻辑与算法

### 5.1 判题与标准化

```
normalized(原文) = 原文.ToLower().去除所有空白字符
```

空白字符包括：半角空格 `U+0020`、全角空格 `U+3000`、Tab `\t`、换行 `\n` `\r` 等。C# 实现建议使用正则 `Regex.Replace(input, @"\s|\u3000", "")` 后 `.ToLowerInvariant()`。

- 判题：`normalized_input == word.normalized_word`
- 高亮对比：在 **normalized 层面** 做字符级逐位比对（详见 §5.6）。

### 5.2 挖空算法

函数：`generateMask(normalizedWord, level, seed)`

挖空基于 `normalized_word` 的长度 `len` 计算。

1. 根据 `level` 确定**保留字母数**：

| level | 规则 | 说明 |
|-------|------|------|
| 0（基础） | `keep = max(2, floor(len × 0.4))`；若 `len ≤ 4` 则 `keep = 1` | 短词降级为只保留 1 个，避免与 level=1 退化一致 |
| 1（保留2） | `keep = min(2, len)`；若 `len ≤ 2` 则 `keep = 1` | |
| 2（保留1） | `keep = 1` | |

2. 使用 `seed` 作为伪随机种子（如 `new Random(seed)`），从索引 `0..len-1` 中**确定性地**选出 `keep` 个保留位。
3. 其余位置显示为 `_`，长度提示以数字形式标注在模板末尾：`e _ _ _ r _ _ _ _ _ t (11)`。

**何时重新生成 seed**：该词每次重新插入队列时，由系统生成新的随机整数并存入 `current_mask_seed`。

**短词难度退化说明**：当 `len ≤ 4` 时，level=0 和 level=1 均保留 1~2 个字母，差异有限；这是短词的固有特性，可接受。

### 5.3 完成判定状态机

对某词条的一次作答：

| 当前状态 | 作答结果 | 状态变更 | 是否完成 |
|---------|---------|---------|---------|
| 首次出现，无错记录 | 正确 | `clean_streak=1` | **是** |
| 首次出现，无错记录 | 错误 | `had_wrong=1`, `clean_streak=0` | 否 |
| `had_wrong=1` | 正确 | `post_error_correct += 1` | 当 `post_error_correct >= 2` 时 **是** |
| `had_wrong=1` | 错误 | 无额外变更（仍 `had_wrong=1`） | 否 |

**完成时触发**：
- `is_completed_today = 1`
- 更新 `review_progress`（详见 §5.5）
- 从队列移除

**强制完成**：`times_shown_today >= 10` 时强制 `is_completed_today = 1`，写入 `review_logs` 备注。

**挖空等级映射**（仅用于展示，不影响完成判定）：
```
if had_wrong_today == 1:
    level = 0          -- 答错后固定基础挖空，直到完成
else:
    if clean_correct_streak == 0: level = 0
    if clean_correct_streak == 1: level = 1
    if clean_correct_streak >= 2: level = 2
```

### 5.4 练习队列模型

采用**单队列 + 索引插入**模型，无需独立的重练尾队列。

#### 初始化
```
queue = 按优先级排好的词条列表（见 §5.7）
currentIndex = 0
```

#### 主循环
```
while currentIndex < queue.length:
    word = queue[currentIndex]
    展示卡片，等待用户输入
    
    if 答对:
        更新 session_state
        if 达到完成条件:
            标记完成，更新 review_progress
        else:
            insertPos = min(currentIndex + random(3,5), queue.length)
            生成新 mask_seed
            将 word 插入 queue[insertPos]
    else (答错):
        更新 session_state (had_wrong=1 等)
        if times_shown_today >= 10:
            强制完成
        else:
            insertPos = min(currentIndex + random(3,5), queue.length)
            生成新 mask_seed
            将 word 插入 queue[insertPos]
    
    currentIndex += 1

跳转完成页
```

> **`random(3,5)`** 含义：从 `{3, 4, 5}` 中等概率选取一个整数。即实际偏移为当前位置后 3~5 张。

#### 持久化
- 每次作答后，更新 `session_states` 中该词的所有字段（含 `queue_position`）。
- 程序重启时，加载当日 Session 的 `session_states`，按 `queue_position` 恢复队列，跳过 `is_completed_today=1` 的词，从第一个未完成词继续。

### 5.5 复习调度

**仅在该词当日完成（`is_completed_today=1`）时更新一次 `review_progress`**：

```
if had_wrong_today == 0:
    interval = max(1, interval × 2)
    if interval > 30: interval = 30
    priority = 0
    last_result = 'correct'
else:
    interval = 1
    priority = 1
    last_result = 'wrong'

due_date = today + interval days
total_reviews += 1
total_correct += (当日正确次数)
total_wrong += (当日错误次数)
last_reviewed_at = now
```

### 5.6 差异高亮（错题页）

**对比在 normalized 层面进行**，避免全角/半角空格造成的对齐混乱。

#### 算法（MVP：逐字符同索引比对）

```
normInput  = normalize(用户输入)
normAnswer = word.normalized_word
maxLen = max(normInput.length, normAnswer.length)

for i in 0..maxLen-1:
    if i >= normInput.length:
        answer[i] 标记为「缺失」（用户少打了）
    elif i >= normAnswer.length:
        input[i] 标记为「多余」（用户多打了）
    elif normInput[i] != normAnswer[i]:
        input[i] 标记为「错误」
        answer[i] 标记为「正确对照」
    else:
        两者均标记为「匹配」
```

#### 显示
两行等宽字体展示：
```
你的输入:  t e [a] k o f f
正确答案:  t a [k] e o f f
```
- 方括号内为差异位置，实际用颜色高亮（颜色随主题变化，见 §6.2）。

#### 进阶（可选迭代）
改用 Levenshtein 回溯路径，优化插入/删除场景的高亮对齐。

### 5.7 队列排序定义

初始队列从数据库拉取 `due_date <= today` 的词条，排除当日已有 Session 且 `is_completed_today=1` 的词，按以下优先级排序：

```sql
SELECT w.*, rp.*
FROM words w
JOIN review_progress rp ON w.id = rp.word_id
WHERE rp.due_date <= :today
  AND w.id NOT IN (
      SELECT word_id FROM session_states
      WHERE session_date = :today AND is_completed_today = 1
  )
ORDER BY
    CASE
        WHEN rp.priority = 1                THEN 0  -- 高优先级错题
        WHEN rp.total_reviews > 0           THEN 1  -- 普通到期词（有复习记录）
        ELSE                                     2  -- 新词（从未复习过）
    END,
    rp.due_date ASC;  -- 同优先级内，越早到期越先练
```

---

## 6. 界面规格 (UI)

### 6.1 页面清单

| 页面 | 元素 | 说明 |
|------|------|------|
| **首页** | 开始按钮、今日待复习数量、右上角齿轮⚙图标 | 极简，大字号 |
| **设置页** | 导入按钮、数据库路径显示、版本信息 | 通过齿轮图标进入 |
| **导入页** | 文件选择、JSON 预览、冲突列表、跳过/覆盖按钮 | 设置页内的子页面或模态弹窗 |
| **练习页** | Hint 标签、挖空模板标签（等宽）、输入框、三色进度条 | 输入框始终 Focus |
| **反馈页** | 对错标记、高亮对比（等宽字体）、Enter 继续 | 答错时自动显示；答对可短暂 ✓ 后自动翻页（约 600ms） |
| **完成页** | 今日统计（总词数、首刷正确数、错误数） | |

### 6.2 日夜间模式

#### 检测与监听
- 启动时读取注册表 `HKCU\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize\AppsUseLightTheme`。
- 运行时通过 `SystemEvents.UserPreferenceChanged` 或监听 `WM_SETTINGCHANGE` 消息实现**动态切换，无需重启**。
- 主题变更时动态替换 `ResourceDictionary`。

#### 颜色定义

| 语义 Token | 日间 (Light) | 夜间 (Dark) |
|------------|-------------|-------------|
| `Background` | `#FFFFFF` | `#1E1E1E` |
| `Foreground` | `#1A1A1A` | `#E0E0E0` |
| `InputBorder` | `#CCCCCC` | `#555555` |
| `InputBackground` | `#FFFFFF` | `#2D2D2D` |
| `Accent` | `#0078D4` | `#3399FF` |
| `MaskLetterVisible` | `#0078D4` | `#4FC3F7` |
| `MaskLetterHidden` | `#999999` | `#555555` |
| `ProgressGreen` | `#4CAF50` | `#66BB6A` |
| `ProgressOrange` | `#FF9800` | `#FFA726` |
| `ProgressGray` | `#E0E0E0` | `#424242` |
| `DiffCorrectChar` | `#1B5E20` | `#A5D6A7` |
| `DiffErrorChar` | `#B71C1C` | `#EF9A9A` |
| `DiffErrorBg` | `#FFEBEE` | `#4E2728` |
| `DiffMissingChar` | `#E65100` | `#FFCC80` |
| `DiffMissingUnderline` | `#E65100` | `#FFCC80` |
| `CorrectFeedbackBg` | `#E8F5E9` | `#1B3A1B` |
| `WrongFeedbackBg` | `#FFF3E0` | `#3E2723` |

#### 字体规则

| 场景 | 字体 | 日间颜色 | 夜间颜色 |
|------|------|---------|---------|
| 挖空模板 - 可见字母 | Cascadia Mono / Consolas, 24px | `MaskLetterVisible` | `MaskLetterVisible` |
| 挖空模板 - 挖空位 `_` | 同上 | `MaskLetterHidden` | `MaskLetterHidden` |
| 差异高亮 - 用户输入 | Cascadia Mono / Consolas, 18px | 正确=`Foreground`；错误=`DiffErrorChar` on `DiffErrorBg` | 同 Token |
| 差异高亮 - 正确答案 | 同上 | 正确=`Foreground`；缺失=`DiffMissingChar` + 下划线 | 同 Token |
| Hint 文本 | 系统 UI 字体 (Segoe UI), 16px | `Foreground` | `Foreground` |
| 输入框 | 系统 UI 字体, 18px | `Foreground` | `Foreground` |

### 6.3 三色进度条

纯图形横条，无文字标注。从左到右按以下顺序填充：

```
[████████ 绿色 ████|████ 橙色 ██|██████████ 灰色 ██████████]
  已完成 (completed)  错题中 (retrying)    未学习 (pending)
```

- **绿色段宽** = `已完成数 / 初始队列总数`
- **橙色段宽** = `当前队列中 had_wrong=1 且未完成的词数 / 初始队列总数`
- **灰色段宽** = `剩余部分`
- 初始队列总数在 Session 启动时确定，不随错题重插而变化。

---

## 7. 导入规格

### 7.1 JSON Schema
```json
{
  "version": 1,
  "words": [
    { "word": "environment", "hint": "环境" },
    { "word": "take off",    "hint": "起飞；脱下" }
  ]
}
```

- `version`: 整数，当前固定为 `1`。
- `words`: 数组，必填，不可为空。
- `word`: 非空字符串，原始词条（大小写、空格均保留）。
- `hint`: 非空字符串，纯文本提示。

### 7.2 导入错误处理

| 异常情况 | 处理方式 |
|---------|---------|
| JSON 格式不合法 | 弹出错误提示："文件格式错误，请检查 JSON 语法。" 终止导入。 |
| 文件编码非 UTF-8 | 尝试以 UTF-8 with BOM 和无 BOM 两种方式读取；失败则提示"请确保文件使用 UTF-8 编码。" |
| `version` 不为 `1` | 提示："不支持的文件版本（当前仅支持 version=1）。" 终止导入。 |
| `words` 数组为空 | 提示："文件中没有词条数据。" 终止导入。 |
| 某条 `word` 为空字符串 | 跳过该条，导入结束后提示："已跳过 N 条无效词条（word 为空）。" |
| 某条 `hint` 为空字符串 | 跳过该条，同上。 |
| 某条缺少 `word` 或 `hint` 字段 | 跳过该条，同上。 |

### 7.3 导入流程
1. 解析 JSON，执行上述校验。
2. 计算每条有效词条的 `normalized_word`。
3. 与数据库现有 `words` 表比对 `normalized_word`（利用唯一索引 `idx_words_normalized`）：
   - 无冲突 → 加入待新增列表（生成 UUID）。
   - 有冲突 → 加入冲突列表。
4. 界面展示：
   - 待新增：X 条
   - 冲突：Y 条（列出：现有 `word` vs 导入 `word`，现有 `hint` vs 导入 `hint`）
   - 跳过：Z 条（无效词条）
5. 用户操作：
   - **全部跳过冲突**：只导入无冲突条目。
   - **覆盖导入**：冲突条目更新 `word`、`hint`、`normalized_word`、`updated_at`，**不重置** `review_progress`。
   - MVP 先做全局按钮，后续迭代可支持单条选择。
6. 导入完成后显示结果摘要："成功导入 X 条，覆盖 Y 条，跳过 Z 条。"

---

## 8. Session 管理与崩溃恢复

### 8.1 Session 生命周期

| 时机 | 行为 |
|------|------|
| **用户点击"开始"** | 检查是否存在 `session_date = 今天` 的 Session → 若存在则恢复，若不存在则新建。 |
| **新建 Session** | 生成 `session_id = UUID`，`session_date = 今天`。从数据库拉取队列（§5.7），为每个词创建 `session_states` 记录，`queue_position` 从 0 开始编号。 |
| **恢复 Session** | 加载该 Session 的 `session_states`，按 `queue_position` 排序重建队列，跳过 `is_completed_today=1` 的词，从第一个未完成词继续。 |
| **跨日处理** | 若存在昨天或更早的未完成 Session，标记其所有未完成词为"放弃"（不更新 `review_progress`），清理该 Session。新建今日 Session。 |

### 8.2 持久化时机
- 每次用户提交答案后，**立即**更新该词的 `session_states` 及 `review_logs`。
- 队列发生插入操作时，更新受影响词条的 `queue_position`。
- 词条完成时，**立即**更新 `review_progress`。

---

## 9. 技术栈与目录结构

### 9.1 技术栈
- **语言 / 框架**：C# + WPF (.NET 8/9)
- **持久化**：SQLite（Microsoft.Data.Sqlite）
- **序列化**：System.Text.Json
- **打包**：单文件自包含发布（`PublishSingleFile=true`），目标 Windows x64

### 9.2 推荐目录结构
```
SpellingDrill/
├── App.xaml / App.xaml.cs          -- 应用入口，主题初始化
├── MainWindow.xaml                 -- 主窗口（页面容器）
├── Views/
│   ├── HomePage.xaml               -- 首页：开始按钮、待复习数、齿轮图标
│   ├── SettingsPage.xaml           -- 设置页：导入入口、数据库信息
│   ├── ImportPage.xaml             -- 导入页：文件选择、冲突列表、操作按钮
│   ├── DrillPage.xaml              -- 练习页：Hint + 挖空模板 + 输入框 + 进度条
│   ├── FeedbackPage.xaml           -- 反馈页：差异高亮对比
│   └── CompletionPage.xaml         -- 完成页：今日统计
├── ViewModels/
│   ├── HomeViewModel.cs
│   ├── SettingsViewModel.cs
│   ├── ImportViewModel.cs
│   ├── DrillViewModel.cs
│   ├── FeedbackViewModel.cs
│   └── CompletionViewModel.cs
├── Models/
│   ├── Word.cs                     -- 词条实体
│   ├── ReviewProgress.cs           -- 复习进度实体
│   ├── SessionState.cs             -- Session 状态实体
│   └── ReviewLog.cs                -- 练习日志实体
├── Services/
│   ├── DatabaseService.cs          -- SQLite 封装：建表、迁移、CRUD
│   ├── SrsService.cs               -- 复习调度计算
│   ├── MaskService.cs              -- 挖空生成算法
│   ├── DrillQueueService.cs        -- 练习队列管理（排序、插入、持久化）
│   ├── JudgeService.cs             -- 标准化、判题、差异比对
│   ├── ImportService.cs            -- JSON 解析、校验、冲突检测
│   ├── SessionService.cs           -- Session 生命周期管理与恢复
│   └── ThemeService.cs             -- 系统主题监听与动态切换
├── Themes/
│   ├── Light.xaml                  -- 日间 ResourceDictionary
│   └── Dark.xaml                   -- 夜间 ResourceDictionary
├── Converters/
│   └── DiffHighlightConverter.cs   -- 差异高亮数据→富文本转换
├── Assets/
│   └── gear.png                    -- 齿轮图标（或使用 Segoe MDL2 字体图标）
└── spelling.db                     -- 运行时自动生成
```

### 9.3 数据库迁移策略

程序启动时执行：

```csharp
// 伪代码
int currentVersion = GetMetaValue("schema_version");

if (currentVersion < 2)
{
    ExecuteMigration_v2();  // ALTER TABLE ... / CREATE INDEX ...
    SetMetaValue("schema_version", "2");
}

if (currentVersion < 3)
{
    ExecuteMigration_v3();
    SetMetaValue("schema_version", "3");
}

// ... 依次向上
```

每个版本的迁移脚本作为嵌入资源或硬编码字符串维护在 `DatabaseService.cs` 中。

---

## 10. MVP 范围与排除项

### 10.1 包含在 MVP
- JSON 批量导入与冲突处理（含错误校验）
- SQLite 持久化与数据库版本迁移
- 复习调度（极简按天间隔）
- 卡片式练习、严格拼写校验（全角半角空格统一处理）
- 三级挖空与当日完成判定
- 单队列 + 索引插入的错题 3~5 张延后重现
- 次日错题优先复习
- 错题页 normalized 层面差异高亮（逐字符比对）
- 系统日间/夜间模式自动跟随（支持运行时动态切换）
- 差异高亮颜色 / 字体随主题变化
- 三色进度条（绿/橙/灰，纯图形）
- Session 崩溃恢复（含队列位置持久化）
- 设置页（齿轮图标入口，导入功能置于其中）

### 10.2 明确排除（后续迭代）
- 音频发音（TTS）
- 变体拼写兼容（`color/colour`）
- 模糊匹配（如拼错一个字母算半对）
- 多词书 / 标签分类
- 云同步
- 多用户体系
- 复杂的 SM-2/Ease Factor 算法
- Levenshtein 差异高亮优化（MVP 用逐字符比对）
- 导入冲突单条选择（MVP 用全局按钮）

---

## 11. 快速开发检查清单

### 数据层
- [ ] 建表 SQL 执行通过，`meta` 表包含 `schema_version=1`
- [ ] `words.normalized_word` 上有唯一索引 `idx_words_normalized`
- [ ] `review_logs.id` 使用 `INTEGER PRIMARY KEY AUTOINCREMENT`
- [ ] `session_states` 包含 `session_date`、`queue_position`、`created_at` 字段
- [ ] 数据库启动时检查 `schema_version` 并执行必要迁移

### 标准化与判题
- [ ] `normalized()` 移除所有空白字符（含 `\u3000` 全角空格、`\t`、`\n`、`\r`、半角空格）
- [ ] 判题使用 `normalized_input == word.normalized_word`
- [ ] 导入冲突检测以 `normalized_word` 为键

### 练习核心
- [ ] 单队列模型，答错/未完成答对后插入 `currentIndex + random(3,5)`，`random` 含两端
- [ ] 首次直接对 → `is_completed_today = 1`，出队
- [ ] 首次错 → `had_wrong = 1`，需再对 2 次才完成，挖空固定为 `level=0`
- [ ] `times_shown_today >= 10` 时强制完成，写入日志
- [ ] 词条完成时**立即且仅此一次**更新 `review_progress`
- [ ] 更新依据为 `had_wrong_today`：无错→interval 翻倍；有错→interval=1, priority=1

### 挖空
- [ ] 挖空模板使用等宽字体，长度提示以 `(N)` 标注于末尾
- [ ] `level=0` 且 `len ≤ 4` 时 `keep=1`（避免与 level=1 退化一致）
- [ ] 重新入队时生成新 `mask_seed`

### 队列排序
- [ ] 排序：`priority=1` 的错题 > `total_reviews>0` 的到期词 > `total_reviews=0` 的新词
- [ ] 同优先级内按 `due_date ASC` 排序

### 差异高亮
- [ ] 在 normalized 层面做逐字符比对
- [ ] 高亮颜色使用 ResourceDictionary 中的语义 Token，日夜间模式不同
- [ ] 使用等宽字体确保对齐

### Session 管理
- [ ] 新建 Session 时写入 `session_id`（UUID）和 `session_date`（当天日期）
- [ ] 恢复 Session 时按 `queue_position` 排序重建队列，跳过已完成词
- [ ] 跨日旧 Session 的未完成词不更新 `review_progress`，直接清理
- [ ] 每次提交答案后立即持久化 `session_states` 和 `review_logs`

### 导入
- [ ] 导入入口在设置页（齿轮图标 → 设置页 → 导入按钮）
- [ ] JSON 校验：格式错误、version≠1、words 为空、word/hint 缺失或空字符串
- [ ] 导入完成后显示结果摘要

### 主题
- [ ] 启动时检测系统主题（注册表 `AppsUseLightTheme`）
- [ ] 运行时通过 `SystemEvents.UserPreferenceChanged` 或 `WM_SETTINGCHANGE` 监听主题变化
- [ ] 主题切换时动态替换 `ResourceDictionary`，无需重启
- [ ] 所有颜色通过语义 Token 从 ResourceDictionary 取值，不硬编码

### 进度条
- [ ] 三色横条：绿色（已完成）、橙色（错题重练中）、灰色（未学习）
- [ ] 纯图形，不附文字
- [ ] 分母为 Session 启动时的初始队列总数，不随重插变化

---

## 附录 A：v1 → v2 变更记录

| # | 变更内容 | 原因 |
|---|---------|------|
| A1 | 队列模型改为**单队列 + 索引插入**，移除双队列描述 | 原文档同时描述了两种互相矛盾的策略 |
| A2 | 明确 `review_progress` **仅在词条当日完成时更新一次**，更新依据为 `had_wrong_today` | 原文档未说明更新时机，多次更新会导致间隔计算错误 |
| A3 | `random(0,3)` 改为 `random(3,5)` 含两端，明确偏移为 `{3,4,5}` | 原文档边界不清，与"3~5 张"自然语言描述不一致 |
| A4 | Session 增加 `session_date` 字段和 `queue_position` 字段，定义完整的恢复流程 | 原文档声称支持崩溃恢复但缺少队列顺序持久化 |
| A5 | `normalized_word` 增加唯一索引 | 导入冲突检测依赖此字段，无索引时性能差且可能重复 |
| A6 | `review_logs.id` 改为 `INTEGER PRIMARY KEY AUTOINCREMENT` | UUID 无序导致 B-tree 频繁分裂，追加表适合自增 |
| A7 | 增加 `meta` 表存储 `schema_version`，定义数据库迁移策略 | 为后续迭代改表结构做准备 |
| A8 | 挖空 `level=0` 的短词阈值从 `len≤2` 改为 `len≤4` 时 `keep=1` | 原规则下 `len=3,4` 时 level=0 与 level=1 完全退化一致 |
| A9 | 增加队列排序的 SQL 定义，明确新词 = `total_reviews=0` | 原文档未定义"新词"的判定条件 |
| A10 | 标准化函数明确包含全角空格 `\u3000` | 用户要求覆盖全角半角空格场景 |
| A11 | 差异高亮改为在 normalized 层面做比对 | 原始字符串含空格时逐字符比对会错位 |
| A12 | 增加完整的导入错误处理规格（§7.2） | 原文档缺少异常场景定义 |
| A13 | 增加日夜间模式的差异高亮专用颜色 Token（`DiffErrorChar`、`DiffMissingChar` 等） | 确保错题反馈页在两种主题下均有高可读性 |
| A14 | 增加字体规则表（§6.2），挖空模板、差异高亮、Hint 分别指定字体和颜色 | 保证不同场景下的可读性 |
| A15 | 进度条改为三色纯图形横条（绿/橙/灰），不附文字 | UI 极简化；原方案的"剩余"文字会因错题重插导致数字跳动 |
| A16 | 导入入口移至设置页（齿轮图标进入） | UI 极简化，首页保持干净 |
| A17 | 增加 `session_states.created_at` 字段 | 用于判断 Session 是否属于当天 |

---

*文档版本：v2 | 最后更新：2026-06-05*

*此文档可直接作为开发规格使用。如需进一步细化某一模块的实现代码，可继续拆解。*