namespace CampaignManager.Web.Helpers;

public static class PiiMaskingHelper
{
    /// <summary>
    /// Masks an email address for privacy.
    /// Example: john.doe@example.com -> j***@example.com
    /// </summary>
    public static string MaskEmail(string? email)
    {
        if (string.IsNullOrWhiteSpace(email) || !email.Contains('@'))
            return email ?? "";

        var parts = email.Split('@');
        if (parts.Length != 2)
            return email;

        var localPart = parts[0];
        var domain = parts[1];

        if (localPart.Length <= 1)
            return email;

        // Show first character + *** + @domain
        return $"{localPart[0]}***@{domain}";
    }

    /// <summary>
    /// Masks a phone number for privacy.
    /// Example: +919876543210 -> XXX-XXX-3210
    /// Example: 9876543210 -> XXX-XXX-3210
    /// </summary>
    public static string MaskPhone(string? phone)
    {
        if (string.IsNullOrWhiteSpace(phone))
            return phone ?? "";

        // Remove all non-digit characters
        var digitsOnly = new string(phone.Where(char.IsDigit).ToArray());

        if (digitsOnly.Length < 4)
            return phone; // Too short to mask meaningfully

        // Show last 4 digits
        var lastFour = digitsOnly.Substring(digitsOnly.Length - 4);
        return $"XXX-XXX-{lastFour}";
    }

    /// <summary>
    /// Checks if a field name indicates it contains email data
    /// </summary>
    public static bool IsEmailField(string fieldName)
    {
        if (string.IsNullOrWhiteSpace(fieldName))
            return false;

        var lowerField = fieldName.ToLower();
        return lowerField.Contains("email") || lowerField.Contains("e-mail") || lowerField.Contains("emailid");
    }

    /// <summary>
    /// Checks if a field name indicates it contains phone data
    /// </summary>
    public static bool IsPhoneField(string fieldName)
    {
        if (string.IsNullOrWhiteSpace(fieldName))
            return false;

        var lowerField = fieldName.ToLower();
        return lowerField.Contains("phone") || lowerField.Contains("mobile") || 
               lowerField.Contains("contact") || lowerField.Contains("number");
    }
}
