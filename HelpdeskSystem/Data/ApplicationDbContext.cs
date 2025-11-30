using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using HelpdeskSystem.Models;

namespace HelpdeskSystem.Data;

public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    public DbSet<Application> Applications => Set<Application>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<SubCategory> SubCategories => Set<SubCategory>();
    public DbSet<Ticket> Tickets => Set<Ticket>();
    public DbSet<TicketAttachment> TicketAttachments => Set<TicketAttachment>();
    public DbSet<TicketComment> TicketComments => Set<TicketComment>();
    public DbSet<EmailTemplate> EmailTemplates => Set<EmailTemplate>();
    public DbSet<SmtpConfiguration> SmtpConfigurations => Set<SmtpConfiguration>();
    public DbSet<SlaConfiguration> SlaConfigurations => Set<SlaConfiguration>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<AutoAssignmentRule> AutoAssignmentRules => Set<AutoAssignmentRule>();
    public DbSet<LdapConfiguration> LdapConfigurations => Set<LdapConfiguration>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        // Ticket configuration
        builder.Entity<Ticket>(entity =>
        {
            entity.HasIndex(e => e.TicketNumber).IsUnique();
            entity.HasIndex(e => e.RequesterEmail);
            entity.HasIndex(e => e.Status);
            entity.HasIndex(e => e.CreatedAt);
            entity.HasIndex(e => e.SlaDeadline);

            entity.HasOne(e => e.Application)
                .WithMany(a => a.Tickets)
                .HasForeignKey(e => e.ApplicationId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(e => e.Category)
                .WithMany(c => c.Tickets)
                .HasForeignKey(e => e.CategoryId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(e => e.SubCategory)
                .WithMany(s => s.Tickets)
                .HasForeignKey(e => e.SubCategoryId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(e => e.AssignedTo)
                .WithMany(u => u.AssignedTickets)
                .HasForeignKey(e => e.AssignedToId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        // SubCategory configuration
        builder.Entity<SubCategory>(entity =>
        {
            entity.HasOne(e => e.Category)
                .WithMany(c => c.SubCategories)
                .HasForeignKey(e => e.CategoryId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // TicketAttachment configuration
        builder.Entity<TicketAttachment>(entity =>
        {
            entity.HasOne(e => e.Ticket)
                .WithMany(t => t.Attachments)
                .HasForeignKey(e => e.TicketId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // TicketComment configuration
        builder.Entity<TicketComment>(entity =>
        {
            entity.HasOne(e => e.Ticket)
                .WithMany(t => t.Comments)
                .HasForeignKey(e => e.TicketId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(e => e.CreatedBy)
                .WithMany(u => u.Comments)
                .HasForeignKey(e => e.CreatedById)
                .OnDelete(DeleteBehavior.SetNull);
        });

        // AuditLog configuration
        builder.Entity<AuditLog>(entity =>
        {
            entity.HasIndex(e => e.CreatedAt);
            entity.HasIndex(e => e.TicketId);

            entity.HasOne(e => e.Ticket)
                .WithMany(t => t.AuditLogs)
                .HasForeignKey(e => e.TicketId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(e => e.PerformedBy)
                .WithMany(u => u.AuditLogs)
                .HasForeignKey(e => e.PerformedById)
                .OnDelete(DeleteBehavior.SetNull);
        });

        // AutoAssignmentRule configuration
        builder.Entity<AutoAssignmentRule>(entity =>
        {
            entity.HasOne(e => e.Application)
                .WithMany()
                .HasForeignKey(e => e.ApplicationId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasOne(e => e.Category)
                .WithMany()
                .HasForeignKey(e => e.CategoryId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasOne(e => e.SubCategory)
                .WithMany()
                .HasForeignKey(e => e.SubCategoryId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasOne(e => e.AssignToUser)
                .WithMany()
                .HasForeignKey(e => e.AssignToUserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // SlaConfiguration
        builder.Entity<SlaConfiguration>(entity =>
        {
            entity.HasOne(e => e.Category)
                .WithMany()
                .HasForeignKey(e => e.CategoryId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        // Seed default data
        SeedData(builder);
    }

    private static void SeedData(ModelBuilder builder)
    {
        // Seed default email templates
        builder.Entity<EmailTemplate>().HasData(
            new EmailTemplate
            {
                Id = 1,
                Name = "Ticket Created",
                Subject = "Ticket #{TicketNumber} has been created",
                Body = @"<p>Dear {RequesterName},</p>
<p>Your support ticket has been created successfully.</p>
<p><strong>Ticket Number:</strong> {TicketNumber}</p>
<p><strong>Subject:</strong> {Subject}</p>
<p><strong>Application:</strong> {ApplicationName}</p>
<p><strong>Category:</strong> {CategoryName}</p>
<p>You can check the status of your ticket using your ticket number or email address.</p>
<p>Best regards,<br/>Support Team</p>",
                Action = TemplateAction.Created,
                IsDefault = true,
                IsActive = true,
                CreatedAt = DateTime.UtcNow
            },
            new EmailTemplate
            {
                Id = 2,
                Name = "More Information Required",
                Subject = "Ticket #{TicketNumber} - Additional Information Required",
                Body = @"<p>Dear {RequesterName},</p>
<p>We need additional information to proceed with your support request.</p>
<p><strong>Ticket Number:</strong> {TicketNumber}</p>
<p><strong>Subject:</strong> {Subject}</p>
<p>{CustomMessage}</p>
<p>Please provide the requested information using the ticket status check portal.</p>
<p>Best regards,<br/>Support Team</p>",
                Action = TemplateAction.MoreInformationRequired,
                IsDefault = true,
                IsActive = true,
                CreatedAt = DateTime.UtcNow
            },
            new EmailTemplate
            {
                Id = 3,
                Name = "Ticket Resolved",
                Subject = "Ticket #{TicketNumber} has been resolved",
                Body = @"<p>Dear {RequesterName},</p>
<p>Your support ticket has been resolved.</p>
<p><strong>Ticket Number:</strong> {TicketNumber}</p>
<p><strong>Subject:</strong> {Subject}</p>
<p><strong>Resolution:</strong></p>
<p>{CustomMessage}</p>
<p>If you have any further questions, please feel free to create a new ticket.</p>
<p>Best regards,<br/>Support Team</p>",
                Action = TemplateAction.Resolved,
                IsDefault = true,
                IsActive = true,
                CreatedAt = DateTime.UtcNow
            }
        );

        // Seed default SLA configurations
        builder.Entity<SlaConfiguration>().HasData(
            new SlaConfiguration
            {
                Id = 1,
                Name = "Critical Priority SLA",
                Priority = TicketPriority.Critical,
                ResponseTimeHours = 1,
                ResolutionTimeHours = 4,
                IsActive = true,
                CreatedAt = DateTime.UtcNow
            },
            new SlaConfiguration
            {
                Id = 2,
                Name = "High Priority SLA",
                Priority = TicketPriority.High,
                ResponseTimeHours = 4,
                ResolutionTimeHours = 24,
                IsActive = true,
                CreatedAt = DateTime.UtcNow
            },
            new SlaConfiguration
            {
                Id = 3,
                Name = "Medium Priority SLA",
                Priority = TicketPriority.Medium,
                ResponseTimeHours = 8,
                ResolutionTimeHours = 48,
                IsActive = true,
                CreatedAt = DateTime.UtcNow
            },
            new SlaConfiguration
            {
                Id = 4,
                Name = "Low Priority SLA",
                Priority = TicketPriority.Low,
                ResponseTimeHours = 24,
                ResolutionTimeHours = 120,
                IsActive = true,
                CreatedAt = DateTime.UtcNow
            }
        );
    }
}
