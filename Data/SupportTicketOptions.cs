namespace DevTaskHubBackend.Data;

public static class SupportTicketIssueTypes
{
    public const string CheckIn = "CheckIn";
    public const string CheckOut = "CheckOut";
    public const string SystemIssue = "SystemIssue";
    public const string SalarySlip = "SalarySlip";
    public const string Other = "Other";

    public static readonly string[] All =
    [
        CheckIn,
        CheckOut,
        SystemIssue,
        SalarySlip,
        Other
    ];
}

public static class SupportTicketStatuses
{
    public const string Open = "Open";
    public const string Closed = "Closed";

    public static readonly string[] All = [Open, Closed];
}