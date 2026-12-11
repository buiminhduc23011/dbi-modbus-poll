using DBI.ModbusPoll.Core;

namespace DBI.ModbusPoll.Tests;

public sealed class RecentConnectionTests
{
    private readonly ConnectionProfile _a = new() { Id = "A" };
    private readonly ConnectionProfile _b = new() { Id = "B" };
    private readonly ConnectionProfile _c = new() { Id = "C" };

    [Fact]
    public void EmptyListGetsNewest()
        => Assert.Same(_a, Assert.Single(RecentConnectionList.Merge([], _a)));

    [Fact]
    public void NewProfilePrecedesExistingProfiles()
        => Assert.Equal(new[] { _c, _a, _b }, RecentConnectionList.Merge([_a, _b], _c));

    [Fact]
    public void SameIdReplacesOldInstance()
    {
        var updated = _a.Clone();
        updated.Name = "Updated";
        Assert.Equal(new[] { updated, _b }, RecentConnectionList.Merge([_a, _b], updated));
    }

    [Fact]
    public void ExistingDuplicatesKeepFirstOccurrence()
        => Assert.Equal(new[] { _c, _a, _b }, RecentConnectionList.Merge([_a, _b, _a.Clone(), _b.Clone()], _c));

    [Fact]
    public void DefaultLimitKeepsNewestTen()
    {
        var existing = Enumerable.Range(1, 12).Select(i => new ConnectionProfile { Id = i.ToString() }).ToArray();
        Assert.Equal(existing.Take(9).Prepend(_a), RecentConnectionList.Merge(existing, _a));
    }
}
