using System.ComponentModel.DataAnnotations;

namespace DevTaskHubBackend.Entities;

public class SupportTicketRecipient
{
    [Key]
    public Guid SupportTicketRecipientId { get; set; }

    public Guid SupportTicketId { get; set; }

    public Guid UserId { get; set; }
}