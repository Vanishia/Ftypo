# 设置页顺序偏好与 JSON 示例优化

## Summary
- 工作区当前干净，基线构建已通过。
- 新增“复习优先 / 新词优先”设置，默认保持现状：`复习优先`。
- 该设置必须持久化：关闭程序、第二天再打开仍保留用户上次选择。
- 不新增业务表字段；偏好写入现有 `meta` 键值表，降低数据库改动风险。

## Key Changes
- 新增 `QueueOrderPreference`：`ReviewFirst` / `NewFirst`，通过 `meta.queue_order_preference` 持久化。
- `TotalReviews == 0` 判定为新词，`TotalReviews > 0` 判定为复习词；按偏好切换两类词的相对顺序。
- 切换设置后，只重排当天“未完成、未答过、当天没错过”的待练词；当天错词/插回重练项继续走现有逻辑。
- 设置页顶部改为固定栏：左上角“返回首页”，右上角简单两段式开关“复习优先 / 新词优先”。
- 设置页 JSON 导入说明改用深色模式可读的次级文字色。
- JSON 示例改成只读、可选中复制的文本框，并增加“复制示例”按钮。

## Interfaces
- `DatabaseService` 增加 `GetMetaValue` / `SetMetaValue`。
- `DatabaseService.GetDueWordsForToday(...)` 增加顺序偏好参数。
- `SessionService` 增加按当前偏好重排当天未答队列的方法。
- `SettingsViewModel` 暴露当前顺序偏好、切换命令、JSON 示例文本和复制命令。

## Test Plan
- 运行 `dotnet build --no-restore`。
- 验证默认是复习优先，切换到新词优先后重启程序仍保持。
- 验证第二天打开后仍读取上次偏好。
- 验证混合队列中，新词/复习词顺序按偏好变化，错词插回逻辑不变。
- 验证设置页返回按钮、深色文字可读性、JSON 示例复制功能。

## Assumptions
- UI 文案仍使用“复习优先 / 新词优先”。
- “新词”按 `total_reviews == 0` 判定。
- 偏好持久化放在现有 `meta` 表，不触发 schema 迁移。
