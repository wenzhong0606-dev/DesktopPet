# M6-2 模块化比熊角色制作与运行时技术方案

状态：设计基线已建立；正式模型生成前仍需人工审核三视图和绑定预研  
分支策略：只允许直接提交现有 main，禁止创建分支  
基线规格：`docs/M6_CHARACTER_ASSET_SPEC.md`

## 1. 产品方向

角色是可换装、可表情、可动作的模块化四足桌宠。基础本体独立存在；衣服、鞋子、帽子、项圈、蝴蝶结、铃铛、背包等均为独立装备。装备卸载后本体必须完整自然。身体动作、面部动作、装备动作由同一角色表现层协调。

## 2. 资产边界

### Base Character
- 一个完整基础比熊本体 GLB：自然毛发覆盖、四足网格、骨架、眼球/眼睑/下颌/舌头结构、基础材质。
- Base 不含衣服、鞋、项圈、蝴蝶结、铃铛、草莓、帽子等穿戴物。
- Base 负责唯一角色骨架、表情控制器、标准挂载节点和默认材质。

### Wearables
- 每件衣服是独立 skinned mesh 资产；绑定到角色骨架。
- 服装资产声明兼容 skeletonId / skeletonVersion、槽位、覆盖区域、互斥规则和动作穿插测试状态。
- 四只鞋可以分别作为 rigid accessory，也可以作为套装，但必须有 FL/FR/HL/HR 四个独立挂载定义。
- 帽子、眼镜、蝴蝶结、铃铛、项圈等刚性配件使用 Head/Ear/Neck/Chest/Back/Tail/Paw socket。
- 独立 GLB 装备加载时，必须绑定到场景中唯一的角色骨架，不能留下两套彼此不联动的 skeleton。
- 骨架兼容检查至少覆盖层级、bind pose、inverse bind matrices、坐标系、单位、骨骼朝向和权重索引，不能只比较骨骼名称。
- 换装只加载/卸载对应装备，不重新生成/替换基础小狗，不重置动作状态。
- 每件装备有独立资源 ID、缩略图、槽位、骨架兼容信息、材质和版本；同槽位装备需有互斥/叠穿规则。

## 3. 运行时对象

- CharacterInstance：拥有 Base、唯一 Skeleton、AnimationController、FaceController、EquipmentManager。
- EquipmentManager：按槽位异步加载/卸载装备，维护互斥和组合规则；不得重置动画时间或面部状态。
- AnimationController：控制 Idle/Walk/Happy/Sleep/Curious 及过渡。
- FaceController：控制 Blink、EyeLook、Squint、Smile、JawOpen、TongueOut 等通道，按状态优先级融合权重。
- SocketAttachment：刚性配饰绑定到骨骼节点，禁止长期依赖模型节点数组下标。
- 卸载资源时释放 GPU buffers、textures、materials 和 observers；重复换装验证无资源泄漏。

## 4. 标准骨架 v1

建议逻辑层级：

```text
Root
└── Pelvis
    ├── Spine -> Chest -> Neck -> Head
    │   ├── Jaw
    │   ├── Eye.L / Eye.R
    │   ├── Ear.L / Ear.R
    ├── Tail.01 -> Tail.02 -> Tail.03
    ├── FrontLeg.L.Upper -> FrontLeg.L.Lower -> FrontPaw.L
    ├── FrontLeg.R.Upper -> FrontLeg.R.Lower -> FrontPaw.R
    ├── HindLeg.L.Upper -> HindLeg.L.Lower -> HindPaw.L
    └── HindLeg.R.Upper -> HindLeg.R.Lower -> HindPaw.R
```

该层级是逻辑基线，最终犬类关节轴向和四足步态需在 Blender 中校正。另建非变形挂载节点：Socket.Head、Socket.Ear.L/R、Socket.Neck、Socket.Chest、Socket.Back、Socket.Tail、Socket.Paw.FL/FR/HL/HR。眼球独立旋转；眼睑使用 Morph Target 或辅助骨；Jaw 控制下颌；舌头独立网格/骨骼。

## 5. 面部控制

建议 Morph Targets：Blink（可拆 Blink.L/R）、Squint、Smile、JawOpen、TongueOut。节点：Eye.L/Eye.R 独立旋转提供 LookX/LookY；Jaw 控制下颌；Tongue 控制舌头。

状态优先级：
1. Sleep：闭眼锁定，禁用随机眨眼；嘴部放松。
2. Happy：Smile/Squint 覆盖 Idle 默认脸，可选 TongueOut。
3. Interaction/Curious：EyeLook 跟随目标，允许短暂眨眼。
4. Idle：低频随机 Blink 和轻微视线变化。
5. Walk：限制夸张表情，头眼保持稳定。

所有通道平滑插值和权重合成，禁止多个 clip 争夺同一 morph 权重。首版不承诺音素级 lip-sync，但保留 Jaw/Mouth/Tongue API。

## 6. 动画基线

- Idle：呼吸、重心变化、尾巴摆动、耳朵微动、随机眨眼和视线变化。
- Walk：四足步态，检查脚掌接地、步频、身体振幅、裙摆和配饰跟随。
- Happy：前身抬起或小跳、缓冲落地、微笑/眯眼。
- Sleep：趴卧或蜷卧、缓慢呼吸、闭眼、嘴部放松。
- Curious：歪头、抬头、视线追踪、睁眼关注。

每个动作需定义进入/退出时长、循环区间和优先级；装备动作穿插属于动画验收。

## 7. 设计参考资产与使用限制

已生成并成功完成以下图像设计任务：
- 原始穿衣角色转面参考：Meshy task `01a23026-8448-721d-b276-262c0551bf23`，12 Credits。
- 无衣基础比熊三视图：Meshy task `01a23032-ab50-7249-ad45-25a73a9a7ec0`，12 Credits。
- 独立服装及配饰参考：Meshy task `01a23036-eadf-70a4-85ab-db3fe5dcafb3`，12 Credits，SUCCEEDED。

这些是概念参考，不是精确扫描或可直接绑定的模型。原图被裙子遮挡的腹部、臀部、腿根和背部结构属于生成式补全内容，必须人工审查。服装参考需要检查裙子正侧背结构、腹部开口、四肢活动空间，以及蝴蝶结/草莓/铃铛是否可独立拆卸。不能因为生成成功就自动批准为几何生成输入。

## 8. 项目运行时与 CI 现状（源码核查）

- App 是 .NET 10 WPF + WebView2，当前 WebView2 NuGet 版本为 1.0.4370.26。
- `BichonDesktopPet.App.csproj` 通过 `Content Include="..\\..\\assets\\**\\*.*"` 将 assets 递归复制到输出目录；这为本地 JS Loader 和 GLB 资源打包提供了现成基础。
- 仓库当前没有 package.json / npm lockfile；尚未引入 Babylon.js 或打包器。
- `assets/3d/viewer.js` 是受限 WebGL2 子集：支持基础 POSITION/NORMAL 网格、节点变换和首条动画的 LINEAR TRS 通道；不支持图像纹理、完整 PBR、skins、morph targets、稀疏 accessor、非三角 primitive、非 LINEAR 插值和必需扩展。
- `docs/M6_1C_LOADER_COMPARISON.md` 已将 Babylon.js + glTF Loader 设为候选，尚未批准生产采用。
- Windows CI 目前运行 Node 22 对 viewer.js 语法检查和 GLB validator，然后执行 .NET 10 restore/build/test。CI 尚未验证 Babylon bundling、真实 skinned/morph fixture 或 WebView2 离线加载。
- 因此后续若引入 Babylon，需新增锁定版本、lockfile、依赖许可证/完整性、国内镜像可复现安装、bundle 输出、离线 fixture 和自动化测试；运行时不得访问外网。

## 9. 生成额度与质量闸门

最近一次 Meshy 余额查询为 49 Credits。三项参考设计任务各 12 Credits，合计已消耗 36 Credits（原始穿衣转面、无衣本体三视图、独立服装参考）。

后续原则：
1. 先人工审查本体和服装参考，不因任务成功自动批准。
2. 不同时生成 Base 和 Wearable；先冻结 Base 概念，再只生成一次无纹理 Base 几何。
3. 生成前复核实际价格、模型、polycount 和输入图；不得假设 AI 自动提供正确四足骨架。
4. Base 几何通过比例、四足、关节变形、面部结构、拓扑检查后才制作纹理。
5. 再制作独立服装模型，验证共享骨架和动作穿插后才做纹理。
6. 首轮失败不自动重试；须说明失败分类、修正输入、增量费用，等待用户授权。
7. 当前价格表中 image-to-3D untextured 为 20 Credits；meshy-t2.5 几何默认价格表显示 5 Credits，但需以正式提交时模型与参数的实时报价为准。不可把某个模型的价格套用到另一个模型/接口。

## 10. Babylon.js Loader 验证门槛

Babylon.js + glTF Loader 仍是候选，批准前必须：
- 固定 `@babylonjs/core` 与 `@babylonjs/loaders` 精确版本并保存 lockfile。
- 记录 npm 包完整性哈希、许可证和依赖树。
- 通过国内 registry mirror 或离线缓存完成可复现构建。
- 将 JS/CSS/字体全部本地打包；运行时不得访问 CDN、远程模型或外部字体。
- 建立包含 PBR 纹理、四足 skin、多动画、morph weights 的 GLB fixture。
- 验证 WebView2 虚拟主机路径、CORS/MIME、资源加载、页面生命周期和 GPU 资源释放。
- 在用户实际 Windows 机器测量冷启动、稳定 FPS、CPU/GPU、工作集、draw calls、triangles。
- 对比当前预览器，只有离线、稳定性和性能均过关才替换正式 3D 预览路径。

## 11. 当前状态与用户验收记录

- 用户已确认无衣本体三视图和独立服装参考在视觉上没有问题；该确认仅代表概念外观通过，不代表拓扑、骨骼、面部控制或动画验收通过。
- 三组角色/服装设计参考图均已生成；Meshy 余额在首次 Base 几何生成前为 49 Credits。
- 已启动并成功完成第一次 Base 无纹理几何：Meshy task `01a2303c-4d2f-755c-83f0-4386a06d786d`，模型 meshy-t2.5 Smart Topology，目标 20,000 triangles，实际模型尺寸元数据约 0.950 × 0.382 × 0.310（Meshy 单位），状态 SUCCEEDED，texturable=true，textured=false。该成功只证明几何任务完成，不代表模型满足四足绑定/换装/面部动画要求。
- 本次 Base 几何消耗 5 Credits；最近一次余额复核为 44 Credits。
- 最新文档提交 `cca517d` 的 Windows CI 已完成并通过；该 CI 只验证当前项目已有检查项，不代表新 GLB 已通过项目 validator。
- 模块化本体/装备边界、四足骨架逻辑、面部通道、动画优先级已明确。
- 尚未制作纹理、骨骼动画或服装几何；尚未引入 Babylon.js；未修改生产代码。
- 已尝试通过 Meshy 下载 Base GLB（任务 `01a2303c-4d2f-755c-83f0-4386a06d786d`），但当前 Meshy 账户/套餐返回 `Please upgrade plan to download models`。因此目前只能在 Meshy Studio 内查看模型，不能取得本地 GLB 文件进行网格、UV、拓扑和 Blender Rig 检查；不能将任务 SUCCEEDED 等同于模型验收通过。
- 当前余额 44 Credits；不继续纹理或服装生成，以免在模型文件无法导出检查时继续消耗额度。
- 下一步阻塞项是取得 Base GLB 下载权限/文件。拿到文件后再检查四肢是否分离、拓扑是否适合关节变形、头部/耳朵/眼睛/嘴部结构、尾巴、法线/UV/材质与实际三角面数；再用 Blender 验证四足 Rig 与 GLB 往返导出。未通过前不启动纹理或服装生成。
