namespace DevTaskHubBackend.Entities;

public class SupportTicketComment : BaseEntity, ICompanyScoped
{
    public Guid SupportTicketCommentId { get; set; }
    public Guid CompanyId { get; set; }
    public Guid SupportTicketId { get; set; }
    public Guid AuthorUserId { get; set; }
    public string Text { get; set; } = string.Empty;
}
