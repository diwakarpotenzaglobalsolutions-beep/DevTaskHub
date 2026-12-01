using System.ComponentModel.DataAnnotations;
using DevTaskHubBackend.Data;

namespace DevTaskHubBackend.Models;

public class CreateSupportTicketDto
{
    [Required]
    public string IssueType { get; set; } = string.Empty;

    [Required]
    [StringLength(2000, MinimumLength = 5)]
    public string Description { get; set; } = string.Empty;
}

public class SupportTicketListDto
{
    public Guid TicketId { get; set; }
    public string IssueType { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public Guid RaisedByUserId { get; set; }
    public string RaisedByName { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
}

public class CreateSupportTicketCommentDto
{
    [Required, StringLength(2000)]
    public string Text { get; set; } = string.Empty;
}

public sealed record SupportTicketCommentDto(Guid CommentId, Guid AuthorUserId, string Text, DateTime CreatedAt);
