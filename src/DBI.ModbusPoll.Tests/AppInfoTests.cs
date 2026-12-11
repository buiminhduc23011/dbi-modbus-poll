using DBI.ModbusPoll.Core;

namespace DBI.ModbusPoll.Tests;

public class AppInfoTests
{
    [Fact]
    public void VersionAndReleaseDateComeFromBuildMetadata()
    {
        Assert.Matches(@"^\d+\.\d+\.\d+", AppInfo.Version);
        Assert.Matches(@"^\d{2}/\d{2}/\d{4}$", AppInfo.ReleaseDate);
    }

    [Fact]
    public void FooterCarriesVersionReleaseDateAndWebsite()
    {
        Assert.Matches(@"^v\d+\.\d+\.\d+", AppInfo.FooterText);
        Assert.Contains(AppInfo.ReleaseDate, AppInfo.FooterText);
        Assert.Contains(AppInfo.WebsiteDisplay, AppInfo.FooterText);
        Assert.Equal("https://dbivn.com/", AppInfo.WebsiteUrl);
    }
}
