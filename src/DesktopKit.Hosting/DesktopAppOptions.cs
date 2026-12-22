using System.Globalization;
using System.IO;
using CloudyWing.DesktopKit.Core;
using CloudyWing.DesktopKit.Wpf;
using Microsoft.Extensions.Hosting;

namespace CloudyWing.DesktopKit.Hosting;

/// <summary>
/// <see cref="DesktopApp" /> 的選項。名稱與預設值取自現行桌面 App 的做法，App 可逐項覆寫、關閉或取代。
/// </summary>
public sealed class DesktopAppOptions {
    /// <summary>
    /// 取得 App 識別碼，是單一執行個體的 AppId 與使用者資料目錄 App 名稱的預設值，不可為空白或含檔名不允許的字元。
    /// 單一執行個體步驟啟用且沒有 <see cref="DesktopAppStepOptions{TOptions}.Configure" /> 與
    /// <see cref="SingleInstanceStepOptions.Replacement" /> 時，只能包含英數字、點、連字號與底線；
    /// 作為使用者資料目錄名稱時不可為 <c>.</c> 或 <c>..</c>，也不可以點或空白結尾。
    /// </summary>
    /// <remarks>
    /// 設有 <see cref="DesktopAppStepOptions{TOptions}.Configure" /> 時，單一執行個體實際使用的 AppId 可能被覆寫，入口建立時無法判定，因此不檢查字元。
    /// 此時 Configure 套用後的 AppId 含不允許的字元，會在啟動時由單一執行個體協商擲出 <see cref="ArgumentException" />；
    /// 這發生在全域未處理例外攔截建立之前，處理序會因未處理的例外而結束，不會顯示啟動失敗訊息。請在 Configure 內指定合法的 AppId。
    /// </remarks>
    public required string AppId { get; init; }

    /// <summary>
    /// 取得或設定顯示名稱，為 <see langword="null" /> 或空白時使用 <see cref="AppId" />。
    /// 是單一執行個體的顯示名稱、主視窗標題、系統匣提示與關閉流程提示框標題的預設值。
    /// </summary>
    public string? DisplayName { get; set; }

    /// <summary>
    /// 取得或設定 DesktopKit 介面文字使用的 UI 語系；為 <see langword="null" /> 時跟隨 Windows 顯示語言。
    /// </summary>
    /// <remarks>
    /// 在 <see cref="DesktopApp.Attach(System.Windows.Application, DesktopAppOptions)" /> 套用，同時設定 <see cref="CultureInfo.CurrentUICulture" />
    /// 與 <see cref="CultureInfo.DefaultThreadCurrentUICulture" />；不影響 <see cref="CultureInfo.CurrentCulture" />，日期與數字格式維持系統設定。
    /// 使用者透過 <see cref="IUICultureService" /> 選擇並保存的語言優先於這個值，包含選擇「跟隨系統」：此時使用 Windows 顯示語言，不使用這個值。
    /// 使用者從未選擇過時使用這個值，兩者都沒有時跟隨 Windows 顯示語言。執行期切換語言由 <see cref="IUICultureService" /> 負責。
    /// </remarks>
    public CultureInfo? UICulture { get; set; }

    /// <summary>
    /// 取得 Razor 根元件的型別，必須實作 <see cref="Microsoft.AspNetCore.Components.IComponent" />。
    /// </summary>
    public required Type RootComponentType { get; init; }

    /// <summary>
    /// 取得或設定 BlazorWebView 的 host page 路徑。
    /// </summary>
    /// <value>預設為 <c>wwwroot\index.html</c>。</value>
    public string HostPage { get; set; } = @"wwwroot\index.html";

    /// <summary>
    /// 取得或設定使用者資料目錄的 App 名稱，為 <see langword="null" /> 時使用 <see cref="AppId" />。
    /// 預設資料夾為本機應用程式資料目錄之下的 <c>&lt;名稱&gt;.Data</c>。
    /// 不可含檔名不允許的字元，不可為 <c>.</c> 或 <c>..</c>，也不可以點或空白結尾。
    /// </summary>
    public string? StorageAppName { get; set; }

    /// <summary>
    /// 取得或設定調整使用者資料目錄選項的委派。啟用資料目錄導向時，導向的目錄優先於這裡設定的
    /// <see cref="UserDataDirectoryOptions.RootOverride" />。
    /// </summary>
    /// <remarks>
    /// 啟動時為了讀取已保存的語言與建立服務容器各呼叫一次，委派內不應有副作用。
    /// </remarks>
    public Action<UserDataDirectoryOptions>? ConfigureDataDirectory { get; set; }

    /// <summary>
    /// 取得或設定調整 <see cref="DesktopKitWpfOptions" /> 的委派。
    /// </summary>
    public Action<DesktopKitWpfOptions>? ConfigureWpf { get; set; }

    /// <summary>
    /// 取得或設定在入口註冊完自己的服務之後、建立 Generic Host 之前，註冊 App 其餘服務與調整 Host 的委派。
    /// </summary>
    public Action<HostApplicationBuilder, DesktopApp>? ConfigureHost { get; set; }

    /// <summary>
    /// 取得 Velopack 掛鉤步驟的選項。
    /// </summary>
    public VelopackStepOptions Velopack { get; } = new();

    /// <summary>
    /// 取得 WebView2 Runtime 檢查步驟的選項。
    /// </summary>
    public WebView2RuntimeStepOptions WebView2Runtime { get; } = new();

    /// <summary>
    /// 取得工作目錄修正步驟的選項。
    /// </summary>
    public WorkingDirectoryStepOptions WorkingDirectory { get; } = new();

    /// <summary>
    /// 取得單一執行個體步驟的選項。
    /// </summary>
    public SingleInstanceStepOptions SingleInstance { get; } = new();

    /// <summary>
    /// 取得啟動失敗與逾時處理步驟的選項。
    /// </summary>
    public StartupGuardStepOptions StartupGuard { get; } = new();

    /// <summary>
    /// 取得全域未處理例外攔截步驟的選項。
    /// </summary>
    public ExceptionHandlerStepOptions ExceptionHandler { get; } = new();

    /// <summary>
    /// 取得主視窗與宿主步驟的選項。
    /// </summary>
    public MainWindowStepOptions MainWindow { get; } = new();

    /// <summary>
    /// 取得視窗位置還原步驟的選項。
    /// </summary>
    public WindowPlacementStepOptions WindowPlacement { get; } = new();

    /// <summary>
    /// 取得初次顯示步驟的選項。
    /// </summary>
    public InitialPresentationStepOptions InitialPresentation { get; } = new();

    /// <summary>
    /// 取得啟用要求步驟的選項。
    /// </summary>
    public ActivationStepOptions Activation { get; } = new();

    /// <summary>
    /// 取得繪圖執行緒失效換手步驟的選項。預設啟用：UI 執行緒擲出繪圖失效例外，或連續一段清醒時間沒有回應時，
    /// 入口啟動新程序並結束目前程序。
    /// </summary>
    public RenderFailureRecoveryStepOptions RenderFailureRecovery { get; } = new();

    /// <summary>
    /// 取得或設定一個值，用以指出關閉流程的最後一步是否呼叫更新服務的「關閉時套用」。
    /// </summary>
    /// <value>預設為 <see langword="true" />；容器中沒有更新服務時略過。</value>
    public bool ApplyUpdateOnExit { get; set; } = true;

    /// <summary>
    /// 取得或設定一個值，用以指出啟動流程是否在 <see cref="OnStarted" /> 完成後啟動更新服務。
    /// </summary>
    /// <value>預設為 <see langword="false" />；容器中沒有更新服務時略過。</value>
    /// <remarks>
    /// 啟用時不論主視窗是否顯示都會啟動，隱藏到系統匣啟動時也會自動檢查更新；是否檢查仍依使用者的「自動檢查更新」設定。
    /// <see cref="CloudyWing.DesktopKit.Updates.IUpdateService.Start" /> 重複呼叫不會再次檢查，因此可與 <c>UpdateStartup</c> 元件並存。
    /// 需要接收 <see cref="CloudyWing.DesktopKit.Updates.IUpdateService.UpdateReady" /> 的 App 應在 <see cref="OnStarted" /> 完成前訂閱。
    /// </remarks>
    public bool StartUpdateServiceOnStartup { get; set; }

    /// <summary>
    /// 取得 UI 測試支援的環境變數名稱。
    /// </summary>
    public DesktopAppTestSupportOptions TestSupport { get; } = new();

    /// <summary>
    /// 取得或設定在建立服務容器之前呼叫的掛鉤，位於啟動失敗守衛內，傳入守衛的取消權杖。
    /// </summary>
    public Func<DesktopApp, CancellationToken, Task>? OnBeforeServices { get; set; }

    /// <summary>
    /// 取得或設定在主視窗與宿主建立之後呼叫的掛鉤，位於啟動失敗守衛內，傳入守衛的取消權杖。
    /// </summary>
    public Func<DesktopApp, CancellationToken, Task>? OnMainWindowCreated { get; set; }

    /// <summary>
    /// 取得或設定在初次顯示與啟用要求步驟完成之後呼叫的掛鉤，<see cref="StartUpdateServiceOnStartup" /> 啟用時更新服務在其完成後才啟動；擲出的例外不由入口攔截，交給全域未處理例外攔截處理。
    /// </summary>
    public Func<DesktopApp, Task>? OnStarted { get; set; }

    /// <summary>
    /// 取得或設定在關閉流程中、釋放視窗資源之前呼叫的掛鉤，用於釋放 App 自建的視窗層資源。
    /// </summary>
    public Action<DesktopApp>? OnExiting { get; set; }

    internal string EffectiveDisplayName => string.IsNullOrWhiteSpace(DisplayName) ? AppId : DisplayName;

    internal string EffectiveStorageAppName => string.IsNullOrWhiteSpace(StorageAppName) ? AppId : StorageAppName;

    internal void Validate() {
        ArgumentException.ThrowIfNullOrWhiteSpace(AppId);

        if (AppId.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) {
            throw new ArgumentException("AppId 不可含有檔名不允許的字元。", nameof(AppId));
        }

        ValidateStorageAppName();
        ValidateSingleInstanceAppId();
        ValidateStartupRegistrationValueName();

        if (RootComponentType is null) {
            throw new ArgumentException("必須設定 RootComponentType。", nameof(RootComponentType));
        }

        if (!typeof(Microsoft.AspNetCore.Components.IComponent).IsAssignableFrom(RootComponentType)) {
            throw new ArgumentException("RootComponentType 必須實作 IComponent。", nameof(RootComponentType));
        }
    }

    // 與使用者資料目錄對 App 名稱的限制一致，使不合法的名稱在入口建立時就失敗，而不是在容器解析時才被啟動失敗守衛攔下。
    private void ValidateStorageAppName() {
        string name = EffectiveStorageAppName;
        if (name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) {
            throw new ArgumentException("StorageAppName 不可含有檔名不允許的字元。", nameof(StorageAppName));
        }

        if (name is "." or "..") {
            throw new ArgumentException("使用者資料目錄的 App 名稱不可為 . 或 ..。", string.IsNullOrWhiteSpace(StorageAppName) ? nameof(AppId) : nameof(StorageAppName));
        }

        // Windows 會去除資料夾名稱結尾的點與空白，使名稱解析為其他資料夾。
        if (OperatingSystem.IsWindows() && (name.EndsWith('.') || name.EndsWith(' '))) {
            throw new ArgumentException("使用者資料目錄的 App 名稱不可以點或空白結尾。", string.IsNullOrWhiteSpace(StorageAppName) ? nameof(AppId) : nameof(StorageAppName));
        }
    }

    // 值名稱規則沿用 Wpf 的 StartupRegistration，不合法的名稱在入口建立時就攔下。建構 StartupRegistration 不存取登錄。
    private void ValidateStartupRegistrationValueName() {
        if (Velopack.StartupRegistrationValueName is not { } valueName) {
            return;
        }

        try {
            _ = new StartupRegistration(new StartupRegistrationOptions { ValueName = valueName });
        } catch (ArgumentException exception) {
            throw new ArgumentException(
                "Velopack.StartupRegistrationValueName 不可為空白，也不可含反斜線或控制字元。",
                nameof(Velopack),
                exception
            );
        }
    }

    // 單一執行個體預設啟用，且協調者只接受英數字、點、連字號與底線；不在這裡檢查，錯誤會在 async void 的啟動流程擲出而使處理序結束。
    // 步驟設有 Configure 時 AppId 可能被覆寫，無法在入口建立時判定，不檢查。
    // 規則與 Wpf 的 SingleInstanceNames 相同，在這裡另寫一份，使兩個套件版本不同步時不依賴對方的 internal 成員。
    private void ValidateSingleInstanceAppId() {
        if (!SingleInstance.IsEnabled || SingleInstance.Replacement is not null || SingleInstance.Configure is not null) {
            return;
        }

        foreach (char character in AppId) {
            if (!char.IsAsciiLetterOrDigit(character) && character is not ('.' or '-' or '_')) {
                throw new ArgumentException(
                    "單一執行個體步驟啟用時，AppId 只能包含英數字、點、連字號與底線；需要其他字元時，關閉 SingleInstance 步驟，或在 SingleInstance.Configure 指定單一執行個體使用的 AppId。",
                    nameof(AppId)
                );
            }
        }
    }
}
