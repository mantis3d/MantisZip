using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;

namespace MantisZip.UI.Avalonia.Controls;

/// <summary>
/// 统计卡的过滤档位（仅列表档的可点卡使用，方案 §2.9）。
/// 完整档的只读展示卡把 <see cref="StatCard.Filter"/> 留为 <see cref="None"/>。
/// </summary>
public enum StatCardFilter
{
    /// <summary>不是过滤卡（只读展示卡）。</summary>
    None = 0,

    /// <summary>已完成。</summary>
    Completed,

    /// <summary>Skipped。</summary>
    Skipped,

    /// <summary>Failed。</summary>
    Failed,

    /// <summary>Overwritten。</summary>
    Overwritten,

    /// <summary>All。</summary>
    All,
}

/// <summary>
/// 进度窗统计卡（三行同构：图标+标题 / 数值 / 副值）。
///
/// 抽取动机（progress-stats-card-fill T10）：改造前 10 张卡在
/// <c>Dialogs/ProgressWindow.axaml</c> 里逐字复制，每块 28-31 行、共约 290 行，
/// <c>MinWidth="80"</c> 硬编码出现 10 次。改一处字号或卡宽要改 10 遍，
/// 「标准/详细档两行卡」与「完整档三行卡」也无法共用一套度量。
///
/// <para>
/// 继承 <see cref="Button"/>：列表档的可点过滤卡要复用同一套度量，只是变成可点击
/// （方案 §2.9 要求「尺寸与完整档完全一致」）。三行内容在构造函数里一次性搭好并绑到
/// 本类型的属性上 —— 不引入自定义 XAML 模板，避免「自定义 CLR 命名空间控件的模板选择器」
/// 这类编译期不确定性。
/// </para>
/// <para>
/// **度量全部在样式里**：本类型只挂类名（<c>cardStack</c> / <c>cardHead</c> /
/// <c>cardIcon</c> / <c>cardTitle</c> / <c>cardValue</c> / <c>cardSub</c>），字号与间距由
/// <c>ProgressWindow.axaml</c> 的 <c>Window.Styles</c> 用紧凑度资源设定 —— 满足规则 5
/// 「禁止硬编码间距/高度」，也让 T5 的四档字号调整只改一处。
/// </para>
/// <para>
/// 画刷解析：卡内四处前景色由资源键 + 破折号规则决定，属性值变化或主题切换时重算。
/// 「—」占位一律回落次要色（与原 <c>DashBrushConverter</c> 同语义，但不必在每个
/// 使用点重复写 Converter 与 ConverterParameter）。
/// </para>
/// </summary>
public class StatCard : Button
{
    /// <summary>破折号占位符（与 ViewModel 里各 *Size 属性的占位值一致）。</summary>
    private const string Dash = "—";

    /// <summary>是否已挂 <see cref="StyledElement.ActualThemeVariantChanged"/>。</summary>
    private bool _themeHooked;

    /// <inheritdoc/>
    protected override Type StyleKeyOverride => typeof(Button);

    // ── 输入属性 ──────────────────────────────────────────────

    /// <summary>行 1 左侧图标字形（emoji；字体缺字会渲染成残影，换图标需真机确认）。</summary>
    public static readonly StyledProperty<string> IconProperty =
        AvaloniaProperty.Register<StatCard, string>(nameof(Icon), string.Empty);

    /// <summary>行 1 右侧标题（已本地化的短标签，如「已处理」）。</summary>
    public static readonly StyledProperty<string> TitleProperty =
        AvaloniaProperty.Register<StatCard, string>(nameof(Title), string.Empty);

    /// <summary>行 2 数值（数量口径，如「742」）。</summary>
    public static readonly StyledProperty<string> ValueProperty =
        AvaloniaProperty.Register<StatCard, string>(nameof(Value), string.Empty);

    /// <summary>行 3 副值（大小口径，如「41.76 MB」）。空串 ⇒ 整行隐藏（退化成两行卡）。</summary>
    public static readonly StyledProperty<string> SubValueProperty =
        AvaloniaProperty.Register<StatCard, string>(nameof(SubValue), string.Empty);

    /// <summary>图标画刷资源键（null ⇒ 次要色）。</summary>
    public static readonly StyledProperty<string?> IconBrushKeyProperty =
        AvaloniaProperty.Register<StatCard, string?>(nameof(IconBrushKey));

    /// <summary>标题画刷资源键（null ⇒ 次要色）。</summary>
    public static readonly StyledProperty<string?> TitleBrushKeyProperty =
        AvaloniaProperty.Register<StatCard, string?>(nameof(TitleBrushKey));

    /// <summary>数值画刷资源键（null ⇒ 主色）。</summary>
    public static readonly StyledProperty<string?> ValueBrushKeyProperty =
        AvaloniaProperty.Register<StatCard, string?>(nameof(ValueBrushKey));

    /// <summary>副值画刷资源键（null ⇒ 次要色）。</summary>
    public static readonly StyledProperty<string?> SubValueBrushKeyProperty =
        AvaloniaProperty.Register<StatCard, string?>(nameof(SubValueBrushKey));

    /// <summary>过滤档位；非 <see cref="StatCardFilter.None"/> 时自动挂 <c>clickable</c> 类。</summary>
    public static readonly StyledProperty<StatCardFilter> FilterProperty =
        AvaloniaProperty.Register<StatCard, StatCardFilter>(nameof(Filter), StatCardFilter.None);

    /// <summary>是否为当前选中的过滤卡（宿主绑定，控制 <c>selected</c> 类点亮）。</summary>
    public static readonly StyledProperty<bool> IsFilterSelectedProperty =
        AvaloniaProperty.Register<StatCard, bool>(nameof(IsFilterSelected));

    // ── 输出属性（内部按主题解析，供文本块绑定）────────────────

    /// <summary>解析后的图标画刷。</summary>
    public static readonly StyledProperty<IBrush?> IconBrushProperty =
        AvaloniaProperty.Register<StatCard, IBrush?>(nameof(IconBrush));

    /// <summary>解析后的标题画刷。</summary>
    public static readonly StyledProperty<IBrush?> TitleBrushProperty =
        AvaloniaProperty.Register<StatCard, IBrush?>(nameof(TitleBrush));

    /// <summary>解析后的数值画刷。</summary>
    public static readonly StyledProperty<IBrush?> ValueBrushProperty =
        AvaloniaProperty.Register<StatCard, IBrush?>(nameof(ValueBrush));

    /// <summary>解析后的副值画刷。</summary>
    public static readonly StyledProperty<IBrush?> SubValueBrushProperty =
        AvaloniaProperty.Register<StatCard, IBrush?>(nameof(SubValueBrush));

    /// <summary>行 3 是否显示（副值为空/仅空白 ⇒ 隐藏，卡片自动退化成两行）。</summary>
    public static readonly StyledProperty<bool> IsSubValueVisibleProperty =
        AvaloniaProperty.Register<StatCard, bool>(nameof(IsSubValueVisible));

    public string Icon { get => GetValue(IconProperty); set => SetValue(IconProperty, value); }

    public string Title { get => GetValue(TitleProperty); set => SetValue(TitleProperty, value); }

    public string Value { get => GetValue(ValueProperty); set => SetValue(ValueProperty, value); }

    public string SubValue { get => GetValue(SubValueProperty); set => SetValue(SubValueProperty, value); }

    public string? IconBrushKey { get => GetValue(IconBrushKeyProperty); set => SetValue(IconBrushKeyProperty, value); }

    public string? TitleBrushKey { get => GetValue(TitleBrushKeyProperty); set => SetValue(TitleBrushKeyProperty, value); }

    public string? ValueBrushKey { get => GetValue(ValueBrushKeyProperty); set => SetValue(ValueBrushKeyProperty, value); }

    public string? SubValueBrushKey { get => GetValue(SubValueBrushKeyProperty); set => SetValue(SubValueBrushKeyProperty, value); }

    public StatCardFilter Filter { get => GetValue(FilterProperty); set => SetValue(FilterProperty, value); }

    public bool IsFilterSelected { get => GetValue(IsFilterSelectedProperty); set => SetValue(IsFilterSelectedProperty, value); }

    public IBrush? IconBrush { get => GetValue(IconBrushProperty); private set => SetValue(IconBrushProperty, value); }

    public IBrush? TitleBrush { get => GetValue(TitleBrushProperty); private set => SetValue(TitleBrushProperty, value); }

    public IBrush? ValueBrush { get => GetValue(ValueBrushProperty); private set => SetValue(ValueBrushProperty, value); }

    public IBrush? SubValueBrush { get => GetValue(SubValueBrushProperty); private set => SetValue(SubValueBrushProperty, value); }

    public bool IsSubValueVisible { get => GetValue(IsSubValueVisibleProperty); private set => SetValue(IsSubValueVisibleProperty, value); }

    /// <summary>构造：搭三行内容（图标+标题 / 数值 / 副值），全部绑到本类型的属性上。</summary>
    public StatCard()
    {
        Classes.Add("statCard");

        // 行 1：图标 + 标题横排居中（字号与间距由样式给）
        var iconText = new TextBlock { VerticalAlignment = VerticalAlignment.Center };
        iconText.Classes.Add("cardIcon");
        iconText.Bind(TextBlock.TextProperty, this.GetObservable(IconProperty));
        iconText.Bind(TextBlock.ForegroundProperty, this.GetObservable(IconBrushProperty));

        var titleText = new TextBlock { VerticalAlignment = VerticalAlignment.Center };
        titleText.Classes.Add("cardTitle");
        titleText.Bind(TextBlock.TextProperty, this.GetObservable(TitleProperty));
        titleText.Bind(TextBlock.ForegroundProperty, this.GetObservable(TitleBrushProperty));

        var headRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        headRow.Classes.Add("cardHead");
        headRow.Children.Add(iconText);
        headRow.Children.Add(titleText);

        // 行 2：数值（数量口径）
        var valueText = new TextBlock
        {
            FontWeight = FontWeight.SemiBold,
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        valueText.Classes.Add("cardValue");
        valueText.Bind(TextBlock.TextProperty, this.GetObservable(ValueProperty));
        valueText.Bind(TextBlock.ForegroundProperty, this.GetObservable(ValueBrushProperty));

        // 行 3：副值（大小口径）——空值整行隐藏，卡片自动变两行
        var subValueText = new TextBlock { HorizontalAlignment = HorizontalAlignment.Center };
        subValueText.Classes.Add("cardSub");
        subValueText.Bind(TextBlock.TextProperty, this.GetObservable(SubValueProperty));
        subValueText.Bind(TextBlock.ForegroundProperty, this.GetObservable(SubValueBrushProperty));
        subValueText.Bind(IsVisibleProperty, this.GetObservable(IsSubValueVisibleProperty));

        var root = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
        root.Classes.Add("cardStack");
        root.Children.Add(headRow);
        root.Children.Add(valueText);
        root.Children.Add(subValueText);

        Content = root;
        HorizontalContentAlignment = HorizontalAlignment.Center;
        VerticalContentAlignment = VerticalAlignment.Center;

        RefreshResolved();
    }

    /// <summary>
    /// 输入属性任一变化 ⇒ 重算画刷、可见性与类名。
    /// 走静态构造的 <c>Changed</c> 订阅而不是逐个 <c>partial</c> 回调：新增属性时只改一处。
    /// </summary>
    static StatCard()
    {
        IconProperty.Changed.AddClassHandler<StatCard>((c, _) => c.RefreshResolved());
        TitleProperty.Changed.AddClassHandler<StatCard>((c, _) => c.RefreshResolved());
        ValueProperty.Changed.AddClassHandler<StatCard>((c, _) => c.RefreshResolved());
        SubValueProperty.Changed.AddClassHandler<StatCard>((c, _) => c.RefreshResolved());
        IconBrushKeyProperty.Changed.AddClassHandler<StatCard>((c, _) => c.RefreshResolved());
        TitleBrushKeyProperty.Changed.AddClassHandler<StatCard>((c, _) => c.RefreshResolved());
        ValueBrushKeyProperty.Changed.AddClassHandler<StatCard>((c, _) => c.RefreshResolved());
        SubValueBrushKeyProperty.Changed.AddClassHandler<StatCard>((c, _) => c.RefreshResolved());
        FilterProperty.Changed.AddClassHandler<StatCard>((c, _) => c.RefreshResolved());
        IsFilterSelectedProperty.Changed.AddClassHandler<StatCard>((c, _) => c.RefreshResolved());
    }

    /// <inheritdoc/>
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        if (!_themeHooked)
        {
            ActualThemeVariantChanged += OnActualThemeVariantChanged;
            _themeHooked = true;
        }
        // 挂在视觉树上才知道真实主题；此前解析到的是默认（浅色）画刷
        RefreshResolved();
    }

    /// <inheritdoc/>
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        if (_themeHooked)
        {
            ActualThemeVariantChanged -= OnActualThemeVariantChanged;
            _themeHooked = false;
        }
        base.OnDetachedFromVisualTree(e);
    }

    private void OnActualThemeVariantChanged(object? sender, EventArgs e) => RefreshResolved();

    /// <summary>按当前主题重算四处画刷与两个类名标志。</summary>
    private void RefreshResolved()
    {
        var variant = ActualThemeVariant;

        // 行 1 图标/标题没有「数据占位」概念（标题恒有值），只按资源键解析
        IconBrush = Resolve(IconBrushKey, "ThemeTextSecondaryBrush", variant, isDash: false);
        TitleBrush = Resolve(TitleBrushKey, "ThemeTextSecondaryBrush", variant, isDash: false);

        // 行 2 / 行 3 是数据位：值为「—」时不再用强调色（绿/红/蓝都会误导），统一灰显
        ValueBrush = Resolve(ValueBrushKey, "ThemeTextPrimaryBrush", variant, IsDash(Value));
        SubValueBrush = Resolve(SubValueBrushKey, "ThemeTextSecondaryBrush", variant, IsDash(SubValue));

        IsSubValueVisible = !string.IsNullOrWhiteSpace(SubValue);

        // 类名驱动样式：只有过滤卡有 hover / 手型指针，点亮的卡才有强调色边框
        Classes.Set("clickable", Filter != StatCardFilter.None);
        Classes.Set("selected", Filter != StatCardFilter.None && IsFilterSelected);
    }

    /// <summary>
    /// 解析画刷。占位（<paramref name="isDash"/>）⇒ 直接次要色；
    /// 否则逐级回落：指定键 → 强调色 → 主色 → null（由父控件继承前景色）。
    /// 多一层兜底是为了让没挂主题资源的无头测试环境也不抛、不崩绑定。
    /// </summary>
    private static IBrush? Resolve(string? key, string emphasisKey, ThemeVariant variant, bool isDash)
    {
        if (isDash)
            return Lookup("ThemeTextSecondaryBrush", variant) ?? Lookup("ThemeTextPrimaryBrush", variant);

        return Lookup(key, variant)
            ?? Lookup(emphasisKey, variant)
            ?? Lookup("ThemeTextPrimaryBrush", variant);
    }

    /// <summary>空串或破折号占位（与 ViewModel 里各 *Size 属性的占位值一致）。</summary>
    private static bool IsDash(string? value)
        => string.IsNullOrWhiteSpace(value) || value == Dash;

    private static IBrush? Lookup(string? key, ThemeVariant variant)
    {
        if (string.IsNullOrEmpty(key)) return null;
        if (Application.Current is { } app
            && app.TryGetResource(key, variant, out var resource)
            && resource is IBrush brush)
        {
            return brush;
        }
        return null;
    }
}
