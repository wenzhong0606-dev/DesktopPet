# M6-2 模块化比熊角色制作与运行时技术方案

状态：方案基线；尚未进入正式模型生成与生产代码实现  
分支策略：只允许直接提交现有 main，禁止创建分支  
基线规格：`docs/M6_CHARACTER_ASSET_SPEC.md`

## 1. 本轮确认的产品方向

角色必须是可换装、可表情、可动作的模块化四足桌宠。基础本体独立存在；衣服、鞋子、帽子、项圈、蝴蝶结、铃铛、背包等均为独立装备。装备卸载后本体必须完整自然。身体动作、面部动作、装备动作由同一角色表现层协调。

## 2. 资产包与运行时对象边界

建议将“逻辑独立”与“物理文件数量”分开：开发源资产保持模块化；发布时可按加载效率打包，但不得把穿戴物烘焙进本体网格。

### Base Character
- 一个完整基础比熊本体 GLB：自然毛发覆盖、四足网格、骨架、眼球/眼睑/下颌/舌头结构、基础材质。
- Base 不含衣服、鞋、项圈、蝴蝶结、铃铛、草莓、帽子等穿戴物。
- Base 负责唯一角色骨架、表情控制器、标准挂载节点和默认材质。

### Wearable
- 每件衣服是独立 skinned mesh 资产；绑定到角色骨架。
- 服装资产必须声明兼容 skeletonId / skeletonVersion、槽位、覆盖区域、互斥规则和动作穿插测试状态。
- 四只鞋可作为四个独立 rigid accessory，也可作为一个 footwear 套装资产，但必须有 FL/FR/HL/HR 四个独立挂载定义。
- 帽子、眼镜、蝴蝶结、铃铛、项圈等刚性配件使用 head/ear/neck/chest/back/tail 等 socket。
- 服装若使用独立 GLB，导入时应将蒙皮网格绑定到场景中唯一的角色骨架，不能留下两套彼此不联动的 skeleton。
- 共享骨架的兼容检查不能只比骨骼名称；至少检查骨骼层级、bind pose、inverse bind matrices、坐标系、单位、骨骼朝向和权重索引。

### Runtime
- CharacterInstance：拥有 Base、唯一 Skeleton、AnimationController、FaceController、EquipmentManager。
- EquipmentManager：按槽位异步加载/卸载装备，维护互斥和组合规则；不得重置角色动画时间或面部状态。
- AnimationController：控制 Idle/Walk/Happy/Sleep/Curious 及动作过渡。
- FaceController：控制 Blink、EyeLook、Squint、Smile、JawOpen、TongueOut 等通道；按状态优先级融合权重。
- SocketAttachment：将刚性配饰绑定到骨骼节点，避免使用模型节点数组下标作为长期 ID。
- 资源卸载时释放 GPU buffers、textures、materials 和 observers；重复换装必须验证无资源泄漏。

## 3. 标准骨架 v1

骨骼命名和层级在首次正式绑定前冻结，建议如下：

```text
Root
└── Pelvis
    ├── Spine
    │   └── Chest
    │       └── Neck
    │           └── Head
    │               ├── Jaw
    │               ├── Eye.L
    │               ├── Eye.R
    │               ├── Ear.L
    │               └── Ear.R
    ├── Tail.01
    │   └── Tail.02
    │       └── Tail.03
    ├── FrontLeg.L.Upper
    │   └── FrontLeg.L.Lower
    │       └── FrontPaw.L
    ├── FrontLeg.R.Upper
    │   └── FrontLeg.R.Lower
    │       └── FrontPaw.R
    ├── HindLeg.L.Upper
    │   └── HindLeg.L.Lower
    │       └── HindPaw.L
    └── HindLeg.R.Upper
        └── HindLeg.R.Lower
            └── HindPaw.R
```

备注：
- 这是逻辑骨架基线；最终犬类关节轴向与四足步态需在 Blender 中通过实际姿态校正。
- 额外建立非变形挂载节点：Socket.Head、Socket.Ear.L/R、Socket.Neck、Socket.Chest、Socket.Back、Socket.Tail、Socket.Paw.FL/FR/HL/HR。
- 眼球可独立旋转；眼睑建议 Morph Target 或辅助骨；Jaw 控制下颌；舌头独立网格或骨骼。
- 不以人形 A/T Pose 或 Meshy humanoid auto-rigging 作为四足方案。

## 4. 面部控制通道与优先级

建议 Morph Target：
- Blink：双眼闭合；可选 Blink.L / Blink.R。
- Squint：开心眯眼。
- Smile：轻微嘴角变化。
- JawOpen：嘴部张开辅助形变。
- TongueOut：舌头伸出/收回，可用独立舌头网格加权重控制。

建议节点：
- Eye.L / Eye.R 独立眼球旋转，提供 LookX/LookY 控制。
- Jaw 骨骼控制下颌开合。
- Tongue 节点控制舌头位置/显示。

控制优先级：
1. Sleep：闭眼状态锁定，禁用随机眨眼；嘴部进入放松状态。
2. Happy：Smile/Squint 可覆盖 Idle 默认脸；可选 TongueOut。
3. Interaction/Curious：EyeLook 跟随交互目标，允许短暂眨眼。
4. Idle：低频随机 Blink，轻微视线变化，避免过于频繁。
5. Walk：眼球和头部保持稳定，限制夸张表情。

所有通道使用平滑插值和明确权重合成，禁止多个动画 clip 直接争夺同一 morph 权重。

首版不承诺音素级 lip-sync；保留 Jaw/Mouth/Tongue API 供后续语音功能接入。

## 5. 动画内容基线

- Idle：身体呼吸、轻微重心变化、尾巴摆动、耳朵微动；随机眨眼和视线变化。
- Walk：四足步态，检查脚掌接地、步频、身体上下振幅、裙摆和配饰跟随。
- Happy：前身抬起或小跳，缓冲落地，微笑/眯眼。
- Sleep：趴卧或蜷卧、缓慢呼吸、闭眼、嘴部放松。
- Curious：头部歪斜、抬头、视线追踪，配合睁眼关注。

动画需要明确进入/退出时长、循环区间和优先级；装备动作穿插属于动画验收的一部分。

## 6. 三视图参考图的使用限制

- 生成的无衣本体三视图是概念设计参考，不是精确扫描，也不能保证侧背面与原始 PNG 完全一致。
- 原图被裙子遮挡的腹部、臀部、腿根和背部结构属于生成式补全内容，必须人工审查。
- 只有确认本体轮廓、头身比例、四足完整性、尾巴位置和未穿衣状态可接受后，才可将其用于几何生成。
- 现有穿衣转面图不能作为模块化 Base 的唯一建模输入。
- 首套粉白格纹裙应单独制作装备参考，明确裙身、蕾丝、胸前蝴蝶结/浆果/铃铛的独立结构和挂载关系。

## 7. 生成额度与质量闸门

当前 Meshy 余额最近一次复核为 61 Credits。已完成两张图像设计参考：穿衣转面图 12 Credits、无衣本体转面图 12 Credits；本轮合计已消耗 24 Credits。

后续原则：
1. 不因图片任务成功就自动批准模型输入；必须人工审查。
2. 不同时生成 Base 和 Wearable 的 3D 模型；先完成并冻结 Base 概念，再生成一次无纹理 Base 几何。
3. 几何任务使用适合可绑定角色的 smart topology 路线，提交前复核确切报价、面数目标和输入图；不得假定 AI 自动给出正确四足骨架。
4. Base 几何通过拓扑、比例、四足、关节和面部结构验收后，再决定纹理任务。
5. 服装模型作为独立任务，先验证裙子是否可独立绑定/穿脱，再消耗纹理额度。
6. 每个付费任务只做一次首轮；失败后必须给出失败分类、具体修正输入和增量费用，等待用户授权。
7. 不预留/暗示固定 5 Credits 就能完成所有模块化几何；以实时工具报价为准。

## 8. Babylon.js Loader 验证门槛

当前 App 是 .NET 10 WPF + WebView2；项目通过 csproj 将 assets 复制到输出目录。当前 viewer.js 是受限 WebGL2 自研子集，不能承载正式角色所需的 PBR、纹理、skins、morph targets 和多动画。

Babylon.js + glTF Loader 仅作为候选。批准前必须：
- 固定 `@babylonjs/core` 与 `@babylonjs/loaders` 精确版本并保存 lockfile。
- 记录 npm 包完整性哈希、许可证和依赖树；避免把 npm 依赖误认为只有两个包。
- 通过可用的国内 registry mirror 或离线缓存完成可复现构建。
- 将所需 JS/CSS/字体等全部本地打包；运行时网络面板不得出现外部请求。
- 建立包含 PBR 纹理、四足 skin、多动画、morph weights 的 fixture。
- 验证 WebView2 虚拟主机路径、CORS/MIME、资源加载、页面生命周期和 GPU 资源释放。
- 在用户实际 Windows 机器测量冷启动、稳定 FPS、CPU/GPU、工作集、draw calls、triangles；不得用 JS 提交时间冒充 GPU 时间。
- 对比当前预览器，只有离线、稳定性和性能均过关才替换正式 3D 预览路径。

## 9. 当前进度

- 已完成原始穿衣角色转面参考图任务，Meshy task `01a23026-8448-721d-b276-262c0551bf23`，12 Credits。
- 已完成无衣基础比熊三视图任务，Meshy task `01a23032-ab50-7249-ad45-25a73a9a7ec0`，12 Credits，SUCCEEDED；必须先人工审查。
- 最近一次 Meshy 余额查询：61 Credits。
- 已明确模块化本体/装备边界、四足骨架逻辑、面部通道、动画优先级和 Loader 验证门槛。
- 尚未生成任何正式 3D 几何、纹理或骨骼动画。
- 尚未修改生产代码；仅增加设计与验收文档。
