using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using TaskFlow.Api.Data;
using TaskFlow.Api.Dtos;
using TaskFlow.Api.Models;
using TaskFlow.Api.Services;

namespace TaskFlow.Tests;

/// <summary>
/// Unit tests for TaskService against a real (in-memory) SQLite database.
/// </summary>
public class TaskServiceTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly AppDbContext _db;
    private readonly TaskService _service;
    private readonly int _aliceId;
    private readonly int _bobId;

    public TaskServiceTests()
    {
        _connection = new SqliteConnection("Data Source=:memory:");
        _connection.Open();

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(_connection)
            .Options;
        _db = new AppDbContext(options);
        _db.Database.EnsureCreated();
        _service = new TaskService(_db);

        var alice = new User { Email = "alice@example.com", PasswordHash = "hash" };
        var bob = new User { Email = "bob@example.com", PasswordHash = "hash" };
        _db.Users.AddRange(alice, bob);
        _db.SaveChanges();
        _aliceId = alice.Id;
        _bobId = bob.Id;
    }

    private CreateTaskRequest Sample(
        string title = "Write tests",
        TaskState status = TaskState.Todo,
        TaskPriority priority = TaskPriority.Medium) => new()
        {
            Title = title,
            Description = "Cover the service layer",
            Status = status,
            Priority = priority
        };

    [Fact]
    public async Task Create_AssignsOwnerAndTimestamps()
    {
        var task = await _service.CreateAsync(_aliceId, Sample());

        Assert.True(task.Id > 0);
        Assert.Equal(_aliceId, task.UserId);
        Assert.Equal("Write tests", task.Title);
        Assert.Equal(task.CreatedAt, task.UpdatedAt);
    }

    [Fact]
    public async Task List_ReturnsOnlyOwnTasks()
    {
        await _service.CreateAsync(_aliceId, Sample("Alice task"));
        await _service.CreateAsync(_bobId, Sample("Bob task"));

        var aliceTasks = await _service.ListAsync(_aliceId, null, null);

        Assert.Single(aliceTasks);
        Assert.Equal("Alice task", aliceTasks[0].Title);
    }

    [Fact]
    public async Task List_FiltersByStatusAndPriority()
    {
        await _service.CreateAsync(_aliceId, Sample("A", TaskState.Todo, TaskPriority.High));
        await _service.CreateAsync(_aliceId, Sample("B", TaskState.Done, TaskPriority.High));
        await _service.CreateAsync(_aliceId, Sample("C", TaskState.Todo, TaskPriority.Low));

        var filtered = await _service.ListAsync(_aliceId, TaskState.Todo, TaskPriority.High);

        Assert.Single(filtered);
        Assert.Equal("A", filtered[0].Title);
    }

    [Fact]
    public async Task Get_OtherUsersTask_ReturnsNull()
    {
        var task = await _service.CreateAsync(_aliceId, Sample());

        var result = await _service.GetAsync(_bobId, task.Id);

        Assert.Null(result);
    }

    [Fact]
    public async Task Update_ChangesFields()
    {
        var task = await _service.CreateAsync(_aliceId, Sample());

        var updated = await _service.UpdateAsync(_aliceId, task.Id, new UpdateTaskRequest
        {
            Title = "Write more tests",
            Description = null,
            Status = TaskState.InProgress,
            Priority = TaskPriority.High,
            DueDate = new DateTime(2026, 12, 31)
        });

        Assert.NotNull(updated);
        Assert.Equal("Write more tests", updated!.Title);
        Assert.Equal(TaskState.InProgress, updated.Status);
        Assert.Equal(TaskPriority.High, updated.Priority);
        Assert.Null(updated.Description);
        Assert.True(updated.UpdatedAt >= updated.CreatedAt);
    }

    [Fact]
    public async Task Update_OtherUsersTask_ReturnsNullAndDoesNotModify()
    {
        var task = await _service.CreateAsync(_aliceId, Sample("Original"));

        var result = await _service.UpdateAsync(_bobId, task.Id, new UpdateTaskRequest
        {
            Title = "Hijacked",
            Status = TaskState.Done,
            Priority = TaskPriority.Low
        });

        Assert.Null(result);
        var stored = await _service.GetAsync(_aliceId, task.Id);
        Assert.Equal("Original", stored!.Title);
    }

    [Fact]
    public async Task Delete_RemovesTask()
    {
        var task = await _service.CreateAsync(_aliceId, Sample());

        var deleted = await _service.DeleteAsync(_aliceId, task.Id);

        Assert.True(deleted);
        Assert.Null(await _service.GetAsync(_aliceId, task.Id));
    }

    [Fact]
    public async Task Delete_OtherUsersTask_ReturnsFalse()
    {
        var task = await _service.CreateAsync(_aliceId, Sample());

        var deleted = await _service.DeleteAsync(_bobId, task.Id);

        Assert.False(deleted);
        Assert.NotNull(await _service.GetAsync(_aliceId, task.Id));
    }

    public void Dispose()
    {
        _db.Dispose();
        _connection.Dispose();
    }
}
