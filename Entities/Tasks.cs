using System.ComponentModel.DataAnnotations;
using DevTaskHubBackend.Data;
using TaskStatus = DevTaskHubBackend.Data.TaskStatus;

namespace DevTaskHubBackend.Entities;

public class Tasks : BaseEntity, ICompanyScoped
{
    public Guid CompanyId { get; set; }

    [Key]
    public Guid TaskId { get; set; }

    public Guid ProjectId { get; set; }

    public Guid? AssignedToUserId { get; set; }

    public Guid CreatedByUserId { get; set; }

    public string Title { get; set; } = string.Empty;

    public string? TaskSummery { get; set; }

    public string? Comment { get; set; }

    public string Status { get; set; } = nameof(TaskStatus.ToDo);

    public string Priority { get; set; } = nameof(TaskPriority.Medium);

    public DateTime? DueDate { get; set; }

    public int? GitHubPRNumber { get; set; }

    public string? GitHubPRStatus { get; set; }

    public string? GitHubPRUrl { get; set; }

    public DateTime? LastSyncedAt { get; set; }

    public bool IsDeleted { get; set; }

    public uint RowVersion { get; set; }
}
