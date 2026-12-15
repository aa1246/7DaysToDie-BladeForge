# 第 5 卷原版证据（非发布）

[第一次 Windows 运行 49649358105](https://github.com/aa1246/7DaysToDie-BladeForge/actions/runs/49649358105) 对照 Valve V3.5.0：1600 组来源/效果矩阵及五组边界通过。报告 SHA-256: 9e9a7e89c7b96022165bd69f1440cbfef950026ebacc04bfb230babf489e8a07。

- 原版数据确有 onSelfKilledOther + ModifyStats，但不能仅用触发名假定直接近战或服务器权限。
- 原版 EntityAlive.DamageEntity 有 WorldBase.IsRemote 检查和网络包；伤害回放亦可走 ProcessDamageResponse，ClientKill 会设置死亡并处理服务器击杀经验和队友共享。不能把通用死亡/客户端回调当成独立可信的击杀事件。
- GetMaxStamina 和 Stamina 属性有原版接点；新增独立连接样本只针对游戏主机的本地主玩家，并以原版上限约束，不对专服远端玩家写状态。从未启动实际游戏，未证明客户端体力同步或完成击杀来源接入。这是原型，未启用。

## 第二次实证与下一条分界线

[Windows run 49649846414](https://github.com/aa1246/7DaysToDie-BladeForge/actions/runs/49649846414) 使用 Steam 正式清单和原版 DLL 成功编译本机主玩家体力接点，锁定源码 4599e1b4da25ae4e2892b7d1abe0731d6a81b061。1600 个命中来源/授权组合、五组并发与冷却边界、3603 个体力上限测试通过。校验摘要（只含报告，不是安装包）：ecff8d5367f75f98ff31c9225ac0c553968587424188ef03ccf3ecf8e22a5bca。

Stock progression 找到 21 条 onSelfKilledOther + ModifyStats(Stamina) 动作，包含近战技能先例。它们证明原版有击杀回体力机制，不能替代第 5 卷要求的最后一击类型和非组队共享验证。范围检查伤害包会在原版网络处理内重建伤害来源并调用 Entity.DamageEntity，而另一类伤害响应包走 ProcessDamageResponse。若此分界能提取证据，应从原版可信近战入口保留武器/命中因果上下文，并只在对应生命到死亡的同一传递链结算，不用当前手持物品、杀敌数、队友经验、通用 onSelfKilledOther 或任何新增发奖数据包推断。专服远端玩家的体力同步这轮未证明。

目前无生产钩子指向这些代码，未启用第 5 卷，未接个人设备或进入游戏。

## 最后一击的静态链与待测分界

[Windows run 49665477181](https://github.com/aa1246/7DaysToDie-BladeForge/actions/runs/49665477181) 复核锁定的 V3.5.0 引用，源码 2278f6adf1c9bf52106a32860a53ca2d20a59484，报告摘要 sha256:9236ed62c8f5146cd5b69a6f4d7440b78c4fb2f3ebeefc391e904234d2420043。对真实构建的只读审计确认 ItemActionDynamic.hitTarget → ItemActionAttack.Hit → Entity.DamageEntity，以及 EntityAlive 的本地伤害 → 本地响应 → ClientKill → SetDead 链；范围检查包可走 DamageEntity，而常规伤害响应包另走 ProcessDamageResponse。链条存在不等于同一次命中一定同步传递同一个 DamageSource，也不证明读书或体力联机同步。

因果隔离代码通过 8192 种组合，另验证重复回调、跨线程、异常和未同步完成一律不认，没有绑任何实际回调。判定需要实际游戏在隔离存档按 [最后一击验收](QA-last-hit.md) 观察生命到死亡时的原始来源、丧尸目标、所有者和时序。未经现场证据，本插件不注册奖励，不发安装包，不改正式整合。后续不重复刷静态核验。
