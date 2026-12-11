using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices;

namespace DBI.ModbusPoll.Core;

/// <summary>
/// Product metadata shared by every DBI Modbus desktop app. The version comes
/// from <c>Directory.Build.props</c> (or <c>-p:Version=...</c> at publish time),
/// so the footer, About dialog and installer all report the same value.
/// </summary>
public static class AppInfo
{
    public const string WebsiteUrl = "https://dbivn.com/";
    public const string WebsiteDisplay = "dbivn.com";
    public const string CompanyName = "Data Bridge Industrial (DBI)";
    public const string ProtocolEngine = "DBI.Drivers.Modbus";

    private static readonly Assembly ProductAssembly =
        Assembly.GetEntryAssembly() ?? typeof(AppInfo).Assembly;

    public static string ProductName => ReadAttribute<AssemblyProductAttribute>(a => a.Product) ?? "DBI Modbus Poll";

    public static string Company => ReadAttribute<AssemblyCompanyAttribute>(a => a.Company) ?? CompanyName;

    public static string Version { get; } = ReadVersion(ProductAssembly);

    public static string VersionLabel => "v" + Version;

    public static string ReleaseDate { get; } = ReadReleaseDate();

    public static string FooterText =>
        $"{VersionLabel}  |  Released: {ReleaseDate}  |  Design by DBI · {WebsiteDisplay}";

    public static string RuntimeDescription => RuntimeInformation.FrameworkDescription;

    public static string OperatingSystemDescription => RuntimeInformation.OSDescription;

    public static string BuildDescription =>
        $"{ProductName} {VersionLabel} ({RuntimeDescription}, {OperatingSystemDescription})";

    public static bool OpenWebsite(string url = WebsiteUrl)
    {
        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
            return true;
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException or PlatformNotSupportedException)
        {
            return false;
        }
    }

    private static string ReadVersion(Assembly assembly)
    {
        string? informational = assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?
            .InformationalVersion;

        if (!string.IsNullOrWhiteSpace(informational))
        {
            // Strip the SourceLink suffix (for example "1.2.3+abc1234").
            int metadata = informational.IndexOf('+');
            string version = (metadata >= 0 ? informational[..metadata] : informational).Trim();
            if (version.Length > 0 && !version.Equals("1.0.0", StringComparison.Ordinal))
                return version;
        }

        Version? assemblyVersion = assembly.GetName().Version;
        return assemblyVersion is null
            ? "0.0.0"
            : assemblyVersion.ToString(3);
    }

    private static string? ReadAttribute<T>(Func<T, string?> selector) where T : Attribute
    {
        T? attribute = ProductAssembly.GetCustomAttribute<T>();
        return attribute is null ? null : selector(attribute);
    }

    private static string ReadReleaseDate()
    {
        string? raw = ReadMetadata(ProductAssembly, "ReleaseDate")
            ?? ReadMetadata(typeof(AppInfo).Assembly, "ReleaseDate");

        return DateTime.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            ? date.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)
            : "—";
    }

    private static string? ReadMetadata(Assembly assembly, string key) =>
        assembly
            .GetCustomAttributes<AssemblyMetadataAttribute>()
            .FirstOrDefault(a => a.Key == key)?
            .Value;
}
