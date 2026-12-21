using System.Runtime.InteropServices;

namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// Shell 的 <c>IFileOperation</c> 與相關 COM 介面宣告，以及資源回收筒的刪除與還原操作。呼叫端必須在 STA 執行緒。
/// </summary>
internal static class ShellFileOperationInterop {
    private const uint FofSilent = 0x0004;
    private const uint FofNoConfirmation = 0x0010;
    private const uint FofNoErrorUi = 0x0400;
    private const uint FofWantNukeWarning = 0x4000;
    private const uint FofxRecycleOnDelete = 0x00080000;
    // HRESULT_FROM_WIN32(ERROR_CANCELLED)
    private const int HResultCancelled = unchecked((int)0x800704C7);
    private static readonly Guid ClsidFileOperation = new("3ad05575-8857-4850-9277-11b85bdb8e09");
    private static readonly Guid IidShellItem = new("43826d1e-e718-42ee-bc55-a1e261c37bfe");

    /// <summary>
    /// 把項目送到資源回收筒。<c>FOF_WANTNUKEWARNING</c> 讓無法放入資源回收筒的項目由 Windows 先顯示永久刪除確認。
    /// </summary>
    public static ShellDeleteOutcome Delete(string path, nint ownerWindow) {
        IShellItem item = CreateItem(path);
        IFileOperation operation = CreateOperation();
        DeleteSink sink = new();
        uint cookie = 0;
        try {
            operation.SetOperationFlags(FofxRecycleOnDelete | FofWantNukeWarning | FofNoConfirmation | FofSilent | FofNoErrorUi);
            if (ownerWindow != 0) {
                operation.SetOwnerWindow(ownerWindow);
            }

            operation.Advise(sink, out cookie);
            operation.DeleteItem(item, null);
            int performResult = operation.PerformOperations();
            operation.GetAnyOperationsAborted(out bool aborted);

            // 使用者取消時，Shell 可能回傳成功碼並設定中止旗標，也可能以 ERROR_CANCELLED 的失敗碼回報；兩者都視為取消。
            if (performResult < 0) {
                if (!aborted && performResult != HResultCancelled) {
                    Marshal.ThrowExceptionForHR(performResult);
                }

                aborted = true;
            }

            return new ShellDeleteOutcome(aborted, sink.DeleteResult, sink.Token);
        } finally {
            if (cookie != 0) {
                operation.Unadvise(cookie);
            }

            Marshal.ReleaseComObject(operation);
            Marshal.ReleaseComObject(item);
        }
    }

    /// <summary>
    /// 把資源回收筒中的項目搬到原資料夾下的暫存名稱，不覆寫任何既有項目。
    /// </summary>
    /// <returns>搬移結果的 HRESULT；0 以上為成功。</returns>
    public static int MoveFromRecycleBin(byte[] pidlBytes, string destinationFolder, string newName, nint ownerWindow) {
        IntPtr pidl = Marshal.AllocCoTaskMem(pidlBytes.Length);
        IShellItem item;
        try {
            Marshal.Copy(pidlBytes, 0, pidl, pidlBytes.Length);
            Guid iid = IidShellItem;
            SHCreateItemFromIDList(pidl, ref iid, out item);
        } finally {
            Marshal.FreeCoTaskMem(pidl);
        }

        IShellItem folder = CreateItem(destinationFolder);
        IFileOperation operation = CreateOperation();
        MoveSink sink = new();
        uint cookie = 0;
        try {
            operation.SetOperationFlags(FofNoConfirmation | FofSilent | FofNoErrorUi);
            if (ownerWindow != 0) {
                operation.SetOwnerWindow(ownerWindow);
            }

            operation.Advise(sink, out cookie);
            operation.MoveItem(item, folder, newName, null);
            Marshal.ThrowExceptionForHR(operation.PerformOperations());
            return sink.MoveResult;
        } finally {
            if (cookie != 0) {
                operation.Unadvise(cookie);
            }

            Marshal.ReleaseComObject(operation);
            Marshal.ReleaseComObject(folder);
            Marshal.ReleaseComObject(item);
        }
    }

    private static IShellItem CreateItem(string path) {
        Guid iid = IidShellItem;
        SHCreateItemFromParsingName(path, IntPtr.Zero, ref iid, out IShellItem item);
        return item;
    }

    private static IFileOperation CreateOperation() {
        Type type = Type.GetTypeFromCLSID(ClsidFileOperation)
            ?? throw new InvalidOperationException("找不到 IFileOperation 的 COM 類別。");
        return (IFileOperation)Activator.CreateInstance(type)!;
    }

    private static string ToToken(IShellItem item) {
        SHGetIDListFromObject(item, out IntPtr pidl);
        try {
            int size = checked((int)ILGetSize(pidl));
            byte[] bytes = new byte[size];
            Marshal.Copy(pidl, bytes, 0, size);
            return Convert.ToBase64String(bytes);
        } finally {
            ILFree(pidl);
        }
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
    private static extern void SHCreateItemFromParsingName(
        [MarshalAs(UnmanagedType.LPWStr)] string pszPath,
        IntPtr pbc,
        ref Guid riid,
        [MarshalAs(UnmanagedType.Interface)] out IShellItem ppv
    );

    [DllImport("shell32.dll", PreserveSig = false)]
    private static extern void SHCreateItemFromIDList(
        IntPtr pidl,
        ref Guid riid,
        [MarshalAs(UnmanagedType.Interface)] out IShellItem ppv
    );

    [DllImport("shell32.dll", PreserveSig = false)]
    private static extern void SHGetIDListFromObject(
        [MarshalAs(UnmanagedType.IUnknown)] object punk,
        out IntPtr ppidl
    );

    [DllImport("shell32.dll")]
    private static extern uint ILGetSize(IntPtr pidl);

    [DllImport("shell32.dll")]
    private static extern void ILFree(IntPtr pidl);

    [ComImport]
    [Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IShellItem {
        void BindToHandler(IntPtr pbc, ref Guid bhid, ref Guid riid, out IntPtr ppv);

        void GetParent([MarshalAs(UnmanagedType.Interface)] out IShellItem ppsi);

        void GetDisplayName(uint sigdnName, out IntPtr ppszName);

        void GetAttributes(uint sfgaoMask, out uint psfgaoAttribs);

        void Compare([MarshalAs(UnmanagedType.Interface)] IShellItem psi, uint hint, out int piOrder);
    }

    [ComImport]
    [Guid("947aab5f-0a5c-4c13-b4d6-4bf7836fc9f8")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IFileOperation {
        void Advise([MarshalAs(UnmanagedType.Interface)] IFileOperationProgressSink pfops, out uint pdwCookie);

        void Unadvise(uint dwCookie);

        void SetOperationFlags(uint dwOperationFlags);

        void SetProgressMessage([MarshalAs(UnmanagedType.LPWStr)] string pszMessage);

        void SetProgressDialog([MarshalAs(UnmanagedType.Interface)] object popd);

        void SetProperties([MarshalAs(UnmanagedType.Interface)] object pproparray);

        void SetOwnerWindow(nint hwndOwner);

        void ApplyPropertiesToItem([MarshalAs(UnmanagedType.Interface)] IShellItem psiItem);

        void ApplyPropertiesToItems([MarshalAs(UnmanagedType.Interface)] object punkItems);

        void RenameItem(
            [MarshalAs(UnmanagedType.Interface)] IShellItem psiItem,
            [MarshalAs(UnmanagedType.LPWStr)] string pszNewName,
            [MarshalAs(UnmanagedType.Interface)] IFileOperationProgressSink? pfopsItem
        );

        void RenameItems([MarshalAs(UnmanagedType.Interface)] object pUnkItems, [MarshalAs(UnmanagedType.LPWStr)] string pszNewName);

        void MoveItem(
            [MarshalAs(UnmanagedType.Interface)] IShellItem psiItem,
            [MarshalAs(UnmanagedType.Interface)] IShellItem psiDestinationFolder,
            [MarshalAs(UnmanagedType.LPWStr)] string? pszNewName,
            [MarshalAs(UnmanagedType.Interface)] IFileOperationProgressSink? pfopsItem
        );

        void MoveItems([MarshalAs(UnmanagedType.Interface)] object punkItems, [MarshalAs(UnmanagedType.Interface)] IShellItem psiDestinationFolder);

        void CopyItem(
            [MarshalAs(UnmanagedType.Interface)] IShellItem psiItem,
            [MarshalAs(UnmanagedType.Interface)] IShellItem psiDestinationFolder,
            [MarshalAs(UnmanagedType.LPWStr)] string? pszCopyName,
            [MarshalAs(UnmanagedType.Interface)] IFileOperationProgressSink? pfopsItem
        );

        void CopyItems([MarshalAs(UnmanagedType.Interface)] object punkItems, [MarshalAs(UnmanagedType.Interface)] IShellItem psiDestinationFolder);

        void DeleteItem(
            [MarshalAs(UnmanagedType.Interface)] IShellItem psiItem,
            [MarshalAs(UnmanagedType.Interface)] IFileOperationProgressSink? pfopsItem
        );

        void DeleteItems([MarshalAs(UnmanagedType.Interface)] object punkItems);

        void NewItem(
            [MarshalAs(UnmanagedType.Interface)] IShellItem psiDestinationFolder,
            uint dwFileAttributes,
            [MarshalAs(UnmanagedType.LPWStr)] string pszName,
            [MarshalAs(UnmanagedType.LPWStr)] string? pszTemplateName,
            [MarshalAs(UnmanagedType.Interface)] IFileOperationProgressSink? pfopsItem
        );

        [PreserveSig]
        int PerformOperations();

        void GetAnyOperationsAborted([MarshalAs(UnmanagedType.Bool)] out bool pfAnyOperationsAborted);
    }

    [ComImport]
    [Guid("04b0f1a7-9490-44bc-96e1-4296a31252e2")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IFileOperationProgressSink {
        void StartOperations();

        void FinishOperations(int hrResult);

        void PreRenameItem(uint dwFlags, [MarshalAs(UnmanagedType.Interface)] IShellItem psiItem, [MarshalAs(UnmanagedType.LPWStr)] string pszNewName);

        void PostRenameItem(
            uint dwFlags,
            [MarshalAs(UnmanagedType.Interface)] IShellItem psiItem,
            [MarshalAs(UnmanagedType.LPWStr)] string pszNewName,
            int hrRename,
            [MarshalAs(UnmanagedType.Interface)] IShellItem? psiNewlyCreated
        );

        void PreMoveItem(
            uint dwFlags,
            [MarshalAs(UnmanagedType.Interface)] IShellItem psiItem,
            [MarshalAs(UnmanagedType.Interface)] IShellItem psiDestinationFolder,
            [MarshalAs(UnmanagedType.LPWStr)] string? pszNewName
        );

        void PostMoveItem(
            uint dwFlags,
            [MarshalAs(UnmanagedType.Interface)] IShellItem psiItem,
            [MarshalAs(UnmanagedType.Interface)] IShellItem psiDestinationFolder,
            [MarshalAs(UnmanagedType.LPWStr)] string? pszNewName,
            int hrMove,
            [MarshalAs(UnmanagedType.Interface)] IShellItem? psiNewlyCreated
        );

        void PreCopyItem(
            uint dwFlags,
            [MarshalAs(UnmanagedType.Interface)] IShellItem psiItem,
            [MarshalAs(UnmanagedType.Interface)] IShellItem psiDestinationFolder,
            [MarshalAs(UnmanagedType.LPWStr)] string? pszNewName
        );

        void PostCopyItem(
            uint dwFlags,
            [MarshalAs(UnmanagedType.Interface)] IShellItem psiItem,
            [MarshalAs(UnmanagedType.Interface)] IShellItem psiDestinationFolder,
            [MarshalAs(UnmanagedType.LPWStr)] string? pszNewName,
            int hrCopy,
            [MarshalAs(UnmanagedType.Interface)] IShellItem? psiNewlyCreated
        );

        void PreDeleteItem(uint dwFlags, [MarshalAs(UnmanagedType.Interface)] IShellItem psiItem);

        void PostDeleteItem(
            uint dwFlags,
            [MarshalAs(UnmanagedType.Interface)] IShellItem psiItem,
            int hrDelete,
            [MarshalAs(UnmanagedType.Interface)] IShellItem? psiNewlyCreated
        );

        void PreNewItem(uint dwFlags, [MarshalAs(UnmanagedType.Interface)] IShellItem psiDestinationFolder, [MarshalAs(UnmanagedType.LPWStr)] string pszNewName);

        void PostNewItem(
            uint dwFlags,
            [MarshalAs(UnmanagedType.Interface)] IShellItem psiDestinationFolder,
            [MarshalAs(UnmanagedType.LPWStr)] string pszNewName,
            [MarshalAs(UnmanagedType.LPWStr)] string? pszTemplateName,
            uint dwFileAttributes,
            int hrNew,
            [MarshalAs(UnmanagedType.Interface)] IShellItem? psiNewItem
        );

        void UpdateProgress(uint iWorkTotal, uint iWorkSoFar);

        void ResetTimer();

        void PauseTimer();

        void ResumeTimer();
    }

    internal readonly record struct ShellDeleteOutcome(bool Aborted, int DeleteResult, string? Token);

    // 進度接收器的預設實作；只有刪除與搬移的完成回呼有實際處理。
    [ClassInterface(ClassInterfaceType.None)]
    private abstract class SinkBase : IFileOperationProgressSink {
        public void StartOperations() { }

        public void FinishOperations(int hrResult) { }

        public void PreRenameItem(uint dwFlags, IShellItem psiItem, string pszNewName) { }

        public void PostRenameItem(uint dwFlags, IShellItem psiItem, string pszNewName, int hrRename, IShellItem? psiNewlyCreated) { }

        public void PreMoveItem(uint dwFlags, IShellItem psiItem, IShellItem psiDestinationFolder, string? pszNewName) { }

        public virtual void PostMoveItem(uint dwFlags, IShellItem psiItem, IShellItem psiDestinationFolder, string? pszNewName, int hrMove, IShellItem? psiNewlyCreated) { }

        public void PreCopyItem(uint dwFlags, IShellItem psiItem, IShellItem psiDestinationFolder, string? pszNewName) { }

        public void PostCopyItem(uint dwFlags, IShellItem psiItem, IShellItem psiDestinationFolder, string? pszNewName, int hrCopy, IShellItem? psiNewlyCreated) { }

        public void PreDeleteItem(uint dwFlags, IShellItem psiItem) { }

        public virtual void PostDeleteItem(uint dwFlags, IShellItem psiItem, int hrDelete, IShellItem? psiNewlyCreated) { }

        public void PreNewItem(uint dwFlags, IShellItem psiDestinationFolder, string pszNewName) { }

        public void PostNewItem(uint dwFlags, IShellItem psiDestinationFolder, string pszNewName, string? pszTemplateName, uint dwFileAttributes, int hrNew, IShellItem? psiNewItem) { }

        public void UpdateProgress(uint iWorkTotal, uint iWorkSoFar) { }

        public void ResetTimer() { }

        public void PauseTimer() { }

        public void ResumeTimer() { }
    }

    [ClassInterface(ClassInterfaceType.None)]
    private sealed class DeleteSink : SinkBase {
        public int DeleteResult { get; private set; }

        public string? Token { get; private set; }

        public override void PostDeleteItem(uint dwFlags, IShellItem psiItem, int hrDelete, IShellItem? psiNewlyCreated) {
            DeleteResult = hrDelete;

            // psiNewlyCreated 為 null 代表項目已被永久刪除，不在資源回收筒中。
            if (hrDelete >= 0 && psiNewlyCreated is not null) {
                Token = ToToken(psiNewlyCreated);
            }
        }
    }

    [ClassInterface(ClassInterfaceType.None)]
    private sealed class MoveSink : SinkBase {
        public int MoveResult { get; private set; }

        public override void PostMoveItem(uint dwFlags, IShellItem psiItem, IShellItem psiDestinationFolder, string? pszNewName, int hrMove, IShellItem? psiNewlyCreated) {
            MoveResult = hrMove;
        }
    }
}
