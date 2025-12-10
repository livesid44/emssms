using System.Text;
using CampaignManager.Api.Services;
using CampaignManager.Data.Context;
using CampaignManager.Data.Repositories;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo { Title = "Campaign Manager API", Version = "v1" });
    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Description = "JWT Authorization header using the Bearer scheme.",
        Name = "Authorization",
        In = ParameterLocation.Header,
        Type = SecuritySchemeType.ApiKey,
        Scheme = "Bearer"
    });
    c.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference
                {
                    Type = ReferenceType.SecurityScheme,
                    Id = "Bearer"
                }
            },
            Array.Empty<string>()
        }
    });
});

// Database
builder.Services.AddDbContext<CampaignDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

// Unit of Work and Repository
builder.Services.AddScoped<IUnitOfWork, UnitOfWork>();

// HTTP Context Accessor
builder.Services.AddHttpContextAccessor();

// Services
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<IUserService, UserService>();
builder.Services.AddScoped<IProjectService, ProjectService>();
builder.Services.AddScoped<ICampaignService, CampaignService>();
builder.Services.AddScoped<ILeadService, LeadService>();
builder.Services.AddScoped<IDashboardService, DashboardService>();
builder.Services.AddScoped<IDataAccessService, DataAccessService>();
builder.Services.AddScoped<IAuditService, AuditService>();

// HTTP Client Factory for Voice API calls
builder.Services.AddHttpClient();

// Background Scheduler Services for Email and Voice
builder.Services.AddHostedService<EmailSchedulerService>();
builder.Services.AddHostedService<VoiceSchedulerService>();

// Authentication
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = builder.Configuration["JwtSettings:Issuer"],
            ValidAudience = builder.Configuration["JwtSettings:Audience"],
            IssuerSigningKey = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(builder.Configuration["JwtSettings:SecretKey"]!))
        };
    });

builder.Services.AddAuthorization();

// CORS for Blazor WebAssembly
// Get allowed origins from configuration, with fallback defaults
var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() 
    ?? new[] { "https://localhost:5001", "http://localhost:5000", "https://localhost:7110", "http://localhost:7110" };

builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowBlazor", policy =>
    {
        policy.WithOrigins(allowedOrigins)
              .AllowAnyMethod()
              .AllowAnyHeader()
              .AllowCredentials();
    });
});

var app = builder.Build();

// Configure path base for sub-application hosting (e.g., https://domain.com/api)
var pathBase = builder.Configuration["PathBase"] ?? "";
if (!string.IsNullOrEmpty(pathBase))
{
    app.UsePathBase(pathBase);
}

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
    app.UseHttpsRedirection();
}
else
{
    // Enable Swagger in production for API testing
    app.UseSwagger();
    app.UseSwaggerUI();
    
    // Don't use HTTPS redirection in production when behind a reverse proxy (IIS/nginx)
    // The reverse proxy handles HTTPS termination
}
app.UseCors("AllowBlazor");
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

// Initialize database
using (var scope = app.Services.CreateScope())
{
    var dbContext = scope.ServiceProvider.GetRequiredService<CampaignDbContext>();
    var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();
    var configuration = scope.ServiceProvider.GetRequiredService<IConfiguration>();
    
    // Log the connection string being used (mask password if present)
    var connectionString = configuration.GetConnectionString("DefaultConnection");
    var maskedConnectionString = connectionString?.Contains("Password=") == true 
        ? System.Text.RegularExpressions.Regex.Replace(connectionString, @"Password=[^;]*", "Password=***")
        : connectionString;
    logger.LogInformation("Using connection string: {ConnectionString}", maskedConnectionString);
    logger.LogInformation("Configuration file path: {Path}", AppContext.BaseDirectory);
    
    try
    {
        // Try to ensure database is created
        var created = await dbContext.Database.EnsureCreatedAsync();
        if (created)
        {
            logger.LogInformation("Database created successfully with seed data.");
        }
        else
        {
            logger.LogInformation("Database already exists.");
        }
        
        // Verify the schema by performing simple queries on multiple tables
        // This will throw an exception if columns are missing
        var userQuery = await dbContext.Users.Take(1).Select(u => new { u.Id, u.FirstName, u.LastName, u.Email }).ToListAsync();
        
        // Also verify Campaign table schema for new scheduler columns
        var campaignQuery = await dbContext.Campaigns.Take(1).Select(c => new { c.Id, c.IsSchedulerEnabled, c.LastProcessedAt, c.NextScheduledAt, c.Channels }).ToListAsync();
        
        // Verify CampaignLead table schema for new status columns
        var leadQuery = await dbContext.CampaignLeads.Take(1).Select(l => new { l.Id, l.EmailStatus, l.CallStatus, l.EmailAttempts, l.CallAttempts }).ToListAsync();
        
        // Verify Project table schema for new authentication columns
        var projectQuery = await dbContext.Projects.Take(1).Select(p => new { p.Id, p.AuthenticationType, p.LdapServer, p.SamlEntityId }).ToListAsync();
        
        // Verify SchedulerLog table exists
        var logQuery = await dbContext.SchedulerLogs.Take(1).Select(l => new { l.Id, l.CampaignId, l.LogType, l.Channel, l.Status }).ToListAsync();
        
        // Verify CampaignField table schema for new channel mapping columns
        var fieldQuery = await dbContext.CampaignFields.Take(1).Select(f => new { f.Id, f.UseForEmail, f.UseForVoice }).ToListAsync();
        
        // Verify CampaignApiConfig table schema for new Voice API columns
        var apiConfigQuery = await dbContext.CampaignApiConfigs.Take(1).Select(a => new { a.Id, a.VoiceRequestTemplate, a.VoiceHttpMethod, a.VoiceHeaders }).ToListAsync();
        
        // Verify CampaignStrategy table schema for new journey sequencing columns
        var strategyQuery = await dbContext.CampaignStrategies.Take(1).Select(s => new { s.Id, s.ChannelSequence, s.DelayAfterUploadMinutes, s.DelayBetweenChannelsMinutes }).ToListAsync();
        
        // Verify Campaign table has Script column
        var campaignScriptQuery = await dbContext.Campaigns.Take(1).Select(c => new { c.Id, c.Script }).ToListAsync();
        
        // Verify CampaignDispositions table exists
        var dispositionQuery = await dbContext.CampaignDispositions.Take(1).Select(d => new { d.Id, d.CampaignId, d.Code, d.Name }).ToListAsync();
        
        // Verify EmailTemplates table exists
        var templateQuery = await dbContext.EmailTemplates.Take(1).Select(t => new { t.Id, t.CampaignId, t.Name, t.Subject }).ToListAsync();
        
        logger.LogInformation("Database schema verified successfully. Found {UserCount} users, {CampaignCount} campaigns, {LeadCount} leads, {ProjectCount} projects.", 
            userQuery.Count, campaignQuery.Count, leadQuery.Count, projectQuery.Count);
    }
    catch (Microsoft.Data.SqlClient.SqlException ex) when (ex.Message.Contains("Invalid column name") || ex.Message.Contains("Invalid object name"))
    {
        // Schema is outdated - recreate the database
        logger.LogWarning("Database schema is outdated. Recreating database...");
        
        await dbContext.Database.EnsureDeletedAsync();
        await dbContext.Database.EnsureCreatedAsync();
        
        logger.LogInformation("Database recreated successfully with new schema and seed data.");
    }
    catch (Exception ex)
    {
        logger.LogError(ex, "Error initializing database: {Message}", ex.Message);
        throw;
    }
}

app.Run();
