using CloudyWing.DesktopKit.Core;
using CloudyWing.DesktopKit.Wpf;

namespace CloudyWing.DesktopKit.Sample.Simulation;

/// <summary>
/// 可模擬的套件身分：模擬開啟或真實程序具有套件身分時，<see cref="HasIdentity" /> 為 <see langword="true" />。
/// </summary>
public sealed class SamplePackageIdentity : IPackageIdentity {
    private const string SimulatedText = "模擬";

    private readonly SampleDistributionSimulation simulation;

    /// <summary>
    /// 初始化 <see cref="SamplePackageIdentity" /> 類別的新執行個體。
    /// </summary>
    /// <param name="simulation">發行版本模擬狀態。</param>
    public SamplePackageIdentity(SampleDistributionSimulation simulation) {
        this.simulation = simulation;
    }

    /// <inheritdoc />
    public bool HasIdentity => simulation.SimulatePackaged || WindowsPackageIdentity.Current.HasIdentity;

    /// <inheritdoc />
    public string? PackageFamilyName => WindowsPackageIdentity.Current.PackageFamilyName ?? ModeledText;

    /// <inheritdoc />
    public string? PackageFullName => WindowsPackageIdentity.Current.PackageFullName ?? ModeledText;

    /// <inheritdoc />
    public string? LocalApplicationDataPath => WindowsPackageIdentity.Current.LocalApplicationDataPath;

    private string? ModeledText => simulation.SimulatePackaged ? SimulatedText : null;
}
