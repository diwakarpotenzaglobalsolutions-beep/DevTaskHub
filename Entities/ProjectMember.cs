using System.ComponentModel.DataAnnotations;

namespace DevTaskHubBackend.Entities;

public class ProjectMember : BaseEntity, ICompanyScoped
{
    public Guid CompanyId { get; set; }

    [Key]
    public Guid ProjectMemberId { get; set; }

    public Guid ProjectId { get; set; }

    public Guid UserId { get; set; }
}
