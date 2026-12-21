using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using TaskFlow.Api.Data;
using TaskFlow.Api.Dtos;
using TaskFlow.Api.Models;

namespace TaskFlow.Tests;

/// <summary>
/// Boots the real API against an in-memory SQLite database.
/// </summary>
public class TaskFlowApiFactory : WebApplicationFactory<Program>, IDisposable
{
    private readonly SqliteConnection _connection = new("Data Source=:memory:");

    protected override void ConfigureWebHost(Microsoft.AspNetCore.Hosting.IWebHostBuilder builder)
    {
        _connection.Open();

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<AppDbContext>>();
            services.RemoveAll<AppDbContext>();

            services.AddDbContext<AppDbContext>(options =>
                options.UseSqlite(_connection));
        });
    }

    void IDisposable.Dispose()
    {
        _connection.Dispose();
        base.Dispose();
    }
}

public class ApiIntegrationTests : IClassFixture<TaskFlowApiFactory>
{
    // Match the API's JSON settings (enums as strings).
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly TaskFlowApiFactory _factory;

    public ApiIntegrationTests(TaskFlowApiFactory factory)
    {
        _factory = factory;
    }

    private async Task<HttpClient> RegisterAndLoginAsync(string email)
    {
        var client = _factory.CreateClient();

        var register = await client.PostAsJsonAsync("/api/auth/register", new RegisterRequest { Email = email, Password = "password123" }, JsonOptions);
        Assert.Equal(HttpStatusCode.Created, register.StatusCode);

        var auth = await register.Content.ReadFromJsonAsync<AuthResponse>(JsonOptions);
        Assert.NotNull(auth);
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", auth!.Token);
        return client;
    }

    [Fact]
    public async Task FullFlow_RegisterCreateListUpdateDelete()
    {
        var client = await RegisterAndLoginAsync($"flow-{Guid.NewGuid():N}@example.com");

        // Create
        var createResponse = await client.PostAsJsonAsync("/api/tasks", new CreateTaskRequest
        {
            Title = "Ship TaskFlow",
            Description = "Finish the portfolio project",
            Status = TaskState.Todo,
            Priority = TaskPriority.High
        }, JsonOptions);
        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        var created = await createResponse.Content.ReadFromJsonAsync<TaskResponse>(JsonOptions);
        Assert.NotNull(created);
        Assert.Equal("Ship TaskFlow", created!.Title);

        // List
        var list = await client.GetFromJsonAsync<List<TaskResponse>>("/api/tasks", JsonOptions);
        Assert.NotNull(list);
        Assert.Contains(list!, t => t.Id == created.Id);

        // Update
        var updateResponse = await client.PutAsJsonAsync($"/api/tasks/{created.Id}", new UpdateTaskRequest
            {
                Title = "Ship TaskFlow v1",
                Status = TaskState.Done,
                Priority = TaskPriority.High
            }, JsonOptions);
        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);
        var updated = await updateResponse.Content.ReadFromJsonAsync<TaskResponse>(JsonOptions);
        Assert.Equal(TaskState.Done, updated!.Status);

        // Delete
        var deleteResponse = await client.DeleteAsync($"/api/tasks/{created.Id}");
        Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);

        var getResponse = await client.GetAsync($"/api/tasks/{created.Id}");
        Assert.Equal(HttpStatusCode.NotFound, getResponse.StatusCode);
    }

    [Fact]
    public async Task Unauthenticated_RequestsReturn401()
    {
        var client = _factory.CreateClient();

        var response = await client.GetAsync("/api/tasks");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task CrossUser_CannotSeeOrModifyOthersTask()
    {
        var alice = await RegisterAndLoginAsync($"alice-{Guid.NewGuid():N}@example.com");
        var bob = await RegisterAndLoginAsync($"bob-{Guid.NewGuid():N}@example.com");

        var createResponse = await alice.PostAsJsonAsync("/api/tasks", new CreateTaskRequest { Title = "Alice only" }, JsonOptions);
        var created = await createResponse.Content.ReadFromJsonAsync<TaskResponse>(JsonOptions);

        // Bob gets 404 everywhere — the task's existence is not leaked.
        Assert.Equal(HttpStatusCode.NotFound,
            (await bob.GetAsync($"/api/tasks/{created!.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await bob.PutAsJsonAsync($"/api/tasks/{created.Id}", new UpdateTaskRequest { Title = "Hijack" }, JsonOptions)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await bob.DeleteAsync($"/api/tasks/{created.Id}")).StatusCode);

        var bobList = await bob.GetFromJsonAsync<List<TaskResponse>>("/api/tasks", JsonOptions);
        Assert.DoesNotContain(bobList!, t => t.Id == created.Id);
    }

    [Fact]
    public async Task Register_DuplicateEmail_Returns409()
    {
        var client = _factory.CreateClient();
        var email = $"dup-{Guid.NewGuid():N}@example.com";
        var payload = new RegisterRequest { Email = email, Password = "password123" };

        var first = await client.PostAsJsonAsync("/api/auth/register", payload, JsonOptions);
        var second = await client.PostAsJsonAsync("/api/auth/register", payload, JsonOptions);

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
    }

    [Fact]
    public async Task Login_WrongPassword_Returns401()
    {
        var client = _factory.CreateClient();
        var email = $"login-{Guid.NewGuid():N}@example.com";
        await client.PostAsJsonAsync("/api/auth/register", new RegisterRequest { Email = email, Password = "password123" }, JsonOptions);

        var response = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest { Email = email, Password = "wrong-password" }, JsonOptions);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Create_EmptyTitle_Returns400()
    {
        var client = await RegisterAndLoginAsync($"valid-{Guid.NewGuid():N}@example.com");

        var response = await client.PostAsJsonAsync("/api/tasks", new CreateTaskRequest { Title = "" }, JsonOptions);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task List_FilterByStatus_Works()
    {
        var client = await RegisterAndLoginAsync($"filter-{Guid.NewGuid():N}@example.com");
        await client.PostAsJsonAsync("/api/tasks", new CreateTaskRequest { Title = "Open one", Status = TaskState.Todo }, JsonOptions);
        await client.PostAsJsonAsync("/api/tasks", new CreateTaskRequest { Title = "Finished one", Status = TaskState.Done }, JsonOptions);

        var done = await client.GetFromJsonAsync<List<TaskResponse>>("/api/tasks?status=Done", JsonOptions);

        Assert.NotNull(done);
        Assert.All(done!, t => Assert.Equal(TaskState.Done, t.Status));
        Assert.Contains(done!, t => t.Title == "Finished one");
    }
}
