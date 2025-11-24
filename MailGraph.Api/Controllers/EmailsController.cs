using MailGraph.Shared.Data;
using MailGraph.Shared.Models;
using Microsoft.AspNetCore.Mvc;

namespace MailGraph.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class EmailsController : ControllerBase
{
    private readonly IEmailRepository _emailRepository;
    private readonly ILogger<EmailsController> _logger;

    public EmailsController(IEmailRepository emailRepository, ILogger<EmailsController> logger)
    {
        _emailRepository = emailRepository;
        _logger = logger;
    }

    /// <summary>
    /// Get all emails with pagination
    /// </summary>
    [HttpGet]
    public async Task<ActionResult<EmailListResponse>> GetEmails([FromQuery] int page = 1, [FromQuery] int pageSize = 50)
    {
        if (page < 1) page = 1;
        if (pageSize < 1) pageSize = 50;
        if (pageSize > 100) pageSize = 100;

        var emails = await _emailRepository.GetAllEmailsAsync(page, pageSize);
        var totalCount = await _emailRepository.GetEmailCountAsync();

        return Ok(new EmailListResponse
        {
            Emails = emails.ToList(),
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount,
            TotalPages = (int)Math.Ceiling((double)totalCount / pageSize)
        });
    }

    /// <summary>
    /// Get a specific email by ID
    /// </summary>
    [HttpGet("{id}")]
    public async Task<ActionResult<EmailRecord>> GetEmail(string id)
    {
        var email = await _emailRepository.GetEmailByIdAsync(id);
        if (email == null)
        {
            return NotFound();
        }
        return Ok(email);
    }

    /// <summary>
    /// Search emails by subject, sender, recipient, or body
    /// </summary>
    [HttpGet("search")]
    public async Task<ActionResult<EmailListResponse>> SearchEmails([FromQuery] string q, [FromQuery] int page = 1, [FromQuery] int pageSize = 50)
    {
        if (string.IsNullOrWhiteSpace(q))
        {
            return BadRequest("Search query 'q' is required");
        }

        if (page < 1) page = 1;
        if (pageSize < 1) pageSize = 50;
        if (pageSize > 100) pageSize = 100;

        var emails = await _emailRepository.SearchEmailsAsync(q, page, pageSize);

        return Ok(new EmailListResponse
        {
            Emails = emails.ToList(),
            Page = page,
            PageSize = pageSize,
            TotalCount = emails.Count(),
            TotalPages = 1 // For search, we just return matching results
        });
    }
}

public class EmailListResponse
{
    public List<EmailRecord> Emails { get; set; } = new();
    public int Page { get; set; }
    public int PageSize { get; set; }
    public int TotalCount { get; set; }
    public int TotalPages { get; set; }
}
