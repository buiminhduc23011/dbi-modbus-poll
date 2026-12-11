namespace DBI.ModbusPoll.Core;

public static class RecentConnectionList
{
    public static List<ConnectionProfile> Merge(IEnumerable<ConnectionProfile> existing, ConnectionProfile newest, int max = 10)
        => existing.Prepend(newest).DistinctBy(profile => profile.Id).Take(max).ToList();
}
