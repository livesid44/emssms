# Email Fetching Parameters and Logic Documentation

## Current Implementation Status (as of 2025-12-23)

### 1. Email Fetching Parameters

#### Graph API Query Parameters
Location: `GraphHelper.cs` lines 52-128

**Filter Criteria:**
```csharp
Filter: receivedDateTime >= {checkpoint_from_database_or_today_midnight_IST_in_UTC}
Mailbox: Users[{MailboxUserPrincipalName}].MailFolders["inbox"]
Select Fields: id, internetMessageId, conversationId, subject, body, bodyPreview, 
               sentDateTime, receivedDateTime, from, toRecipients, ccRecipients, 
               bccRecipients, hasAttachments
OrderBy: receivedDateTime asc
Top: {PageSize from appsettings.json, default 100}
```

**Checkpoint Logic:**
1. **Database checkpoint exists**: Uses `Metadata` table value for key `last_run_config_{configId}`
2. **No checkpoint**: Falls back to today's midnight IST (converted to UTC)
3. **Parse failure**: Falls back to today's midnight IST (converted to UTC)

**Example Query:**
```
GET https://graph.microsoft.com/v1.0/users/support@company.com/mailFolders/inbox/messages
?$filter=receivedDateTime ge 2025-12-22T18:30:00Z
&$select=id,internetMessageId,conversationId,subject,body,...
&$orderby=receivedDateTime asc
&$top=100
```

### 2. Email Bypass Logic

#### What Gets Bypassed (NOT Processed)
Location: `GraphHelper.cs` lines 427-482

**ONLY Delivery Failure Notifications:**

The system bypasses emails that match ANY of these patterns (case-insensitive):

**Subject Patterns:**
- "delivery status notification"
- "undeliverable"
- "undelivered mail"
- "mail delivery failed"
- "delivery failure"
- "delivery has failed"
- "message not delivered"
- "failed delivery"
- "returned mail"
- "mail system error"
- "postmaster"
- "mailer-daemon"
- "mail delivery subsystem"

**From Email/Name Patterns:**
- Contains "postmaster"
- Contains "mailer-daemon"
- Contains "mail delivery subsystem"
- Any other pattern listed above

#### What Gets Processed (NOT Bypassed)

**✅ ALL Business Emails** including:
- Emails from `noreply@`, `donotreply@`, `no-reply@` addresses
- Auto-notifications (e.g., "Lead Captured from Video Call")
- Marketing emails
- System notifications
- Customer inquiries
- All legitimate business communications

**✅ ALL Regular Emails** including:
- Customer support emails
- Internal emails
- External vendor emails
- Partner communications

### 3. Duplicate Detection

Location: `GraphHelper.cs` lines 162-170

**Strategy:**
- Uses `InternetMessageId` (RFC 2822 Message-ID header)
- Checks database BEFORE inserting: `_db.EmailExistsByInternetMessageId(msg.InternetMessageId)`
- If duplicate found: Skips entire email including attachments
- Duplicate check prevents processing same email multiple times

### 4. Processing Flow

```
┌─────────────────────────────────────────────┐
│ 1. Read Checkpoint from Database           │
│    - Metadata table: last_run_config_{id}  │
│    - Fallback: Today midnight IST          │
└─────────────────┬───────────────────────────┘
                  ↓
┌─────────────────────────────────────────────┐
│ 2. Query Graph API                          │
│    - INBOX folder only                      │
│    - Filter: receivedDateTime >= checkpoint │
│    - OrderBy: receivedDateTime asc          │
│    - Pagination: 100 per page              │
└─────────────────┬───────────────────────────┘
                  ↓
┌─────────────────────────────────────────────┐
│ 3. For Each Email from Graph API:          │
│    a. Check if ReceivedDateTime is null    │
│       → Skip if null                       │
│    b. Check if delivery failure            │
│       → Bypass if matches patterns         │
│    c. Check if duplicate (InternetMessageId)│
│       → Skip if exists in database         │
│    d. Create EmailDump record              │
│       → Insert into database               │
│    e. Download & save attachments          │
│       → Only if email has attachments      │
└─────────────────┬───────────────────────────┘
                  ↓
┌─────────────────────────────────────────────┐
│ 4. Update Checkpoint in Database           │
│    - Save current UTC time as new checkpoint│
│    - Metadata table: last_run_config_{id}  │
└─────────────────────────────────────────────┘
```

### 5. Common Reasons for Missing Emails

#### A. Email Not in INBOX
- Graph API only queries the INBOX folder
- Emails in other folders (Sent, Drafts, Archive, etc.) are NOT fetched
- User rules that auto-move emails will cause them to be missed

#### B. Checkpoint Too Recent
- If checkpoint is set to future date/time, no emails will be fetched
- Check: `SELECT * FROM Metadata WHERE MetadataKey LIKE 'last_run_config_%'`
- Fix: Run `SQL/ResetToYesterday.sql` or `SQL/ResetToDecember3.sql`

#### C. Duplicate InternetMessageId
- Email already exists in EmailDump table
- Check: `SELECT * FROM EmailDump WHERE InternetMessageId = '{message-id}'`
- This is working as designed to prevent duplicates

#### D. Delivery Failure False Positive
- Email subject/sender matches delivery failure patterns
- Example: Subject "How to handle delivery failure scenarios"
- Solution: Review bypass patterns in `GraphHelper.cs` line 440-455

#### E. ReceivedDateTime is NULL
- Some emails from Graph API may have null ReceivedDateTime
- These are skipped with a warning in logs
- Check logs: `Logs/EmailPolling_YYYYMMDD.log`

#### F. Graph API Throttling/Errors
- Microsoft Graph API has rate limits
- Temporary failures during fetch
- Check logs for HTTP 429 or 5xx errors

#### G. Permission Issues
- App registration lacks Mail.Read permission
- Mailbox access not granted for service account
- Check Azure AD app permissions

### 6. Diagnostic Queries

#### Check Last Checkpoint
```sql
SELECT MetadataKey, MetadataValue, UpdatedAt
FROM Metadata
WHERE MetadataKey LIKE 'last_run_config_%'
ORDER BY MetadataKey;
```

#### Count Emails by Date Range
```sql
SELECT 
    CAST(ReceivedDateTimeUtc AS DATE) AS ReceivedDate,
    COUNT(*) AS EmailCount
FROM EmailDump
WHERE ReceivedDateTimeUtc >= DATEADD(DAY, -7, GETUTCDATE())
GROUP BY CAST(ReceivedDateTimeUtc AS DATE)
ORDER BY ReceivedDate DESC;
```

#### Find Gaps in Email Timeline
```sql
-- Shows hours with no emails received (potential gaps)
WITH HourlyEmails AS (
    SELECT 
        DATEPART(YEAR, ReceivedDateTimeUtc) AS Year,
        DATEPART(MONTH, ReceivedDateTimeUtc) AS Month,
        DATEPART(DAY, ReceivedDateTimeUtc) AS Day,
        DATEPART(HOUR, ReceivedDateTimeUtc) AS Hour,
        COUNT(*) AS EmailCount
    FROM EmailDump
    WHERE ReceivedDateTimeUtc >= DATEADD(DAY, -3, GETUTCDATE())
    GROUP BY 
        DATEPART(YEAR, ReceivedDateTimeUtc),
        DATEPART(MONTH, ReceivedDateTimeUtc),
        DATEPART(DAY, ReceivedDateTimeUtc),
        DATEPART(HOUR, ReceivedDateTimeUtc)
)
SELECT 
    DATEFROMPARTS(Year, Month, Day) AS Date,
    Hour,
    EmailCount,
    CASE 
        WHEN EmailCount = 0 THEN 'POTENTIAL GAP'
        WHEN EmailCount < 5 THEN 'Low volume'
        ELSE 'Normal'
    END AS Status
FROM HourlyEmails
ORDER BY Year DESC, Month DESC, Day DESC, Hour DESC;
```

### 7. Audit Table for Missing Emails

**New Feature**: EmailAudit table tracks ALL emails fetched from Graph API

**Purpose:**
- Record every email processed
- Track bypass reasons
- Identify processing errors
- Compare EmailAudit vs EmailDump to find gaps

**Usage:**
```sql
-- Create audit table (run once)
EXEC SQL/CreateEmailAuditTable.sql

-- Get processing summary
EXEC GetEmailProcessingSummary;

-- Find missing emails
EXEC FindMissingEmails;

-- Cleanup old records (older than 7 days)
EXEC CleanupEmailAudit;
```

**Schema:**
- Tracks: MessageId, InternetMessageId, From, Subject, ReceivedDateTime
- Status: Inserted, Duplicate, DeliveryFailure, Error
- Bypass reasons and error messages
- Auto-cleanup after 7 days

### 8. Troubleshooting Steps

1. **Check console app logs:**
   ```
   Logs/EmailPolling_YYYYMMDD.log
   ```

2. **Verify checkpoint:**
   ```sql
   SELECT * FROM Metadata WHERE MetadataKey LIKE 'last_run_config_%';
   ```

3. **Reset checkpoint if needed:**
   ```sql
   EXEC SQL/ResetToYesterday.sql
   -- or
   EXEC SQL/ResetToDecember3.sql
   ```

4. **Check active email configurations:**
   ```sql
   SELECT * FROM EmailConfiguration WHERE IsActive = 1;
   ```

5. **Review EmailAudit for gaps:**
   ```sql
   EXEC GetEmailProcessingSummary @StartDate = '2025-12-22', @EndDate = '2025-12-23';
   EXEC FindMissingEmails @StartDate = '2025-12-22', @EndDate = '2025-12-23';
   ```

6. **Check Graph API filter:**
   Look for log entry: `"Graph API filter: receivedDateTime ge ..."`

7. **Verify no emails in bypassed status:**
   ```sql
   SELECT * FROM EmailAudit WHERE ProcessingStatus = 'DeliveryFailure' AND Subject NOT LIKE '%undeliverable%';
   ```

### 9. Configuration Files

**appsettings.json** (Console App):
```json
{
  "TenantId": "...",
  "ClientId": "...",
  "ClientSecret": "...",
  "MailboxUserPrincipalName": "support@company.com",
  "PageSize": 100
}
```

**EmailConfiguration** (Database Table):
- Multiple email configurations supported
- Each has own checkpoint in Metadata table
- Processing is sequential (one config at a time)

### 10. Known Limitations

1. **INBOX Only**: Only emails in INBOX folder are fetched
2. **No Historical Backfill**: Only fetches from checkpoint forward
3. **Delivery Failure Detection**: Pattern-based, may have false positives
4. **Graph API Limits**: Subject to Microsoft throttling
5. **Attachment Size**: Large attachments may cause timeouts
6. **Timezone Display**: UI shows IST, database stores UTC

### 11. Recommendations

✅ **Deploy EmailAudit table** for comprehensive tracking
✅ **Run GetEmailProcessingSummary** daily
✅ **Monitor FindMissingEmails** output
✅ **Review bypass patterns** if legitimate emails are missing
✅ **Check logs regularly** for errors
✅ **Verify checkpoints** are reasonable (not future dates)
✅ **Test with known missing emails** to identify root cause

---

**Document Version**: 1.0  
**Last Updated**: 2025-12-23  
**Maintained By**: Development Team
