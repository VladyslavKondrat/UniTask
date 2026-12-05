using UniTask.TaskManagement.Application.Features.Tasks.Commands.CreateTaskRequest;
using UniTask.TaskManagement.Application.Features.Tasks.Commands.PublishTask;
using UniTask.TaskManagement.Application.Features.Tasks.Queries.ExploreTasks;
using UniTask.TaskManagement.Infrastructure;
using UniTask.TaskManagement.Infrastructure.Persistence.Seeders;
using UniTask.TaskManagement.Presentation;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddOpenApi();
builder.Services.AddExceptionHandler<TaskManagementExceptionHandler>();
builder.Services.AddProblemDetails();

builder.Services.AddScoped<CreateTaskRequestHandler>();
builder.Services.AddScoped<PublishTaskHandler>();
builder.Services.AddScoped<ExploreTasksQueryHandler>();
builder.Services.AddTaskManagementInfrastructure(builder.Configuration);

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();

    await using var scope = app.Services.CreateAsyncScope();
    var seeder = scope.ServiceProvider.GetRequiredService<ITaskManagementDataSeeder>();
    await seeder.SeedAsync();
}

app.UseHttpsRedirection();
app.UseExceptionHandler();
app.UseAuthorization();
app.MapControllers();

app.Run();

public partial class Program
{
}
