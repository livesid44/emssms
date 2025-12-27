# Email Recovery Tool

## Purpose
This tool recovers emails that were incorrectly marked as "Duplicate" due to the MessageId UNIQUE constraint issue. It re-fetches complete emails (including body and attachments) from Microsoft Graph API and inserts them into the EmailDump table.

## Prerequisites
1. Run `SQL/RemoveMessageIdUniqueConstraint.sql` first to remove the UNIQUE constraint
2. Ensure `appsettings.json` exists with proper connection string and email configurations

## How It Works
1. **Query EmailAudit**: Finds all emails with Status='Duplicate' since December 22, 2024
2. **Load All Email Configurations**: Gets all active email configurations from database (ordered by Id)
3. **Sequential Mailbox Scanning**: For each duplicate email:
   - **Step 1**: Try EmailConfig 1 (first mailbox)
   - **Step 2**: If not found, try EmailConfig 2 (second mailbox)
   - **Step 3**: Continue until email is found or all mailboxes checked
   - Works even if EmailConfigId column doesn't exist in EmailAudit table
4. **Search Using Filter**: 
   - **Primary**: Searches by `internetMessageId eq '<value>'` (most reliable, stable cross-mailbox identifier)
   - **Fallback**: If InternetMessageId missing, searches by `from/emailAddress/address eq '<email>' and receivedDateTime` (±5 minute window)
   - Uses Graph API filter query (NOT direct MessageId lookup) to find emails across mailboxes
   - MessageId from EmailAudit is mailbox-specific and cannot be used for cross-mailbox search
5. **Insert into EmailDump**: Saves email with full body content and correct EmailConfigId (from whichever mailbox it was found in)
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
- Show progress for each email with sequential mailbox checks
- Display a summary at the end:
  ```
  Processing email: From=user@example.com, Subject=Test Email
    → Trying EmailConfig 1/2: NRICUSTOMERCARE@BANKOFBARODA.bank.in...
    ✗ Not found in EmailConfig 1: NRICUSTOMERCARE@BANKOFBARODA.bank.in
    → Trying EmailConfig 2/2: barodaconnect.crm@bankofbaroda.bank.in...
    ✓ Found and recovered from EmailConfig 2: barodaconnect.crm@bankofbaroda.bank.in
  
  ========== Recovery Summary ==========
  Total emails processed: 127
  Successfully recovered: 125
  Failed (not found): 2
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
6. **Sequential Mailbox Scanning**: The tool tries EmailConfig 1 first, then EmailConfig 2, etc. until the email is found
7. **Works Without EmailConfigId Column**: The tool checks if EmailConfigId column exists in EmailAudit and adapts accordingly
8. **Correct EmailConfigId Assignment**: Each recovered email is assigned the correct EmailConfigId based on which mailbox it was actually found in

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
