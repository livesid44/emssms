using Ganss.Xss;

namespace MailGraph.Shared.Services;

/// <summary>
/// Service for sanitizing HTML content to prevent XSS attacks
/// </summary>
public class HtmlSanitizerService
{
    private readonly HtmlSanitizer _sanitizer;

    public HtmlSanitizerService()
    {
        _sanitizer = new HtmlSanitizer();
        
        // Allow common safe tags for email content
        _sanitizer.AllowedTags.Add("table");
        _sanitizer.AllowedTags.Add("tr");
        _sanitizer.AllowedTags.Add("td");
        _sanitizer.AllowedTags.Add("th");
        _sanitizer.AllowedTags.Add("thead");
        _sanitizer.AllowedTags.Add("tbody");
        _sanitizer.AllowedTags.Add("caption");
        
        // Allow style attribute for basic formatting
        _sanitizer.AllowedAttributes.Add("style");
        _sanitizer.AllowedAttributes.Add("class");
        _sanitizer.AllowedAttributes.Add("id");
        _sanitizer.AllowedAttributes.Add("href");
        _sanitizer.AllowedAttributes.Add("src");
        _sanitizer.AllowedAttributes.Add("alt");
        _sanitizer.AllowedAttributes.Add("width");
        _sanitizer.AllowedAttributes.Add("height");
        
        // Allow data URIs for embedded images but block javascript
        _sanitizer.AllowedSchemes.Add("data");
        _sanitizer.AllowedSchemes.Add("http");
        _sanitizer.AllowedSchemes.Add("https");
        _sanitizer.AllowedSchemes.Add("mailto");
    }

    /// <summary>
    /// Sanitize HTML content to remove potentially dangerous elements
    /// </summary>
    public string Sanitize(string? html)
    {
        if (string.IsNullOrEmpty(html))
            return string.Empty;

        return _sanitizer.Sanitize(html);
    }
}
