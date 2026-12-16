# 第七卷：V3.5.0 原版命中验证
[Windows CI 49705053722](https://github.com/aa1246/7DaysToDie-BladeForge/actions/runs/49705053722) 已对锁定的 Valve Windows V3.5.0（build 27247313）编译未注册观察器，并核对真实程序集方法。
 
- ItemActionDynamic.hitTarget(_actionData, hitInfo, _isGrazingHit) 的偏移 1267 调用 ItemActionAttack.Hit，后者保留 _isGrazingHit 和 _forceNoDamage；不可只拿头部/动画名称判断实际有效命中。
- 在同一 ItemActionAttack.Hit 内，静态可见 3382 是 ServerNetSendRangeCheckedDamage，3407 是 Entity.DamageEntity。两处相邻但 **不是连续运行证明**。不跨两条路径重复加伤；先在隔离单机验证唯一目标、出招编号、原生直接伤害调用和终态。
- 原生 FireEvent 既可在直接伤害之前，也可在之后出现，故不能用任一事件都当作已造成伤害。一次试验要同时覆盖空挥、擦中次目标、轻/重击、原生无伤结果、持续掉血、换目标和退出重进；不接用户电脑或正式服务器。
- 当前观察器只给本地测试拥有者产生观察编号。未验证同一动作数据对象的实际重入与复用时序，不能用其编号独立发放加成。未注册、未发布 ZIP、未实测。
