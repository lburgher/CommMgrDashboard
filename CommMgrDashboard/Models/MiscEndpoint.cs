namespace CommMgrDashboard.Models;

// The MONITOR tab's endpoint list, read from App_Data/DashboardMiscEndpoints.json.

public class MiscEndpoint
{
    public List<Group> Groups { get; set; }
}

public class Group
{
    public string GroupName { get; set; }
    public List<SubGroup> SubGroups { get; set; }
}

public class SubGroup
{
    public string SubGroupName { get; set; }
    public List<EndPoint> EndPoints { get; set; }
}

public class EndPoint
{
    public string Name { get; set; }
    public string ApiPath { get; set; }
    public string Dynamic { get; set; }
    public string Title { get; set; }
    public string AutoLoad { get; set; }
}
