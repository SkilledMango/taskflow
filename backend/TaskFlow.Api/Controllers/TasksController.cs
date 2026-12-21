using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TaskFlow.Api.Dtos;
using TaskFlow.Api.Models;
using TaskFlow.Api.Services;

namespace TaskFlow.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/[controller]")]
public class TasksController : ControllerBase
{
    private readonly TaskService _tasks;

    public TasksController(TaskService tasks)
    {
        _tasks = tasks;
    }

    // The JWT "sub" claim may arrive as ClaimTypes.NameIdentifier depending on
    // the handler's inbound claim mapping, so check both.
    private int CurrentUserId =>
        int.Parse((User.FindFirst(JwtRegisteredClaimNames.Sub)
            ?? User.FindFirst(ClaimTypes.NameIdentifier))!.Value);

    [HttpGet]
    public async Task<ActionResult<List<TaskResponse>>> GetAll(
        [FromQuery] TaskState? status,
        [FromQuery] TaskPriority? priority)
    {
        var tasks = await _tasks.ListAsync(CurrentUserId, status, priority);
        return Ok(tasks.Select(TaskResponse.FromEntity).ToList());
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<TaskResponse>> GetById(int id)
    {
        var task = await _tasks.GetAsync(CurrentUserId, id);
        if (task is null)
            return NotFound();

        return Ok(TaskResponse.FromEntity(task));
    }

    [HttpPost]
    public async Task<ActionResult<TaskResponse>> Create(CreateTaskRequest request)
    {
        var task = await _tasks.CreateAsync(CurrentUserId, request);
        var response = TaskResponse.FromEntity(task);
        return CreatedAtAction(nameof(GetById), new { id = task.Id }, response);
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<TaskResponse>> Update(int id, UpdateTaskRequest request)
    {
        var task = await _tasks.UpdateAsync(CurrentUserId, id, request);
        if (task is null)
            return NotFound();

        return Ok(TaskResponse.FromEntity(task));
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var deleted = await _tasks.DeleteAsync(CurrentUserId, id);
        if (!deleted)
            return NotFound();

        return NoContent();
    }
}
