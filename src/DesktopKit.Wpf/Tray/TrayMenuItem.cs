namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 系統匣選單中的一個項目，可以是一般項目，也可以帶一層子選單。
/// </summary>
/// <remarks>
/// <para>
/// <see cref="Text" />、<see cref="IsEnabled" />、<see cref="IsChecked" /> 與 <see cref="TrayMenuEntry.IsVisible" /> 沒有鎖，請在 UI 執行緒修改，
/// 例如在 <see cref="TrayIconOptions.MenuOpening" /> 或 <see cref="Click" /> 中。修改會反映在下一次開啟的選單。
/// </para>
/// <para>
/// 同一個執行個體可以出現在多個位置，各位置共用同一份狀態與 <see cref="Click" />。
/// </para>
/// </remarks>
public sealed class TrayMenuItem : TrayMenuEntry {
    private string text;

    /// <summary>
    /// 初始化不帶子選單的 <see cref="TrayMenuItem" /> 類別的新執行個體。
    /// </summary>
    /// <param name="text">項目文字。</param>
    /// <exception cref="ArgumentNullException"><paramref name="text" /> 為 <see langword="null" />。</exception>
    /// <exception cref="ArgumentException"><paramref name="text" /> 為空字串或只有空白。</exception>
    public TrayMenuItem(string text) : this(text, []) {
    }

    /// <summary>
    /// 初始化帶子選單的 <see cref="TrayMenuItem" /> 類別的新執行個體。
    /// </summary>
    /// <param name="text">項目文字。</param>
    /// <param name="items">子選單的項目；只支援一層。</param>
    /// <exception cref="ArgumentNullException"><paramref name="text" /> 或 <paramref name="items" /> 為 <see langword="null" />。</exception>
    /// <exception cref="ArgumentException">
    /// <paramref name="text" /> 為空字串或只有空白；
    /// <paramref name="items" /> 含 <see langword="null" /> 元素，或含自身帶子選單的 <see cref="TrayMenuItem" />。
    /// </exception>
    public TrayMenuItem(string text, IEnumerable<TrayMenuEntry> items) {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        ArgumentNullException.ThrowIfNull(items);

        TrayMenuEntry[] copied = [.. items];
        foreach (TrayMenuEntry entry in copied) {
            if (entry is null) {
                throw new ArgumentException("子選單項目不可為 null。", nameof(items));
            }

            if (entry is TrayMenuItem { Items.Count: > 0 }) {
                throw new ArgumentException("子選單只支援一層，子項目不可再帶子選單。", nameof(items));
            }
        }

        this.text = text;
        Items = Array.AsReadOnly(copied);
    }

    /// <summary>
    /// 在使用者選擇此項目時發生，發生在選單關閉之後。帶子選單的項目只展開子選單，不會發生此事件。
    /// </summary>
    public event EventHandler? Click;

    /// <summary>
    /// 取得或設定項目文字。
    /// </summary>
    /// <value>
    /// 不可為 <see langword="null" />、空字串或只有空白。依 Windows 選單規則，<c>&amp;</c> 標示存取鍵，<c>&amp;&amp;</c> 顯示為一個 <c>&amp;</c>。
    /// </value>
    /// <exception cref="ArgumentNullException">設定的值為 <see langword="null" />。</exception>
    /// <exception cref="ArgumentException">設定的值為空字串或只有空白。</exception>
    public string Text {
        get => text;
        set {
            ArgumentException.ThrowIfNullOrWhiteSpace(value);
            text = value;
        }
    }

    /// <summary>
    /// 取得或設定一個值，用以指出項目是否可點選。
    /// </summary>
    /// <value>預設為 <see langword="true" />。帶子選單的項目為 <see langword="false" /> 時，子選單無法展開。</value>
    public bool IsEnabled { get; set; } = true;

    /// <summary>
    /// 取得或設定一個值，用以指出項目是否顯示勾選。
    /// </summary>
    /// <value>預設為 <see langword="false" />。</value>
    public bool IsChecked { get; set; }

    /// <summary>
    /// 取得子選單的項目。
    /// </summary>
    /// <value>建構時複製，之後不可變；沒有子選單時為空集合。</value>
    public IReadOnlyList<TrayMenuEntry> Items { get; }

    internal void RaiseClick() {
        Click?.Invoke(this, EventArgs.Empty);
    }
}
