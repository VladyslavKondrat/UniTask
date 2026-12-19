using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using UniTask.ApplicationFulfillment.Application.Features.Applications.Commands.CancelApplication;
using UniTask.ApplicationFulfillment.Application.Features.Applications.Commands.CreateApplication;
using UniTask.ApplicationFulfillment.Application.Features.Applications.Commands.DeleteApplication;
using UniTask.ApplicationFulfillment.Application.Features.Applications.Queries.GetApplicationById;
using UniTask.ApplicationFulfillment.Application.Features.Applications.Queries.GetOpenApplications;
using UniTask.ApplicationFulfillment.Application.Ports;
using UniTask.ApplicationFulfillment.Infrastructure;
using UniTask.ApplicationFulfillment.Presentation;
using UniTask.ApplicationFulfillment.Presentation.Security;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddOpenApi();
builder.Services.AddExceptionHandler<ApplicationFulfillmentExceptionHandler>();
builder.Services.AddProblemDetails();

builder.Services.AddOptions<JwtOptions>()
    .BindConfiguration(JwtOptions.SectionName)
    .ValidateDataAnnotations()
    .ValidateOnStart();

builder.Services.AddSingleton<JwtTokenGenerator>();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUserContext, HttpCurrentUserContext>();

var jwtOptions = builder.Configuration
    .GetSection(JwtOptions.SectionName)
    .Get<JwtOptions>()
    ?? throw new InvalidOperationException("Missing 'Jwt' configuration section.");

if (string.IsNullOrWhiteSpace(jwtOptions.SigningKey) || jwtOptions.SigningKey.Length < 32)
{
    throw new InvalidOperationException("Jwt:SigningKey must be at least 32 characters (256 bits) long.");
}

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwtOptions.Issuer,
            ValidateAudience = true,
            ValidAudience = jwtOptions.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtOptions.SigningKey)),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(30),
            NameClaimType = "sub",
            RoleClaimType = "role"
        };
    });

builder.Services.AddAuthorizationBuilder()
    .AddPolicy(AuthorizationPolicies.CanManageApplications, policy =>
    {
        policy.RequireAuthenticatedUser();
        policy.RequireRole("Customer", "Student", "Admin");
    })
    .AddPolicy(AuthorizationPolicies.CanPerformSupportActions, policy =>
    {
        policy.RequireAuthenticatedUser();
        policy.RequireAssertion(context =>
            context.User.IsInRole("Admin") ||
            (context.User.IsInRole("Support") &&
             context.User.FindAll("scope")
                 .SelectMany(claim => claim.Value.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                 .Contains("applications.manage", StringComparer.Ordinal)));
    });

builder.Services.AddApplicationFulfillmentInfrastructure(builder.Configuration);
builder.Services.AddScoped<GetOpenApplicationsQueryHandler>();
builder.Services.AddScoped<GetApplicationByIdQueryHandler>();
builder.Services.AddScoped<CreateApplicationHandler>();
builder.Services.AddScoped<CancelApplicationHandler>();
builder.Services.AddScoped<DeleteApplicationHandler>();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();

app.UseExceptionHandler();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();

public partial class Program
{
}
