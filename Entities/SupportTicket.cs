using System.ComponentModel.DataAnnotations;
using DevTaskHubBackend.Data;

namespace DevTaskHubBackend.Entities;

public class SupportTicket : BaseEntity
{
    [Key]
    public Guid SupportTicketId { get; set; }

    public Guid RaisedByUserId { get; set; }

    public string IssueType { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public string Status { get; set; } = SupportTicketStatuses.Open;
}