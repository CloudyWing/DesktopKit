using System.Text;
using CloudyWing.DesktopKit.Core;
using CloudyWing.DesktopKit.Store;

// 重新導向時的字碼頁依系統設定而定，固定為 UTF-8 才能正確傳遞中文。
Console.InputEncoding = new UTF8Encoding(false);
Console.OutputEncoding = new UTF8Encoding(false);

switch (args.FirstOrDefault()) {
    case "identity":
        Console.WriteLine(MsixPackageIdentity.Current.PackageFullName ?? "沒有套件身分");
        return 0;
    case "license":
        StoreAppLicenseResult license = await new WindowsStoreQueryService().GetAppLicenseAsync();
        Console.WriteLine(license.Status);
        if (license.Status == StoreServiceStatus.Available) {
            Console.WriteLine($"IsActive={license.IsActive} IsTrial={license.IsTrial}");
        }

        return 0;
    case "echo":
        while (Console.ReadLine() is string line) {
            Console.WriteLine(line);
        }

        return 0;
    default:
        Console.Error.WriteLine("用法：identity | license | echo");
        return 1;
}
