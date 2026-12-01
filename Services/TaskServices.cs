using System;
using DevTaskHubBackend.Data;
using DevTaskHubBackend.Entities;
using DevTaskHubBackend.Exceptions;
using DevTaskHubBackend.Models;
using Microsoft.EntityFrameworkCore;

namespace DevTaskHubBackend.Services;

public interface ITaskServices
{
    Task<bool> CreateTaskAsync(CreateTaskDto createTaskDto, Guid currentUserID, CancellationToken cancellationToken = default);
    Task<List<GetTaskResponseDto>> GetTaskAsync(Guid currentUserID, string? search, string? status, string? priority, Guid? projectId, string? sortBy, string? sortOrder, CancellationToken cancellationToken = default);

    Task<bool> EditTaskAsync(Guid taskID, EditTaskDto editTaskDto, Guid currentUserID, CancellationToken cancellationToken = default);

    Task<bool> AssignTaskAsync(AssignTaskDto assignTaskDto, Guid currentUserID, CancellationToken cancellationToken = default);
    Task<bool> UpdateTaskStatusAsync(Guid taskID, UpdateTaskStatusDto dto, Guid currentUserID, CancellationToken cancellationToken);
    Task<bool> AddTaskCommentAsync(Guid currentUserID, Guid taskID, UpdateTaskCommentDto updateTaskCommentDto, CancellationToken cancellationToken=default);
    Task<TaskDetailsDto> GetTaskDetailsAsync(Guid currentUserID, Guid taskID, CancellationToken cancellationToken = default);
    Task<bool> EditTaskCommentAsync(Guid currentUserID, Guid commentId, UpdateTaskCommentDto request, CancellationToken cancellationToken = default);
    Task<bool> DeleteTaskCommentAsync(Guid currentUserID, Guid commentId, CancellationToken cancellationToken = default);
}

public class TaskServices : ITaskServices
{
    private readonly MySqlDbContext _mySqlDbContext;
    private readonly IActivityLogService _activityLogService;

    public TaskServices(MySqlDbContext mySqlDbContext, IActivityLogService activityLogService)
    {
        _mySqlDbContext = mySqlDbContext;
        _activityLogService = activityLogService;
    }

    public async Task<bool> CreateTaskAsync(CreateTaskDto createTaskDto, Guid currentUserID, CancellationToken cancellationToken)
    {
        var project = await _mySqlDbContext.Projects.AsNoTracking()
            .FirstOrDefaultAsync(p => p.ProjectId == createTaskDto.ProjectID, cancellationToken);
        if (project == null)
        {
            throw new AppException(StatusCodes.Status404NotFound, "Project not found");
        }
        var currentUser = await _mySqlDbContext.Users.AsNoTracking().FirstOrDefaultAsync(u => u.UserID == currentUserID && u.IsActive && !u.IsDeleted, cancellationToken);
        if (currentUser == null)
        {
            throw new AppException(StatusCodes.Status403Forbidden, "User not found or inActive");
        }

        bool isAdmin = currentUser.RoleId == UserRole.Admin.ToId();
        if (!isAdmin && project.AssignedToUserId != currentUserID)
        {
            throw new AppException(StatusCodes.Status403Forbidden, "This project is not assigned to you.");
        }

        var task = new Tasks
        {
            TaskId = Guid.CreateVersion7(),
            ProjectId = createTaskDto.ProjectID,
            Title = createTaskDto.Title.Trim(),
            TaskSummery = createTaskDto.Description?.Trim(),
            Priority = createTaskDto.Priority.ToString(),
            Status = Data.TaskStatus.ToDo.ToString(),
            AssignedToUserId = null,
            CreatedByUserId = currentUserID,
            DueDate = createTaskDto.DueDate,
            CreatedAt = DateTime.UtcNow
        };

        _mySqlDbContext.Tasks.Add(task);
        _activityLogService.Add(project.ProjectId, project.ProjectName, currentUser.UserID, currentUser.FullName, "TaskCreated", $"{currentUser.FullName} created task \"{task.Title}\" in project \"{project.ProjectName}\".", task.TaskId, task.Title);
        await _mySqlDbContext.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<List<GetTaskResponseDto>> GetTaskAsync(Guid currentUserID, string? search, string? status, string? priority, Guid? projectId, string? sortBy, string? sortOrder, CancellationToken cancellationToken)
    {
        var currentUser = await _mySqlDbContext.Users.AsNoTracking().FirstOrDefaultAsync(u => u.UserID == currentUserID && u.IsActive && !u.IsDeleted, cancellationToken);
        if (currentUser == null)
        {
            throw new AppException(StatusCodes.Status403Forbidden, "User not found or inactive.");
        }

        bool isAdmin = currentUser.RoleId == UserRole.Admin.ToId();
        bool isManager = currentUser.RoleId == UserRole.Manager.ToId();
        bool isDevloper = currentUser.RoleId == UserRole.Developer.ToId();


        var query = _mySqlDbContext.Tasks.AsNoTracking().Where(t => _mySqlDbContext.Projects.Any(p => p.ProjectId == t.ProjectId && !p.IsDeleted));


        if (isManager)
        {
            query = query.Where(t => _mySqlDbContext.Projects.Any(p => p.ProjectId == t.ProjectId && p.AssignedToUserId == currentUserID));
        }
        else if (isDevloper)
        {
            query = query.Where(t => t.AssignedToUserId == currentUserID);
        }
        else if (!isAdmin)
        {
            throw new AppException(StatusCodes.Status403Forbidden, "Access denied.");
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(task => task.Title.Contains(term));
        }

        if (projectId is Guid selectedProjectId && selectedProjectId != Guid.Empty)
        {
            query = query.Where(task => task.ProjectId == selectedProjectId);
        }

        if (!string.IsNullOrWhiteSpace(status))
        {
            if (!Enum.TryParse<Data.TaskStatus>(status.Trim(), true, out var taskStatus) || !Enum.IsDefined(taskStatus))
            {
                throw new AppException(StatusCodes.Status400BadRequest, "Invalid task status.");
            }

            var statusName = taskStatus.ToString();
            query = query.Where(task => task.Status == statusName);
        }

        if (!string.IsNullOrWhiteSpace(priority))
        {
            if (!Enum.TryParse<TaskPriority>(priority.Trim(), true, out var taskPriority) || !Enum.IsDefined(taskPriority))
            {
                throw new AppException(StatusCodes.Status400BadRequest, "Invalid task priority.");
            }

            var priorityName = taskPriority.ToString();
            query = query.Where(task => task.Priority == priorityName);
        }

        var descending = !string.Equals(sortOrder, "asc", StringComparison.OrdinalIgnoreCase);
        query = sortBy?.Trim().ToLowerInvariant() switch
        {
            "title" => descending ? query.OrderByDescending(task => task.Title) : query.OrderBy(task => task.Title),
            "status" => descending ? query.OrderByDescending(task => task.Status) : query.OrderBy(task => task.Status),
            "priority" => descending ? query.OrderByDescending(task => task.Priority) : query.OrderBy(task => task.Priority),
            "duedate" => descending ? query.OrderByDescending(task => task.DueDate) : query.OrderBy(task => task.DueDate),
            _ => descending ? query.OrderByDescending(task => task.CreatedAt) : query.OrderBy(task => task.CreatedAt)
        };

        return await query
            .Select(t => new GetTaskResponseDto
            {
                TaskID = t.TaskId,
                ProjectID = t.ProjectId,
                ProjectName = _mySqlDbContext.Projects.Where(p => p.ProjectId == t.ProjectId).Select(p => p.ProjectName).FirstOrDefault() ?? string.Empty,
                Title = t.Title,
                TaskSummary = t.TaskSummery,
                Status = t.Status,
                Priority = t.Priority,
                AssignedToUserId = t.AssignedToUserId,
                AssignedToName = t.AssignedToUserId == null ? null : _mySqlDbContext.Users.Where(u => u.UserID == t.AssignedToUserId).Select(u => u.FullName).FirstOrDefault(),
                CreatedByUserId = t.CreatedByUserId,
                CreatedByName = _mySqlDbContext.Users.Where(u => u.UserID == t.CreatedByUserId).Select(u => u.FullName).FirstOrDefault() ?? string.Empty,
                DueDate = t.DueDate,
                CreatedAt = t.CreatedAt,
                GitHubPRNumber = t.GitHubPRNumber,
                GitHubPRStatus = t.GitHubPRStatus,
                GitHubPRUrl = t.GitHubPRUrl,
                Comment=t.Comment
                
            })
            .ToListAsync(cancellationToken);

    }

    public async Task<bool> EditTaskAsync(Guid taskID, EditTaskDto editTaskDto, Guid currentUserID, CancellationToken cancellationToken)
    {
        var task = await _mySqlDbContext.Tasks.FirstOrDefaultAsync(t => t.TaskId == taskID, cancellationToken);
        if (task == null)
        {
            throw new AppException(StatusCodes.Status404NotFound, "Task not found.");
        }
        var project = await _mySqlDbContext.Projects.AsNoTracking().FirstOrDefaultAsync(p => p.ProjectId == task.ProjectId && !p.IsDeleted, cancellationToken);

        if (project == null)
        {
            throw new AppException(StatusCodes.Status404NotFound, "Project not found.");
        }

        var currentUser = await _mySqlDbContext.Users.AsNoTracking().FirstOrDefaultAsync(u => u.UserID == currentUserID && u.IsActive && !u.IsDeleted, cancellationToken);
        if (currentUser == null)
        {
            throw new AppException(StatusCodes.Status403Forbidden, "User not found or inactive.");
        }

        bool isAdmin = currentUser.RoleId == UserRole.Admin.ToId();
        if (!isAdmin && project.AssignedToUserId != currentUserID)
        {
            throw new AppException(StatusCodes.Status403Forbidden, "You can only edit tasks from your assigned projects.");
        }
        task.Title = editTaskDto.Title.Trim();
        task.TaskSummery = editTaskDto.Description?.Trim();
        task.Priority = editTaskDto.Priority.ToString();
        task.DueDate = editTaskDto.DueDate;
        task.UpdatedAt = DateTime.UtcNow;
        _activityLogService.Add(project.ProjectId, project.ProjectName, currentUser.UserID, currentUser.FullName, "TaskUpdated", $"{currentUser.FullName} updated task \"{task.Title}\" in project \"{project.ProjectName}\".", task.TaskId, task.Title);

        await _mySqlDbContext.SaveChangesAsync(cancellationToken);

        return true;
    }


    public async Task<bool> AssignTaskAsync(AssignTaskDto assignTaskDto, Guid currentUserID, CancellationToken cancellationToken)
    {

        var task = await _mySqlDbContext.Tasks.FirstOrDefaultAsync(t => t.TaskId == assignTaskDto.TaskID, cancellationToken);

        if (task == null)
            throw new AppException(StatusCodes.Status404NotFound, "Task not found.");


        var project = await _mySqlDbContext.Projects.AsNoTracking().FirstOrDefaultAsync(p => p.ProjectId == task.ProjectId && !p.IsDeleted, cancellationToken);

        if (project == null)
            throw new AppException(StatusCodes.Status404NotFound, "Project not found.");


        var currentUser = await _mySqlDbContext.Users.AsNoTracking().FirstOrDefaultAsync(u => u.UserID == currentUserID && u.IsActive && !u.IsDeleted, cancellationToken);

        if (currentUser == null)
            throw new AppException(StatusCodes.Status403Forbidden, "User not found or inactive.");

        bool isAdmin = currentUser.RoleId == UserRole.Admin.ToId();


        if (!isAdmin && project.AssignedToUserId != currentUserID)
            throw new AppException(StatusCodes.Status403Forbidden, "This project is not assigned to you.");


        var developer = await _mySqlDbContext.Users.AsNoTracking().FirstOrDefaultAsync(u => u.UserID == assignTaskDto.DeveloperID && u.RoleId == UserRole.Developer.ToId() && u.IsActive && !u.IsDeleted, cancellationToken);

        if (developer == null)
            throw new AppException(StatusCodes.Status400BadRequest, "Invalid or inactive developer.");

        if (developer.ManagerId != project.AssignedToUserId)
            throw new AppException(StatusCodes.Status400BadRequest, "This developer is not under the project's manager.");

        task.AssignedToUserId = developer.UserID;
        task.UpdatedAt = DateTime.UtcNow;
        _activityLogService.Add(project.ProjectId, project.ProjectName, currentUser.UserID, currentUser.FullName, "TaskAssigned", $"{currentUser.FullName} assigned task \"{task.Title}\" to {developer.FullName}.", task.TaskId, task.Title, developer.UserID);

        await _mySqlDbContext.SaveChangesAsync(cancellationToken);

        return true;
    }
    public async Task<bool> UpdateTaskStatusAsync(Guid taskID, UpdateTaskStatusDto dto, Guid currentUserID, CancellationToken cancellationToken)
    {

        var task = await _mySqlDbContext.Tasks.FirstOrDefaultAsync(t => t.TaskId == taskID, cancellationToken);

        if (task == null)
        {
            throw new AppException(StatusCodes.Status404NotFound, "Task not found.");
        }


        var project = await _mySqlDbContext.Projects.AsNoTracking().FirstOrDefaultAsync(p => p.ProjectId == task.ProjectId && !p.IsDeleted, cancellationToken);

        if (project == null)
        {
            throw new AppException(StatusCodes.Status404NotFound, "Project not found.");
        }


        var currentUser = await _mySqlDbContext.Users.AsNoTracking().FirstOrDefaultAsync(u => u.UserID == currentUserID && u.IsActive && !u.IsDeleted, cancellationToken);

        if (currentUser == null)
        {
            throw new AppException(StatusCodes.Status403Forbidden, "User not found or inactive.");
        }
        bool isAdmin = currentUser.RoleId == UserRole.Admin.ToId();
        bool isManager = currentUser.RoleId == UserRole.Manager.ToId();
        bool isDeveloper = currentUser.RoleId == UserRole.Developer.ToId();

        if (!isAdmin && !(isManager && project.AssignedToUserId == currentUserID) && !(isDeveloper && task.AssignedToUserId == currentUserID))
        {
            throw new AppException(StatusCodes.Status403Forbidden, "You cannot update this task status.");
        }

        task.Status = dto.Status.ToString();
        task.UpdatedAt = DateTime.UtcNow;
        _activityLogService.Add(project.ProjectId, project.ProjectName, currentUser.UserID, currentUser.FullName, "TaskStatusChanged", $"{currentUser.FullName} changed task \"{task.Title}\" status to {task.Status}.", task.TaskId, task.Title, task.AssignedToUserId);

        await _mySqlDbContext.SaveChangesAsync(cancellationToken);

        return true;
    }

    public async Task<bool> AddTaskCommentAsync(Guid currentUserID, Guid taskID, UpdateTaskCommentDto updateTaskCommentDto, CancellationToken cancellationToken)
    {
        var (user, task, project) = await RequireTaskAccessAsync(currentUserID, taskID, cancellationToken);
        var text = RequireCommentText(updateTaskCommentDto.Comment);
        var comment = new TaskComment
        {
            TaskCommentId = Guid.CreateVersion7(),
            TaskId = task.TaskId,
            UserId = user.UserID,
            Comment = text
        };
        await _mySqlDbContext.TaskComments.AddAsync(comment, cancellationToken);
        _activityLogService.Add(project.ProjectId, project.ProjectName, user.UserID, user.FullName, "CommentAdded", $"{user.FullName} commented on task \"{task.Title}\".", task.TaskId, task.Title, task.AssignedToUserId);
        await _mySqlDbContext.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<TaskDetailsDto> GetTaskDetailsAsync(Guid currentUserID, Guid taskID, CancellationToken cancellationToken)
    {
        var (_, task, _) = await RequireTaskAccessAsync(currentUserID, taskID, cancellationToken);
        var details = await _mySqlDbContext.Tasks.AsNoTracking()
            .Where(item => item.TaskId == task.TaskId)
            .Select(item => new TaskDetailsDto
            {
                TaskID = item.TaskId,
                ProjectID = item.ProjectId,
                ProjectName = _mySqlDbContext.Projects.Where(project => project.ProjectId == item.ProjectId).Select(project => project.ProjectName).FirstOrDefault() ?? string.Empty,
                Title = item.Title,
                TaskSummary = item.TaskSummery,
                Status = item.Status,
                Priority = item.Priority,
                AssignedToUserId = item.AssignedToUserId,
                AssignedToName = item.AssignedToUserId == null ? null : _mySqlDbContext.Users.Where(person => person.UserID == item.AssignedToUserId).Select(person => person.FullName).FirstOrDefault(),
                CreatedByUserId = item.CreatedByUserId,
                CreatedByName = _mySqlDbContext.Users.Where(person => person.UserID == item.CreatedByUserId).Select(person => person.FullName).FirstOrDefault() ?? string.Empty,
                DueDate = item.DueDate,
                CreatedAt = item.CreatedAt,
                GitHubPRNumber = item.GitHubPRNumber,
                GitHubPRStatus = item.GitHubPRStatus,
                GitHubPRUrl = item.GitHubPRUrl
            })
            .FirstAsync(cancellationToken);

        details.Comments = await ListCommentsAsync(task.TaskId, cancellationToken);
        return details;
    }

    public async Task<bool> EditTaskCommentAsync(Guid currentUserID, Guid commentId, UpdateTaskCommentDto request, CancellationToken cancellationToken)
    {
        var comment = await GetActiveCommentAsync(commentId, cancellationToken);
        var (user, task, project) = await RequireTaskAccessAsync(currentUserID, comment.TaskId, cancellationToken);
        if (comment.UserId != user.UserID && user.RoleId != UserRole.Admin.ToId())
        {
            throw new AppException(StatusCodes.Status403Forbidden, "You can only edit your own comment.");
        }

        var text = RequireCommentText(request.Comment);
        comment.Comment = text;
        comment.UpdatedAt = DateTime.UtcNow;
        _activityLogService.Add(project.ProjectId, project.ProjectName, user.UserID, user.FullName, "CommentEdited", $"{user.FullName} edited a comment on task \"{task.Title}\".", task.TaskId, task.Title, task.AssignedToUserId);
        await _mySqlDbContext.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<bool> DeleteTaskCommentAsync(Guid currentUserID, Guid commentId, CancellationToken cancellationToken)
    {
        var comment = await GetActiveCommentAsync(commentId, cancellationToken);
        var (user, task, project) = await RequireTaskAccessAsync(currentUserID, comment.TaskId, cancellationToken);
        if (comment.UserId != user.UserID && user.RoleId != UserRole.Admin.ToId())
        {
            throw new AppException(StatusCodes.Status403Forbidden, "You can only delete your own comment.");
        }

        comment.IsDeleted = true;
        comment.UpdatedAt = DateTime.UtcNow;
        _activityLogService.Add(project.ProjectId, project.ProjectName, user.UserID, user.FullName, "CommentDeleted", $"{user.FullName} deleted a comment on task \"{task.Title}\".", task.TaskId, task.Title, task.AssignedToUserId);
        await _mySqlDbContext.SaveChangesAsync(cancellationToken);
        return true;
    }

    private async Task<(User User, Tasks Task, Projects Project)> RequireTaskAccessAsync(Guid userId, Guid taskId, CancellationToken cancellationToken)
    {
        var task = await _mySqlDbContext.Tasks.FirstOrDefaultAsync(item => item.TaskId == taskId && !item.IsDeleted, cancellationToken);
        if (task == null)
        {
            throw new AppException(StatusCodes.Status404NotFound, "Task not found.");
        }

        var project = await _mySqlDbContext.Projects.AsNoTracking().FirstOrDefaultAsync(item => item.ProjectId == task.ProjectId && !item.IsDeleted, cancellationToken);
        if (project == null)
        {
            throw new AppException(StatusCodes.Status404NotFound, "Project not found.");
        }

        var user = await _mySqlDbContext.Users.AsNoTracking().FirstOrDefaultAsync(item => item.UserID == userId && item.IsActive && !item.IsDeleted, cancellationToken);
        if (user == null)
        {
            throw new AppException(StatusCodes.Status403Forbidden, "User not found or inactive.");
        }

        var isAdmin = user.RoleId == UserRole.Admin.ToId();
        var isManager = user.RoleId == UserRole.Manager.ToId() && project.AssignedToUserId == userId;
        var isDeveloper = user.RoleId == UserRole.Developer.ToId() && task.AssignedToUserId == userId;
        if (!isAdmin && !isManager && !isDeveloper)
        {
            throw new AppException(StatusCodes.Status403Forbidden, "You cannot access this task.");
        }

        return (user, task, project);
    }

    private async Task<TaskComment> GetActiveCommentAsync(Guid commentId, CancellationToken cancellationToken)
    {
        var comment = await _mySqlDbContext.TaskComments.FirstOrDefaultAsync(item => item.TaskCommentId == commentId, cancellationToken);
        if (comment == null)
        {
            throw new AppException(StatusCodes.Status404NotFound, "Comment not found.");
        }

        return comment;
    }

    private async Task<List<TaskCommentDto>> ListCommentsAsync(Guid taskId, CancellationToken cancellationToken)
    {
        return await (
            from comment in _mySqlDbContext.TaskComments.AsNoTracking()
            join user in _mySqlDbContext.Users.AsNoTracking() on comment.UserId equals user.UserID
            where comment.TaskId == taskId
            orderby comment.CreatedAt
            select new TaskCommentDto
            {
                TaskCommentId = comment.TaskCommentId,
                TaskId = comment.TaskId,
                UserId = comment.UserId,
                UserName = user.FullName,
                Comment = comment.Comment,
                CreatedAt = comment.CreatedAt,
                UpdatedAt = comment.UpdatedAt
            }).ToListAsync(cancellationToken);
    }

    private static string RequireCommentText(string? comment)
    {
        var text = comment?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(text))
        {
            throw new AppException(StatusCodes.Status400BadRequest, "Comment is required.");
        }

        if (text.Length > 2000)
        {
            throw new AppException(StatusCodes.Status400BadRequest, "Comment cannot exceed 2000 characters.");
        }

        return text;
    }
}
