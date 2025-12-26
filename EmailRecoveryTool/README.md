# Email Recovery Tool

## Purpose
This tool recovers emails that were incorrectly marked as "Duplicate" due to the MessageId UNIQUE constraint issue. It re-fetches complete emails (including body and attachments) from Microsoft Graph API and inserts them into the EmailDump table.

## Prerequisites
1. Run `SQL/RemoveMessageIdUniqueConstraint.sql` first to remove the UNIQUE constraint
2. Ensure `appsettings.json` exists with proper connection string and email configurations

## How It Works
1. **Query EmailAudit**: Finds all emails with Status='Duplicate' since December 22, 2024
2. **Load All Email Configurations**: Gets all active email configurations from database
3. **Intelligent Search**: For each duplicate email:
   - If EmailConfigId is specified in EmailAudit, tries that mailbox first
   - If EmailConfigId is NULL or not found, scans ALL mailboxes until email is found
   - This ensures recovery even when EmailConfigId wasn't recorded in EmailAudit
4. **Fetch from Graph API**: Uses MessageId to retrieve the complete email from Microsoft Graph
5. **Insert into EmailDump**: Saves the email with full body content and correct EmailConfigId
6. **Download Attachments**: Downloads and saves attachments if any exist

## Setup

### 1. Copy Configuration File
```bash
cd EmailRecoveryTool
copy ..\appsettings.json appsettings.json
```

### 2. Verify appsettings.json
Ensure it contains:
```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=your-server;Database=MailDb;..."
  },
  "AttachmentStoragePath": "D:\\Attachments"
}
```

### 3. Run the Tool
```bash
dotnet run
```

## Output
The tool will:
- Log all operations to console and `Logs/EmailRecovery_YYYYMMDD.log`
- Show progress for each email configuration
- Display a summary at the end:
  ```
  ========== Recovery Summary ==========
  Total emails processed: 127
  Successfully recovered: 125
  Failed: 2
  ======================================
  ```

## What Gets Recovered
For each duplicate email, the tool fetches and stores:
- ✅ Email metadata (Id, MessageId, InternetMessageId, etc.)
- ✅ Complete email body (HTML and plain text)
- ✅ All recipients (To, Cc, Bcc)
- ✅ Subject, timestamps, conversation ID
- ✅ All attachments (downloaded to configured storage path)
- ✅ EmailConfigId association

## Important Notes
1. **Run After Removing UNIQUE Constraint**: Ensure `SQL/RemoveMessageIdUniqueConstraint.sql` has been executed first
2. **One-Time Use**: This tool is designed for one-time recovery. After running, it should not be needed again
3. **Graph API Limits**: The tool respects Microsoft Graph API rate limits
4. **Existing Emails**: Emails already in EmailDump will NOT be duplicated (primary key on Id prevents it)
5. **CreatedBy Field**: Recovered emails will have `CreatedBy = 'RecoveryTool'` for audit trail
6. **Intelligent Multi-Mailbox Search**: The tool automatically searches all email configurations to find each email, even if EmailConfigId is NULL in EmailAudit
7. **Correct EmailConfigId Assignment**: Each recovered email is assigned the correct EmailConfigId based on which mailbox it was found in

## Verification
After running the recovery tool, verify results:

```sql
-- Count recovered emails
SELECT COUNT(*) AS RecoveredEmails
FROM dbo.EmailDump
WHERE CreatedBy = 'RecoveryTool';

-- View recovered emails by sender
SELECT 
    EmailConfigId,
    FromEmailId,
    COUNT(*) AS EmailCount,
    MIN(ReceivedDateTimeUtc) AS EarliestEmail,
    MAX(ReceivedDateTimeUtc) AS LatestEmail
FROM dbo.EmailDump
WHERE CreatedBy = 'RecoveryTool'
GROUP BY EmailConfigId, FromEmailId
ORDER BY EmailConfigId, EmailCount DESC;
```

## Troubleshooting

### Error: "EmailConfiguration not found"
- Verify EmailConfiguration table has active records
- Check that EmailConfigId in EmailAudit matches actual configuration IDs

### Error: "Email not found in mailbox"
- The email may have been deleted from the mailbox
- Check that the MessageId still exists in Microsoft Graph

### Error: "Connection string not found"
- Ensure appsettings.json exists in the EmailRecoveryTool directory
- Verify the connection string format is correct

## After Recovery
1. Verify all emails were recovered successfully
2. Check attachment download folder for completeness
3. Run the main console app to resume normal email polling
4. The system will now use checkpoint-based fetching with no duplicate detection
