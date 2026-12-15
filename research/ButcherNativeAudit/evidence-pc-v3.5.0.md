# V3.5.0 第四卷原版证据与仍缺的验证

来源：[Windows 原版元数据核验](https://github.com/aa1246/7DaysToDie-BladeForge/actions/runs/49626882435)。Steam 专服 Windows build 27247313、depot 294421、manifest 8207512558601358294；七份输入按 Valve manifest 的长度与 SHA-1 核验，原版 DLL 的 SHA-256 与 v0.6.0 构建一致。只扫文件元数据，不启动游戏。审计 ZIP SHA-256：`c569a05332bdb7001d53d10cb2beae198ac54c3117add08751a0bc8b7fd859db`，只有三个摘要 JSON，未上传原版库或配置。

| 事项 | 核对结果 | 不应据此推断 |
|---|---|---|
| 奖励物品 | 原版确有 `foodRottingFlesh`、`resourceAnimalFat`、`resourceLeather`。 | 不代表它们已能发到玩家包。 |
| 读书 | 原版 `bookArtOfMiningLuckyStrike`、`bookBarBrawling1BasicMoves` 等书都在 `onSelfPrimaryActionEnd` 调用 `SetProgressionLevel`，另有原版经验和声音动作。 | 还需核对进度键、书页索引、重读规则，以及主客状态同步；不要直接复制一个原版进度或经验。 |
| 完成回收与普通命中 | `ItemActionDynamic.hitTarget` 同时引用 `harvestOnCompletion` 和 `GameUtils.HarvestOnAttack`；`harvestOnCompletion` 是迭代器，需单独验收完成阶段。原版 `checkHarvesting` 也调用 `ItemActionAttack.Hit`。 | 命中和检测不能当专服已成功回收，死亡只登记标识。 |
| 原版库存写入 | `GameUtils.collectHarvestedItem` 调用玩家库存 AddItem，并存在 ItemDropServer 路径；`PlayerDataFile.Save` 经 `Write` 序列化物品。 | 没有证据表明原版入包与独立账本收据同一次持久提交。不要用「先给再记」或掉地作为补救。 |

423 个相关范围内的方法通过 IL 元数据解析，其中 208 个含审核目标，0 个解析错误。256 组宿主门禁条件逐一检查；SQLite 原型重开、竞争、失败回滚和收据去重测试通过。现仍**禁止**专服自动发放：需要一次正常采集、一次新鲜僵尸回收、两人并发／重启、背包满等真实条件证明尸体身份与物品到账一致。

下一步可独立完成：在钉定的原版配置上验证自有特长进度与客户端书页映射，验证读书不写原版其他特长，复核迭代器 MoveNext 的完成与失败分支；无上述运行验证时不发布声称可回收的版本。
