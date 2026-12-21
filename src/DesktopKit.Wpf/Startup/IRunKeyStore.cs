using Microsoft.Win32;

namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 開機啟動登錄機碼的存取接縫。
/// </summary>
internal interface IRunKeyStore {
    /// <summary>
    /// 讀取字串值；值不存在或不是字串時回傳 <see langword="null" />。
    /// </summary>
    string? Read(string valueName);

    /// <summary>
    /// 取得值是否存在，不論型別。
    /// </summary>
    bool Exists(string valueName);

    void Write(string valueName, string command);

    /// <summary>
    /// 刪除值；值不存在時不擲例外。
    /// </summary>
    void Delete(string valueName);
}

/// <summary>
/// 以目前使用者的 <c>Run</c> 機碼實作 <see cref="IRunKeyStore" />，值型別為 <c>REG_SZ</c>。
/// </summary>
internal sealed class RegistryRunKeyStore : IRunKeyStore {
    internal const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";

    private readonly string keyPath;

    internal RegistryRunKeyStore() : this(RunKeyPath) {
    }

    // 機碼路徑供測試指向暫存機碼，單元測試不寫入真實的 Run 機碼。
    internal RegistryRunKeyStore(string keyPath) {
        ArgumentException.ThrowIfNullOrWhiteSpace(keyPath);

        this.keyPath = keyPath;
    }

    public string? Read(string valueName) {
        using RegistryKey? key = Registry.CurrentUser.OpenSubKey(keyPath);
        return key?.GetValue(valueName) as string;
    }

    public bool Exists(string valueName) {
        using RegistryKey? key = Registry.CurrentUser.OpenSubKey(keyPath);
        return key?.GetValue(valueName) is not null;
    }

    public void Write(string valueName, string command) {
        using RegistryKey key = Registry.CurrentUser.CreateSubKey(keyPath, true);
        key.SetValue(valueName, command, RegistryValueKind.String);
    }

    public void Delete(string valueName) {
        using RegistryKey? key = Registry.CurrentUser.OpenSubKey(keyPath, true);
        key?.DeleteValue(valueName, false);
    }
}
