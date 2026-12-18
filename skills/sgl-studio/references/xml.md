# 工程 XML、变量、事件与表达式

## 先把最小工程跑通

下面是完整文件，保存为新目录下的 UTF-8 project.xml。适用于独立练习。修改已有工程只合并所需节点，保留原有资源、任务、样式与回调。

~~~xml
<Project name="电量联动">
  <Display width="480" height="272" colorDepth="16" bufferLines="8" buffers="1"/>
  <Variables>
    <Variable name="soc" type="uint8" value="72" min="0" max="100"/>
    <Variable name="delta" type="int32" value="0"/>
    <Variable name="enabled" type="bool" value="true"/>
  </Variables>
  <Screens startup="home">
    <Screen id="home" bg="#101A29">
      <Label id="reading" x="24" y="18" width="200" height="44" bind="soc" format="SOC  %d%%" color="#FFFFFF"/>
      <Label id="change" x="242" y="18" width="200" height="44" bind="delta" format="Delta  %d" color="#69C6FF"/>
      <Progress id="bar" x="30" y="78" width="420" height="14" bind="soc" color="#50DEC0" bg="#28405B"/>
      <Slider id="adjust" x="30" y="114" width="420" height="36" min="0" max="100" bind="soc" mode="TwoWay">
        <Event type="valueChanged"><Set variable="delta" value="{eventValue - eventPrevious}"/></Event>
      </Slider>
      <Switch id="allow" x="46" y="190" width="70" height="34" bind="enabled" mode="TwoWay"/>
      <Button id="plus" x="246" y="180" width="190" height="54" text="+5" enabled="{enabled}">
        <Event type="clicked"><Increment variable="soc" value="5"/></Event>
      </Button>
    </Screen>
  </Screens>
</Project>
~~~

从 72 开始，`--input adjust=42 --click plus` 后 soc=47、delta=-30。直接 `--set soc=42` 后 delta 仍为 0。分别测最小值、最大值、重复输入同一值、从另一页返回和仿真重置。

## 文档结构

- 根是 Project，工程名用 name。Display、Fonts、Images、Variables、Timers、Animations、Styles、Components、Theme、Screens 等分区各自最多一次。需要新增变量时找已有 Variables，不能在文尾再造一个同名分区。
- Display 设置逻辑像素，宽高各 1 至 4096；色深用 8、16、24、32。已有工程保留 rotation、swap、heap、cache、filesystem、bufferLines、buffers、flashKiB、ramKiB 和触摸字段。逐项查 hardware.json。
- 至少一页，startup 指向存在的页面。id 和变量名用英文字母开头，后接字母、数字或下划线，总长不超过 63，避免 C 关键字、true、false、NULL。标识符区分大小写。中文写入 title、text、name 中的工程名等人读字段。不同页可有同名控件，同页包括所有后代和组件展开结果不可重名。
- XML 属性中的 & 写成 `&amp;`，小于号写 `&lt;`，双引号写 `&quot;`。不要使用 DTD。完整工程和控件片段严格区分。包含模板占位符时在 PowerShell 使用单引号 here-string 防止美元符号被替换。
- 通常先声明资源和变量，再添加使用它们的对象。使用 XML 解析器定位父页、节点和属性。不要假设改 id 会自动改事件、Start、Stop、动画 target、相对定位、外部引用或用户代码。

## 数据模型和输入

| 变量类型 | 初值和范围 | 使用场景 |
|---|---|---|
| bool | true/false 或 1/0，范围 0 至 1 | Switch、Checkbox、显隐条件 |
| uint8 | 0 至 255 | 百分比、短列表下标 |
| uint16 | 0 至 65535 | 功率、电压、计数 |
| int32 | -2147483648 至 2147483647 | 温差、带符号定点 |
| string | UTF-8 字节数必须小于 capacity，容量 2 至 4096，默认 128 | 状态、故障文案、动态 Label |
| array | 1 至 1024 个逗号分隔的有符号 32 位整数 | 固定长度采样表，按下标读取或写入 |

整数可用 min、max 收窄范围，初值在范围内，运行写入超限会限制在边界。数组长度由初始化确定。string 应给结束零留 1 字节，例如三个常用汉字通常需要 9 字节再加 1。工程初值来自 Variable.value。仿真变量、客户 C 变量和掉电保存是不同需求。

- 单向用 `bind="soc"`。OneWay 默认只读。Label 可显示数字、布尔和字符串。数组元素用 expr。控件绑定后由对应变量提供值，避免同时维护相互冲突的 value。
- 双向用 `bind="soc" mode="TwoWay"`。支持 Slider、Switch、Checkbox、Stepper、TabView、Dropdown、Roller、NumberKeyboard。Switch 和 Checkbox 使用 bool；其他按数值设置，列表从 0 开始。TextEdit 不能直接 TwoWay 绑定 string。
- Slider、Progress、Arc、Chart 范围下限不小于 0，上限最多 65535，max 大于 min。负温度可在数据模型保留 int32，以 Label 直接显示，曲线另用平移过的非负量。滑块实际按 0 至 100 级映射，大量程可能量化。精密设定可用步进器并验证实机输入。
- 数字标签只放一个 %d 或 %u，字面百分号用 %% 。例如 `format="%d%%"`。decimals 为 0 至 6，334 配 decimals="1" 显示 33.4。不要用 %.1f、%02d 或多个转换占位。两个值可拆成两个标签，或由固件预格式化成一个 string 并补齐 charset。

## 变量表达式

以下是 PowerLab 的页面片段，依赖其变量及字体。复制后确认同页 id 不冲突。

~~~xml
<Label id="headroom" width="140" height="32" expr="{limit - temp}" decimals="1" color="{temp > limit ? '#FF916C' : '#48E4C1'}"/>
<Label id="cellMv" y="40" width="140" height="32" expr="{cells[index]}" format="%d mV"/>
<Label id="notice" y="80" width="180" height="32" font="body" bind="status" visible="{enabled &amp;&amp; temp > limit}"/>
~~~

`{...}` 在运行期求值，`${...}` 在组件展开时替换。整数算术、逻辑、比较、条件运算、数组访问按校验器支持范围使用。除零和越界读返回 0，动态越界写忽略，不能用返回的 0 判定数据一定有效。避免用溢出或除零作为业务逻辑。常见动态字段有 visible、x、y、imageIndex、Label.expr 和部分控件的 color、bg。不要任意给 Screen、扩展控件配色或 Chart.color 填公式。状态配色另看 design.md。

## 事件、参数和动作

Event 放在具体控件内。页面首次进入和切出用 OnEnter、OnLeave。Timer、Animation 的动作直接置于任务节点内。按文档顺序执行，动作内部不可再嵌套动作。一般把必要写值放在导航前，避免跳转后依赖旧页面对象。

| 来源 | type |
|---|---|
| 点击、按下、松开、长按 | clicked、pressed、released、longPressed、longClicked |
| 移动、滑动 | motion、moveLeft、moveRight、moveUp、moveDown |
| 焦点与按键 | focused、unfocused、keyUp、keyDown、keyLeft、keyRight、keyEsc、keyCancel |
| 绘制与销毁 | drawInit、drawMain、destroyed |
| 用户实际回写变化 | valueChanged |

声明事件不保证真实驱动派发。触摸长按通常按住至少 500 ms、未明显移动、松开时触发 longClicked。longPressed 需要事件源派发。绘制事件避免更改会引起自身反复刷新的属性。valueChanged 必须 TwoWay，先写回，值真实变化才执行。eventValue 和 eventPrevious 是该事件内的新旧值，不能拿来当普通变量名。程序 ui_set_* 改值不会反向触发用户操作。

| 动作 XML | 检查 |
|---|---|
| `<Set variable="temp" value="324"/>` | 数字可改成表达式 |
| `<Increment variable="count" value="-1"/>` | 数值加减，bool 不适用 |
| `<Toggle variable="enabled"/>` | 仅 bool，避免和自动回写相抵消 |
| `<Set variable="records" index="0" value="{eventValue}"/>` | valueChanged 中写数组，索引从 0 开始 |
| `<Set variable="status" from="saved"/>` | 两个 string，容量不足保留原值，不再加 value |
| `<Show target="notice"/>`、`<Hide target="notice"/>` | 本页控件 id |
| `<Start target="sample"/>`、`<Stop target="sample"/>` | 任务 id，详见 tasks.md |
| `<Navigate target="setup"/>`、`<Push target="setup"/>`、`<Back/>`、`<Home/>` | 详见 features.md，进出页动作禁止再导航 |
| `<Call function="save_limit"/>` | 客户补函数实现，名称不能用 main、ui_ 或 sgl_ 开头的保留形式 |

要增加一个新的持久化开关，先声明 bool，再放 TwoWay Switch，按需在 valueChanged 里 Call，固件实现保存、失败处理和开机恢复。桌面验证事件路径和参数，实际持久化要经过掉电重启测试。
