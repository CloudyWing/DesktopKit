using System.Reflection;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using ContainerVisual = Windows.UI.Composition.ContainerVisual;

namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 從 WebView2 合成控制項讀取影格狀態，並以切換擷取根 visual 的透明度要求補畫。
/// </summary>
/// <remarks>
/// 控制項沒有公開影格到達的訊號，因此以反射唯讀讀取私有欄位，不寫入任何欄位，也不呼叫私有方法。
/// 欄位不存在、值為 <see langword="null" /> 或型別不符時 <see cref="TryCreate" /> 回傳 <see langword="null" />。
/// </remarks>
internal sealed class CompositionFrameSource : IFrameSource {
    private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
    private const float FullOpacity = 1f;
    private const float AlternateOpacity = 0.999f;

    private FrameworkElement? control;
    private D3DImage? image;
    private Func<long>? arrivedCount;
    private Action? redraw;
    private Func<bool>? isWindowPresentable;
    private bool wasFrontBufferAvailable;

    /// <summary>
    /// 初始化 <see cref="CompositionFrameSource" /> 類別的新執行個體。
    /// </summary>
    /// <param name="control">承載畫面的控制項。</param>
    /// <param name="image">控制項呈現影格的影像。</param>
    /// <param name="arrivedCount">取得已收到影格數的委派。</param>
    /// <param name="redraw">要求補畫的委派。</param>
    /// <param name="isWindowPresentable">指出視窗是否能呈現畫面的委派。</param>
    internal CompositionFrameSource(
        FrameworkElement control,
        D3DImage image,
        Func<long> arrivedCount,
        Action redraw,
        Func<bool> isWindowPresentable
    ) {
        this.control = control;
        this.image = image;
        this.arrivedCount = arrivedCount;
        this.redraw = redraw;
        this.isWindowPresentable = isWindowPresentable;
        wasFrontBufferAvailable = image.IsFrontBufferAvailable;
        image.Changed += OnImageChanged;
    }

    /// <inheritdoc />
    public event Action<bool>? ContentChanged;

    /// <inheritdoc />
    public long ArrivedCount => arrivedCount?.Invoke() ?? throw new ObjectDisposedException(nameof(CompositionFrameSource));

    /// <inheritdoc />
    public bool IsPresentable {
        get {
            if (control is not { IsVisible: true } || image is null || isWindowPresentable?.Invoke() != true) {
                return false;
            }

            // 軟體繪圖時控制項不以前景緩衝的可用狀態決定是否呈現。
            return (RenderCapability.Tier >> 16) == 0 || image.IsFrontBufferAvailable;
        }
    }

    /// <summary>
    /// 從控制項讀取需要的欄位並建立來源。
    /// </summary>
    /// <param name="control">承載畫面的控制項。</param>
    /// <param name="isWindowPresentable">指出視窗是否能呈現畫面的委派。</param>
    /// <returns>欄位都符合預期時的來源；否則為 <see langword="null" />。</returns>
    internal static CompositionFrameSource? TryCreate(FrameworkElement control, Func<bool> isWindowPresentable) {
        try {
            if (ReadField(control, "_d3dImage") is not D3DImage image
                || ReadField(control, "_wincompWebViewVisual") is not ContainerVisual visual) {
                return null;
            }

            Func<long>? arrivedCount = CreateCounter(image);
            if (arrivedCount is null) {
                return null;
            }

            return new CompositionFrameSource(
                control,
                image,
                arrivedCount,
                () => Redraw(visual),
                isWindowPresentable
            );
        } catch (Exception) {
            // 這項功能依賴第三方控制項的內部成員，任何讀取失敗都視為不支援。
            return null;
        }
    }

    /// <summary>
    /// 讀取控制項呈現用影像的前景緩衝是否可用，不需要先建立來源。
    /// </summary>
    /// <param name="control">承載畫面的控制項。</param>
    /// <returns>讀不到影像欄位時為 <see langword="null" />。</returns>
    internal static bool? ReadFrontBufferAvailable(object control) {
        return ReadField(control, "_d3dImage") is D3DImage target ? target.IsFrontBufferAvailable : null;
    }

    /// <summary>
    /// 建立讀取影像已收到影格數的委派。
    /// </summary>
    /// <param name="image">控制項用來呈現的影像。</param>
    /// <returns>欄位不存在或型別不符時為 <see langword="null" />。</returns>
    internal static Func<long>? CreateCounter(D3DImage image) {
        FieldInfo? counter = FindField(image.GetType(), "_fpsCount");
        return counter?.FieldType == typeof(long) ? () => (long)counter.GetValue(image)! : null;
    }

    /// <summary>
    /// 尋找型別或其基底型別宣告的非公開執行個體欄位。
    /// </summary>
    /// <param name="type">開始尋找的型別。</param>
    /// <param name="name">欄位名稱。</param>
    /// <returns>找到的欄位；沒有時為 <see langword="null" />。</returns>
    internal static FieldInfo? FindField(Type type, string name) {
        for (Type? current = type; current is not null; current = current.BaseType) {
            FieldInfo? field = current.GetField(name, PrivateInstance);
            if (field is not null) {
                return field;
            }
        }

        return null;
    }

    /// <summary>
    /// 判斷影像改變時影格是否已被接受。
    /// </summary>
    /// <param name="pixelWidth">影像目前的像素寬度。</param>
    /// <param name="isFrontBufferAvailable">前景緩衝目前是否可用。</param>
    /// <param name="wasFrontBufferAvailable">上次通知時前景緩衝是否可用。</param>
    /// <returns>
    /// 影像有內容且前景緩衝的可用狀態沒有改變時為 <see langword="true" />；
    /// 影像被清空或改變來自可用狀態時為 <see langword="false" />。
    /// </returns>
    internal static bool IsFrameAccepted(int pixelWidth, bool isFrontBufferAvailable, bool wasFrontBufferAvailable) {
        return pixelWidth > 0 && isFrontBufferAvailable == wasFrontBufferAvailable;
    }

    /// <summary>
    /// 取得補畫時要設定的透明度。
    /// </summary>
    /// <param name="opacity">根 visual 目前的透明度。</param>
    /// <returns>另一個透明度值；目前的值不是本類別會設定的值時為 <see langword="null" />。</returns>
    internal static float? GetRedrawOpacity(float opacity) {
        return opacity switch {
            FullOpacity => AlternateOpacity,
            AlternateOpacity => FullOpacity,
            _ => null
        };
    }

    /// <inheritdoc />
    public bool TryProbeLock() {
        D3DImage target = image ?? throw new ObjectDisposedException(nameof(CompositionFrameSource));
        try {
            return target.TryLock(new Duration(TimeSpan.Zero));
        } finally {
            // TryLock 回傳 false 時鎖定次數仍會增加，必須一併解除。
            target.Unlock();
        }
    }

    /// <inheritdoc />
    public void RequestRedraw() {
        ObjectDisposedException.ThrowIf(redraw is null, this);
        redraw!();
    }

    /// <inheritdoc />
    public void Dispose() {
        D3DImage? target = image;
        // 清掉參考，使仍持有此來源的物件不會一併留住舊控制項。
        control = null;
        image = null;
        arrivedCount = null;
        redraw = null;
        isWindowPresentable = null;
        if (target is not null) {
            target.Changed -= OnImageChanged;
        }
    }

    private static object? ReadField(object instance, string name) {
        return FindField(instance.GetType(), name)?.GetValue(instance);
    }

    private static void Redraw(ContainerVisual visual) {
        // 透明度已由其他程式使用時不覆寫。
        visual.Opacity = GetRedrawOpacity(visual.Opacity)
            ?? throw new NotSupportedException($"根 visual 的透明度是 {visual.Opacity}，無法用來補畫。");
    }

    private void OnImageChanged(object? sender, EventArgs e) {
        if (image is null) {
            return;
        }

        bool isAccepted;
        try {
            bool isFrontBufferAvailable = image.IsFrontBufferAvailable;
            isAccepted = IsFrameAccepted(image.PixelWidth, isFrontBufferAvailable, wasFrontBufferAvailable);
            wasFrontBufferAvailable = isFrontBufferAvailable;
        } catch (Exception) {
            // 此事件在控制項的影格處理常式內引發，不可讓例外傳出。讀不到狀態時視為內容未確認。
            isAccepted = false;
        }

        ContentChanged?.Invoke(isAccepted);
    }
}
