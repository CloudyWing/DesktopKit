using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace CloudyWing.DesktopKit.Core;

/// <summary>
/// 註冊 DesktopKit 核心服務的擴充方法。
/// </summary>
public static class CoreServiceCollectionExtensions {
    /// <summary>
    /// 註冊使用者資料目錄與原子檔案儲存。已註冊同型別的服務時不會覆蓋。
    /// </summary>
    /// <remarks>
    /// 註冊與解析服務時不做任何 I/O，資料目錄在 <see cref="AtomicFileStore" /> 第一次寫入時才建立，
    /// 選用的存取限制設定失敗時，例外會在該次寫入擲出。
    /// </remarks>
    /// <param name="services">服務集合。</param>
    /// <param name="appName">App 名稱；預設資料夾為本機應用程式資料目錄之下的 <c>&lt;appName&gt;.Data</c>。</param>
    /// <param name="configure">調整資料目錄選項的委派。</param>
    /// <returns>服務集合。</returns>
    /// <exception cref="ArgumentNullException"><paramref name="services" /> 為 <see langword="null" />。</exception>
    /// <exception cref="ArgumentException"><paramref name="appName" /> 為空白或含檔名不允許的字元。</exception>
    public static IServiceCollection AddDesktopKitStorage(
        this IServiceCollection services,
        string appName,
        Action<UserDataDirectoryOptions>? configure = null
    ) {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentException.ThrowIfNullOrWhiteSpace(appName);
        if (appName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) {
            throw new ArgumentException("App 名稱不可含檔名不允許的字元。", nameof(appName));
        }

        services.TryAddSingleton(_ => {
            UserDataDirectoryOptions options = new();
            configure?.Invoke(options);
            return new UserDataDirectory(appName, options);
        });
        services.TryAddSingleton(provider => new AtomicFileStore(
            provider.GetRequiredService<UserDataDirectory>(),
            provider.GetService<ILogger<AtomicFileStore>>()
        ));

        return services;
    }

    /// <summary>
    /// 註冊可復原的檔案操作服務與其紀錄設定。已註冊 <see cref="IFileOperationService" /> 時不會覆蓋。
    /// </summary>
    /// <remarks>
    /// 需要先呼叫 <see cref="AddDesktopKitStorage" />，紀錄檔保存在使用者資料目錄。刪除與還原刪除需要 <see cref="IRecycleBin" />，
    /// WPF 實作由 <c>AddDesktopKitWpfSystemServices</c> 註冊；沒有時刪除項目會失敗為 <see cref="FileOperationFailureReason.RecycleBinUnavailable" />。
    /// 註冊與解析服務時不做任何 I/O，紀錄在第一次呼叫服務方法時載入。
    /// <see cref="IFileOperationService" /> 與 <see cref="IFileOperationHistoryReader" /> 都由本方法註冊時，解析為同一個 <see cref="FileOperationService" /> 實例；
    /// App 已註冊 <see cref="IFileOperationHistoryReader" /> 時保留 App 的註冊。
    /// 已註冊非鍵值的 <see cref="IFileOperationService" /> 時，不註冊 <see cref="FileOperationService" /> 與
    /// <see cref="IFileOperationHistoryReader" />，避免兩個實例讀寫同一個紀錄檔。因此要替換 <see cref="IFileOperationService" /> 時，
    /// 在呼叫本方法之前註冊，需要非同步讀取時自行註冊 <see cref="IFileOperationHistoryReader" />；在本方法之後才註冊替換時，
    /// <see cref="IFileOperationHistoryReader" /> 仍指向內建的服務，讀到的不是替換者的紀錄。
    /// </remarks>
    /// <param name="services">服務集合。</param>
    /// <param name="configure">調整紀錄保存設定的委派。</param>
    /// <returns>服務集合。</returns>
    /// <exception cref="ArgumentNullException"><paramref name="services" /> 為 <see langword="null" />。</exception>
    /// <exception cref="ArgumentOutOfRangeException"><see cref="FileOperationHistoryOptions.MaxGroups" /> 小於 1，或 <see cref="FileOperationHistoryOptions.MaxAge" /> 不大於零。</exception>
    /// <exception cref="ArgumentException"><see cref="FileOperationHistoryOptions.JournalFileName" /> 為空白。</exception>
    public static IServiceCollection AddDesktopKitFileOperations(
        this IServiceCollection services,
        Action<FileOperationHistoryOptions>? configure = null
    ) {
        ArgumentNullException.ThrowIfNull(services);

        FileOperationHistoryOptions options = new();
        configure?.Invoke(options);
        ArgumentOutOfRangeException.ThrowIfLessThan(options.MaxGroups, 1, nameof(configure));
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(options.MaxAge, TimeSpan.Zero, nameof(configure));
        ArgumentException.ThrowIfNullOrWhiteSpace(options.JournalFileName, nameof(configure));

        // 只看非鍵值的註冊；鍵值服務不會被一般的解析取得。
        if (services.Any(descriptor => descriptor.ServiceType == typeof(IFileOperationService) && !descriptor.IsKeyedService)) {
            return services;
        }

        services.TryAddSingleton(provider => new FileOperationService(
            provider.GetRequiredService<AtomicFileStore>(),
            options,
            provider.GetService<IRecycleBin>(),
            provider.GetService<TimeProvider>(),
            provider.GetService<ILogger<FileOperationService>>()
        ));
        services.TryAddSingleton<IFileOperationService>(provider => provider.GetRequiredService<FileOperationService>());
        services.TryAddSingleton<IFileOperationHistoryReader>(provider => provider.GetRequiredService<FileOperationService>());

        return services;
    }

    /// <summary>
    /// 註冊檔案拖放的登錄服務 <see cref="IFileDropRegistry" />。已註冊同型別的服務時不會覆蓋。
    /// </summary>
    /// <remarks>
    /// 只註冊登錄服務；沒有元件登錄目標時，宿主不接收檔案拖放。UI 套件的註冊方法已包含此服務。
    /// </remarks>
    /// <param name="services">服務集合。</param>
    /// <returns>服務集合。</returns>
    /// <exception cref="ArgumentNullException"><paramref name="services" /> 為 <see langword="null" />。</exception>
    public static IServiceCollection AddDesktopKitFileDrop(this IServiceCollection services) {
        ArgumentNullException.ThrowIfNull(services);

        services.TryAddSingleton<IFileDropRegistry, FileDropRegistry>();

        return services;
    }

    /// <summary>
    /// 註冊畫面內通知與確認對話框的核心服務。已註冊同型別的服務時不會覆蓋。
    /// </summary>
    /// <remarks>
    /// <see cref="IPromptService" /> 與 <see cref="IPromptPresenterRegistry" /> 解析為同一個實例。
    /// 顯示對話框的橋接元件（例如 UI 套件的 <c>PromptBridge</c>）會透過登錄介面成為作用中的 presenter。
    /// </remarks>
    /// <param name="services">服務集合。</param>
    /// <returns>服務集合。</returns>
    /// <exception cref="ArgumentNullException"><paramref name="services" /> 為 <see langword="null" />。</exception>
    public static IServiceCollection AddDesktopKitPrompts(this IServiceCollection services) {
        ArgumentNullException.ThrowIfNull(services);

        services.TryAddSingleton<PromptService>();
        services.TryAddSingleton<IPromptService>(provider => provider.GetRequiredService<PromptService>());
        services.TryAddSingleton<IPromptPresenterRegistry>(provider => provider.GetRequiredService<PromptService>());

        return services;
    }

    /// <summary>
    /// 註冊忙碌狀態協調器。已註冊 <see cref="IBusyCoordinator" /> 時不會覆蓋。
    /// </summary>
    /// <remarks>
    /// 尚未註冊 <see cref="IBusyCoordinator" /> 時，<see cref="IBusyCoordinator" /> 與 <see cref="BusyCoordinator" /> 解析為同一個單一實例。
    /// 已註冊非鍵值的 <see cref="IBusyCoordinator" /> 時不註冊 <see cref="BusyCoordinator" />，避免容器中同時存在兩個不同的協調器。
    /// 註冊 <see cref="BusyCoordinator" /> 時，另以 <see cref="IOperationKeyMonitor" /> 解析為同一個實例；
    /// 已註冊自己的 <see cref="IBusyCoordinator" /> 時不註冊 <see cref="IOperationKeyMonitor" />，由 App 自行提供或不使用作業鍵觀察。
    /// 同樣地，註冊 <see cref="BusyCoordinator" /> 時另以 <see cref="IOperationTracker" /> 解析為同一個實例，供具名作業、進度與單一作業取消使用；
    /// 已註冊自己的 <see cref="IBusyCoordinator" /> 時不註冊 <see cref="IOperationTracker" />。
    /// <see cref="IAcceptingMonitor" /> 依相同規則註冊。
    /// 註冊與解析服務時不做任何 I/O。容器中有 <see cref="ILogger{TCategoryName}" /> 時，事件處理常式擲出的例外會被記錄。
    /// </remarks>
    /// <param name="services">服務集合。</param>
    /// <returns>服務集合。</returns>
    /// <exception cref="ArgumentNullException"><paramref name="services" /> 為 <see langword="null" />。</exception>
    public static IServiceCollection AddDesktopKitBusyCoordinator(this IServiceCollection services) {
        ArgumentNullException.ThrowIfNull(services);

        // 只看非鍵值的註冊；鍵值服務不會被一般的解析取得，不應使本方法略過預設註冊。
        if (services.Any(descriptor => descriptor.ServiceType == typeof(IBusyCoordinator) && !descriptor.IsKeyedService)) {
            return services;
        }

        services.TryAddSingleton(provider => new BusyCoordinator(provider.GetService<ILogger<BusyCoordinator>>()));
        services.TryAddSingleton<IBusyCoordinator>(provider => provider.GetRequiredService<BusyCoordinator>());
        services.TryAddSingleton<IOperationKeyMonitor>(provider => provider.GetRequiredService<BusyCoordinator>());
        services.TryAddSingleton<IOperationTracker>(provider => provider.GetRequiredService<BusyCoordinator>());
        services.TryAddSingleton<IAcceptingMonitor>(provider => provider.GetRequiredService<BusyCoordinator>());

        return services;
    }
}
